#include "style/vl_style.h"
#include "elements/element_types.h"

#include <QtQuick/QQuickItem>

#include <array>
#include <cstring>

namespace vlqt {

// ---------------------------------------------------------------------------------------------
// Groups: read the resolved current-state values of their VlStyle.

VlStyleFrame::VlStyleFrame(VlStyle* style) : QObject(style), m_style(style) {}
QColor VlStyleFrame::color() const { return m_style->color(VlStyle::Slot::FrameColor); }
QColor VlStyleFrame::borderColor() const { return m_style->color(VlStyle::Slot::BorderColor); }
qreal VlStyleFrame::radius() const { return m_style->number(VlStyle::Slot::FrameRadius); }
qreal VlStyleFrame::borderWidth() const { return m_style->number(VlStyle::Slot::FrameBorderWidth); }
qreal VlStyleFrame::paddingX() const { return m_style->number(VlStyle::Slot::FramePaddingX); }
qreal VlStyleFrame::paddingY() const { return m_style->number(VlStyle::Slot::FramePaddingY); }
qreal VlStyleFrame::minWidth() const { return m_style->number(VlStyle::Slot::FrameMinWidth); }
qreal VlStyleFrame::minHeight() const { return m_style->number(VlStyle::Slot::FrameMinHeight); }

VlStyleText::VlStyleText(VlStyle* style) : QObject(style), m_style(style) {}
QColor VlStyleText::color() const { return m_style->currentTextColor(); }
QFont VlStyleText::font() const { return m_style->font(); }

VlStyleIndicator::VlStyleIndicator(VlStyle* style) : QObject(style), m_style(style) {}
QColor VlStyleIndicator::color() const { return m_style->color(VlStyle::Slot::IndicatorColor); }
// One border color for Frame and Indicator (protocol.h: BORDER_COLOR).
QColor VlStyleIndicator::borderColor() const { return m_style->color(VlStyle::Slot::BorderColor); }
qreal VlStyleIndicator::size() const { return m_style->number(VlStyle::Slot::IndicatorSize); }
qreal VlStyleIndicator::radius() const { return m_style->number(VlStyle::Slot::IndicatorRadius); }
qreal VlStyleIndicator::borderWidth() const { return m_style->number(VlStyle::Slot::IndicatorBorderWidth); }

VlStyleTrack::VlStyleTrack(VlStyle* style) : QObject(style), m_style(style) {}
QColor VlStyleTrack::color() const { return m_style->color(VlStyle::Slot::TrackColor); }
QColor VlStyleTrack::fillColor() const { return m_style->color(VlStyle::Slot::TrackFillColor); }
qreal VlStyleTrack::thickness() const { return m_style->number(VlStyle::Slot::TrackThickness); }
qreal VlStyleTrack::radius() const { return m_style->number(VlStyle::Slot::TrackRadius); }

// ---------------------------------------------------------------------------------------------

namespace {

// Protocol field id of each slot, in the order of VlStyle::Slot.
constexpr std::array<quint16, size_t(VlStyle::Slot::Count)> s_fieldOfSlot = {{
    VLQT_STYLE_FIELD_FRAME_COLOR, VLQT_STYLE_FIELD_BORDER_COLOR, VLQT_STYLE_FIELD_INDICATOR_COLOR, VLQT_STYLE_FIELD_TRACK_COLOR, VLQT_STYLE_FIELD_TRACK_FILL_COLOR,
    VLQT_STYLE_FIELD_FRAME_RADIUS, VLQT_STYLE_FIELD_FRAME_BORDER_WIDTH, VLQT_STYLE_FIELD_FRAME_PADDING_X,
    VLQT_STYLE_FIELD_FRAME_PADDING_Y, VLQT_STYLE_FIELD_FRAME_MIN_WIDTH, VLQT_STYLE_FIELD_FRAME_MIN_HEIGHT,
    VLQT_STYLE_FIELD_INDICATOR_SIZE, VLQT_STYLE_FIELD_INDICATOR_RADIUS, VLQT_STYLE_FIELD_INDICATOR_BORDER_WIDTH,
    VLQT_STYLE_FIELD_TRACK_THICKNESS, VLQT_STYLE_FIELD_TRACK_RADIUS,
}};
// A list shorter than the slots would leave zeros (0 is no field id); a longer one does not compile.
constexpr bool fieldOfSlotComplete()
{
    for (quint16 f : s_fieldOfSlot)
        if (f == 0)
            return false;
    return true;
}
static_assert(fieldOfSlotComplete(), "one protocol field id per slot");

bool isColorSlot(VlStyle::Slot slot) { return slot <= VlStyle::Slot::TrackFillColor; }

} // namespace

VlStyle::VlStyle(QObject* owner)
    : QObject(owner), m_frame(this), m_text(this), m_indicator(this), m_track(this)
{
    m_colors.fill(QColor(Qt::transparent));
    m_numbers.fill(0);
    m_textColors.fill(QColor(Qt::transparent));
    if (auto* item = qobject_cast<QQuickItem*>(owner)) {
        connect(item, &QQuickItem::parentChanged, this, &VlStyle::adoptScope);
        adoptScope();
    }
}

VlStyle* VlStyle::qmlAttachedProperties(QObject* owner) { return new VlStyle(owner); }

void VlStyle::setScope(QQuickItem* root, VlStyle* source)
{
    auto* rootStyle = qobject_cast<VlStyle*>(qmlAttachedPropertiesObject<VlStyle>(root, true));
    if (!rootStyle || rootStyle->m_scope == source)
        return;
    rootStyle->m_scope = source;
    // The items that are there already; later ones adopt the scope when they are parented.
    QList<QQuickItem*> stack = root->childItems();
    while (!stack.isEmpty()) {
        QQuickItem* item = stack.takeLast();
        if (auto* s = qobject_cast<VlStyle*>(qmlAttachedPropertiesObject<VlStyle>(item, false)))
            s->adoptScope();
        stack.append(item->childItems());
    }
}

void VlStyle::adoptScope()
{
    // Written by SET_STYLE / SET_TEXT_STYLES (revision) or following another style already.
    if (m_source || m_revision != 0)
        return;
    const auto* item = qobject_cast<QQuickItem*>(parent());
    for (QQuickItem* a = item ? item->parentItem() : nullptr; a; a = a->parentItem()) {
        auto* s = qobject_cast<VlStyle*>(qmlAttachedPropertiesObject<VlStyle>(a, false));
        if (s && s->m_scope) {
            setSource(s->m_scope);
            return;
        }
    }
}

std::optional<VlStyle::Slot> VlStyle::slotOf(quint16 field)
{
    for (size_t s = 0; s < s_fieldOfSlot.size(); ++s)
        if (s_fieldOfSlot[s] == field)
            return Slot(s);
    return std::nullopt;
}

quint16 VlStyle::valueTypeOf(Slot slot)
{
    return isColorSlot(slot) ? VLQT_VALUE_TYPE_COLOR : VLQT_VALUE_TYPE_F32;
}

void VlStyle::clear()
{
    for (auto& states : m_cells)
        for (Cell& c : states)
            if (c.set) {
                c = Cell{};
                m_dirty = true;
            }
}

void VlStyle::setCell(Slot slot, int state, const Value& v)
{
    Cell& c = m_cells[size_t(slot)][size_t(state)];
    switch (v.type) {
    case VLQT_VALUE_TYPE_COLOR:
    case VLQT_VALUE_TYPE_F32: {
        const size_t n = v.type == VLQT_VALUE_TYPE_COLOR ? 4 : 1;
        if (c.set && std::memcmp(c.f, v.f, n * sizeof(float)) == 0)
            return;
        std::memcpy(c.f, v.f, n * sizeof(float));
        break;
    }
    default:
        return;
    }
    c.set = true;
    m_dirty = true;
}

void VlStyle::commit()
{
    if (!m_dirty)
        return;
    m_dirty = false;
    refresh();
    ++m_revision;
    emit revisionChanged();
}

void VlStyle::setSource(VlStyle* source)
{
    if (source == m_source || source == this)
        return;
    if (m_source)
        disconnect(m_source, &VlStyle::revisionChanged, this, &VlStyle::followSource);
    m_source = source;
    if (m_source) {
        connect(m_source, &VlStyle::revisionChanged, this, &VlStyle::followSource);
        followSource();
    }
    emit sourceChanged();
}

void VlStyle::followSource()
{
    if (!m_source)
        return;
    m_cells = m_source->m_cells;
    m_fonts = m_source->m_fonts;
    m_textColors = m_source->m_textColors;
    refresh();
    ++m_revision;
    emit revisionChanged();
}

void VlStyle::setTextStyles(const TextStyleTable& table)
{
    bool changed = false;
    for (const quint16 slot : table.changed) {
        if (slot >= stateCount)
            break; // ascending
        QFont font; // unset fields keep the QFont defaults, as before the text style existed
        QColor color(Qt::transparent);
        if (slot < table.styles.size()) {
            const TextStyleSlot& s = table.styles[slot];
            applyTextStyleToFont(s, font);
            if (s.color)
                color = *s.color;
        }
        QFont& oldFont = m_fonts[slot];
        if (!(font == oldFont) || font.families() != oldFont.families() || color != m_textColors[slot]) {
            oldFont = font;
            m_textColors[slot] = color;
            changed = true;
        }
    }
    if (!changed)
        return;
    refresh();
    ++m_revision;
    emit revisionChanged();
}

const QFont& VlStyle::fontOf(int state) const
{
    return m_fonts[size_t(state >= 0 && state < stateCount ? state : VLQT_STYLE_STATE_NORMAL)];
}

QColor VlStyle::textColor(int state) const
{
    return m_textColors[size_t(state >= 0 && state < stateCount ? state : VLQT_STYLE_STATE_NORMAL)];
}

void VlStyle::setState(int state)
{
    if (state < 0 || state >= stateCount)
        state = VLQT_STYLE_STATE_NORMAL;
    if (state == m_state)
        return;
    m_state = state;
    refresh();
    emit stateChanged();
}

int VlStyle::stateOf(bool enabled, bool pressed, bool hovered, bool checked) const
{
    if (!enabled)
        return VLQT_STYLE_STATE_DISABLED;
    if (pressed)
        return VLQT_STYLE_STATE_PRESSED;
    if (hovered)
        return VLQT_STYLE_STATE_HOVERED;
    if (checked)
        return VLQT_STYLE_STATE_CHECKED;
    return VLQT_STYLE_STATE_NORMAL;
}

const VlStyle::Cell* VlStyle::resolve(Slot slot, int state) const
{
    const auto& states = m_cells[size_t(slot)];
    if (state >= 0 && state < stateCount && states[size_t(state)].set)
        return &states[size_t(state)];
    if (states[VLQT_STYLE_STATE_NORMAL].set)
        return &states[VLQT_STYLE_STATE_NORMAL];
    return nullptr;
}

QColor VlStyle::colorAt(Slot slot, int state) const
{
    const Cell* c = resolve(slot, state);
    return c ? toColor(c->f) : QColor(Qt::transparent);
}

float VlStyle::numberAt(Slot slot, int state) const
{
    const Cell* c = resolve(slot, state);
    return c ? c->f[0] : 0;
}

QVariant VlStyle::value(Field field, int state) const
{
    const std::optional<Slot> found = slotOf(quint16(field));
    if (!found)
        return {};
    const Slot slot = *found;
    if (isColorSlot(slot))
        return colorAt(slot, state);
    return qreal(numberAt(slot, state));
}

void VlStyle::refresh()
{
    bool frame = false, text = false, indicator = false, track = false;
    auto mark = [&](Slot slot) {
        switch (slot) {
        case Slot::FrameColor: case Slot::FrameRadius: case Slot::FrameBorderWidth: case Slot::FramePaddingX:
        case Slot::FramePaddingY: case Slot::FrameMinWidth: case Slot::FrameMinHeight:
            frame = true;
            break;
        case Slot::BorderColor: // shared by Frame and Indicator
            frame = indicator = true;
            break;
        case Slot::IndicatorColor: case Slot::IndicatorSize: case Slot::IndicatorRadius: case Slot::IndicatorBorderWidth:
            indicator = true;
            break;
        case Slot::TrackColor: case Slot::TrackFillColor: case Slot::TrackThickness: case Slot::TrackRadius:
            track = true;
            break;
        default:
            break;
        }
    };
    for (size_t i = 0; i < size_t(Slot::Count); ++i) {
        const Slot s = Slot(i);
        if (isColorSlot(s)) {
            const QColor c = colorAt(s, m_state);
            if (c != m_colors[i]) {
                m_colors[i] = c;
                mark(s);
            }
        } else {
            const qreal n = numberAt(s, m_state);
            if (n != m_numbers[i]) {
                m_numbers[i] = n;
                mark(s);
            }
        }
    }
    const QFont& font = m_fonts[size_t(m_state)];
    if (!(font == m_font) || font.families() != m_font.families()) {
        m_font = font;
        text = true;
    }
    if (m_textColors[size_t(m_state)] != m_textColor) {
        m_textColor = m_textColors[size_t(m_state)];
        text = true;
    }
    if (frame)
        emit m_frame.changed();
    if (text)
        emit m_text.changed();
    if (indicator)
        emit m_indicator.changed();
    if (track)
        emit m_track.changed();
}

// ---------------------------------------------------------------------------------------------

void registerStyleTypes()
{
    qmlRegisterUncreatableType<VlStyle>("VLQt.Style", 1, 0, "VlStyle",
        QStringLiteral("VlStyle is an attached object (VlStyle.state, VlStyle.frame ...)"));
}

} // namespace vlqt
