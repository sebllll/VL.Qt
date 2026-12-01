#include "effects/shader_material.h"

#include <QtGui/QMatrix4x4>
#include <QtQuick/QSGMaterialShader>

#include <algorithm>
#include <cstring>
#include <vector>

namespace vlqt {

namespace {

// One type per shader pair: the renderer caches one QSGMaterialShader per type (and render mode).
struct TypeEntry
{
    QShader vs, fs;
    std::unique_ptr<QSGMaterialType> type;
};
// Never freed: Qt's renderer caches the material shader per type address; a freed and reused address would draw with
// a stale shader. Grows by one per distinct shader pair (one per saved edit). Sync (GUI blocked) only.
std::vector<TypeEntry> s_types;

// The state a binding is sampled with: its sampler state, else the modes of its texture.
quint64 effectiveState(const EffectMaterial& m, int binding)
{
    const quint64 st = m.state[size_t(binding)];
    return st ? st : samplerStateOf(*m.tex[size_t(binding)]);
}

// OpenGL keeps filtering and wrap modes in the texture object: QRhiGles2::bindCombinedSampler sets them with
// glTexParameteri when it binds, so of two bindings of one texture with different samplers the last one bound decides
// for both. True if this binding samples the texture of an earlier binding with another state: it then needs a
// copy of its own. The first binding of a texture keeps the original.
bool needsOwnCopy(const EffectMaterial& m, int binding, QRhi* rhi)
{
    if (!rhi || rhi->backend() != QRhi::OpenGLES2)
        return false;
    const QSGTexture* t = m.tex[size_t(binding)];
    const QRhiTexture* src = t->rhiTexture();
    if (!src)
        return false;
    for (int b = 0; b < binding; ++b) {
        const QSGTexture* o = m.tex[size_t(b)];
        if (o && (o == t || o->rhiTexture() == src))
            return effectiveState(m, b) != effectiveState(m, binding);
    }
    return false;
}

class EffectShader final : public QSGMaterialShader
{
public:
    EffectShader(const QShader& vs, const QShader& fs)
    {
        setShader(VertexStage, vs);
        setShader(FragmentStage, fs);
        setFlag(UpdatesGraphicsPipelineState);
    }

    bool updateUniformData(RenderState& state, QSGMaterial* newMaterial, QSGMaterial*) override
    {
        auto* m = static_cast<EffectMaterial*>(newMaterial);
        QByteArray* buf = state.uniformData();
        const int size = int(buf->size());
        char* dst = buf->data();
        std::memcpy(dst, m->ubuf.constData(), size_t(std::min(size, int(m->ubuf.size()))));
        if (m->matrixOffset >= 0 && m->matrixOffset + 64 <= size) {
            const QMatrix4x4 mat = state.combinedMatrix();
            std::memcpy(dst + m->matrixOffset, mat.constData(), 64);
        }
        if (m->opacityOffset >= 0 && m->opacityOffset + 4 <= size) {
            const float op = state.opacity();
            std::memcpy(dst + m->opacityOffset, &op, 4);
        }
        return true;
    }

    void updateSampledImage(RenderState& state, int binding, QSGTexture** texture, QSGMaterial* newMaterial,
        QSGMaterial*) override
    {
        auto* m = static_cast<EffectMaterial*>(newMaterial);
        if (binding < 0 || binding >= kMaxBindings || !m->tex[binding])
            return;
        QSGTexture* t = m->tex[binding];
        // Uploads a texture made from a QImage (the CPU copy of an image resource without a shared device, Linux):
        // without it rhiTexture() stays null and Qt binds a transparent dummy. No-op for layers and wrappers.
        t->commitTextureOperations(state.rhi(), state.resourceUpdateBatch());
        auto& v = m->view[size_t(binding)];
        const bool copy = needsOwnCopy(*m, binding, state.rhi());
        if (const quint64 st = m->state[binding]; st || copy) {
            if (!v)
                v = std::make_unique<SamplerView>();
            v->configure(t, st ? st : samplerStateOf(*t));
            // Every draw: the layer may have rendered new content since the last one.
            if (copy)
                v->copyFrom(state.rhi(), state.resourceUpdateBatch());
            else
                v->dropCopy();
            t = v.get();
        } else if (v) {
            v->dropCopy();
        }
        *texture = t;
    }

    bool updateGraphicsPipelineState(RenderState&, GraphicsPipelineState* ps, QSGMaterial* newMaterial,
        QSGMaterial*) override
    {
        auto* m = static_cast<EffectMaterial*>(newMaterial);
        ps->blendEnable = m->blending;
        ps->srcColor = GraphicsPipelineState::One; // premultiplied
        ps->dstColor = GraphicsPipelineState::OneMinusSrcAlpha;
        ps->cullMode = GraphicsPipelineState::CullNone;
        return true;
    }
};

} // namespace

quint64 samplerStateOf(const QSGTexture& t)
{
    const auto wrap = [](QSGTexture::WrapMode w) {
        return w == QSGTexture::Repeat ? 1u : w == QSGTexture::MirroredRepeat ? 2u : 0u;
    };
    const quint64 filter = t.filtering() == QSGTexture::Nearest ? 1u : 0u;
    const quint64 mip = t.mipmapFiltering() == QSGTexture::Linear ? 2u : t.mipmapFiltering() == QSGTexture::Nearest ? 1u : 0u;
    return filter | mip << 8 | quint64(wrap(t.horizontalWrapMode())) << 16 | quint64(wrap(t.verticalWrapMode())) << 24;
}

SamplerView::~SamplerView()
{
    dropCopy();
}

void SamplerView::copyFrom(QRhi* rhi, QRhiResourceUpdateBatch* batch)
{
    QRhiTexture* src = m_inner ? m_inner->rhiTexture() : nullptr;
    if (!src || !rhi || !batch) {
        dropCopy();
        return;
    }
    const bool mips = mipmapFiltering() != QSGTexture::None && src->flags().testFlag(QRhiTexture::MipMapped);
    const QRhiTexture::Flags flags = mips ? QRhiTexture::MipMapped | QRhiTexture::UsedWithGenerateMips : QRhiTexture::Flags();
    if (m_copy && (m_copy->rhi() != rhi || m_copy->pixelSize() != src->pixelSize() || m_copy->format() != src->format()
            || m_copy->flags() != flags))
        dropCopy();
    if (!m_copy) {
        m_copy = rhi->newTexture(src->format(), src->pixelSize(), 1, flags);
        if (!m_copy->create()) {
            // The draw falls back to the shared texture with the modes of the last binding.
            delete m_copy;
            m_copy = nullptr;
            return;
        }
    }
    batch->copyTexture(m_copy, src);
    if (mips)
        batch->generateMips(m_copy);
}

void SamplerView::dropCopy()
{
    // deleteLater: a frame in flight may still sample it.
    if (m_copy)
        m_copy->deleteLater();
    m_copy = nullptr;
}

QSGMaterialType* materialTypeFor(const QShader& vs, const QShader& fs)
{
    for (const TypeEntry& e : s_types)
        if (e.fs == fs && e.vs == vs)
            return e.type.get();
    s_types.push_back({vs, fs, std::make_unique<QSGMaterialType>()});
    return s_types.back().type.get();
}

QSGMaterialShader* EffectMaterial::createShader(QSGRendererInterface::RenderMode) const
{
    return new EffectShader(vs, fs);
}

// Chain pass: texelSize = 1 / pixel size of the sampled source texture (no-op without the uniform or a texture).
void writeTexelSize(EffectMaterial& m)
{
    if (m.texelOffset < 0 || m.texelOffset + 8 > m.ubuf.size() || m.sourceBinding < 0 || !m.tex[size_t(m.sourceBinding)])
        return;
    const QSize s = m.tex[size_t(m.sourceBinding)]->textureSize();
    if (s.width() <= 0 || s.height() <= 0)
        return;
    const float v[2] = {1.f / float(s.width()), 1.f / float(s.height())};
    std::memcpy(m.ubuf.data() + m.texelOffset, v, 8);
}

EffectNode::EffectNode()
{
    setFlag(UsePreprocess, true);
    setMaterial(new EffectMaterial);
    setFlag(OwnsMaterial, true);
}

void EffectNode::preprocess()
{
    for (QSGTexture* t : mat().tex)
        if (auto* dt = qobject_cast<QSGDynamicTexture*>(t))
            dt->updateTexture();
    writeTexelSize(mat()); // a layer resized in updateTexture: the size of this frame, not the one of the sync
}

} // namespace vlqt
