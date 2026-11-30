#include "elements/text_style.h"
#include "app/fonts.h"
#include "wire.h"

#include <QtGui/QGuiApplication>

#include <algorithm>

namespace vlqt {

namespace {

/* The one value type of a field, 0 = unknown field (protocol.h vlqt_text_style_field). */
quint8 fieldValueType(quint16 field)
{
    switch (field) {
    case VLQT_TEXT_STYLE_FIELD_FONT_FAMILY: return VLQT_VALUE_TYPE_STRING;
    case VLQT_TEXT_STYLE_FIELD_FONT_SIZE:
    case VLQT_TEXT_STYLE_FIELD_LINE_HEIGHT:
    case VLQT_TEXT_STYLE_FIELD_LETTER_SPACING:
        return VLQT_VALUE_TYPE_F32;
    case VLQT_TEXT_STYLE_FIELD_WEIGHT: return VLQT_VALUE_TYPE_I32;
    case VLQT_TEXT_STYLE_FIELD_ITALIC:
    case VLQT_TEXT_STYLE_FIELD_UNDERLINE:
    case VLQT_TEXT_STYLE_FIELD_STRIKEOUT:
        return VLQT_VALUE_TYPE_BOOL;
    case VLQT_TEXT_STYLE_FIELD_COLOR: return VLQT_VALUE_TYPE_COLOR;
    case VLQT_TEXT_STYLE_FIELD_VARIABLE_AXES: return VLQT_VALUE_TYPE_TAG_F32_LIST;
    case VLQT_TEXT_STYLE_FIELD_FEATURES: return VLQT_VALUE_TYPE_TAG_U32_LIST;
    default: return 0;
    }
}

/* One entry, checked: its slot, field, value type and value bytes (nullptr for UNSET). */
struct Entry {
    quint16 slot = 0;
    quint16 field = 0;
    quint8 type = 0;
    const unsigned char* value = nullptr;
    qint64 valueLen = 0;
};

int readEntry(WireReader& r, int index, Entry& e, std::string& err)
{
    const std::string label = "text style entry #" + std::to_string(index);
    if (r.remaining() < VLQT_TEXT_STYLE_ENTRY_HEADER_SIZE) {
        err = label + ": truncated entry";
        return VLQT_ERR_BAD_LENGTH;
    }
    e.slot = r.u16();
    e.field = r.u16();
    e.type = r.u8();
    const quint8 r0 = r.u8(), r1 = r.u8(), r2 = r.u8();
    if (r0 != 0 || r1 != 0 || r2 != 0) {
        err = label + ": reserved bytes not 0";
        return VLQT_ERR_BAD_ARGUMENT;
    }
    const quint8 expected = fieldValueType(e.field);
    if (expected == 0) {
        err = label + ": unknown field " + std::to_string(e.field);
        return VLQT_ERR_BAD_ARGUMENT;
    }
    if (e.type == VLQT_TEXT_STYLE_UNSET) {
        e.value = nullptr;
        e.valueLen = 0;
        return VLQT_OK;
    }
    if (e.type != expected) {
        err = label + ": value type " + std::to_string(e.type) + " for field " + std::to_string(e.field) + ", expected "
            + std::to_string(expected);
        return VLQT_ERR_BAD_ARGUMENT;
    }
    switch (e.type) {
    case VLQT_VALUE_TYPE_STRING: e.valueLen = 4 + qint64(r.peek<quint32>()); break;
    case VLQT_VALUE_TYPE_TAG_F32_LIST:
    case VLQT_VALUE_TYPE_TAG_U32_LIST: {
        const quint32 count = r.peek<quint32>();
        if (count > quint32(VLQT_LIST_VALUE_MAX_COUNT)) {
            err = label + ": " + std::to_string(count) + " tags, at most " + std::to_string(VLQT_LIST_VALUE_MAX_COUNT);
            return VLQT_ERR_BAD_ARGUMENT;
        }
        e.valueLen = 4 + qint64(count) * 8;
        break;
    }
    default: e.valueLen = valueSize(e.type); break;
    }
    e.value = r.bytes(e.valueLen);
    if (!e.value) {
        err = label + ": entry exceeds the payload";
        return VLQT_ERR_BAD_LENGTH;
    }
    // The padding of the last entry may lie outside the payload (like SET_STYLE).
    r.align();
    return VLQT_OK;
}

template <class V>
std::vector<std::pair<quint32, V>> readTags(const unsigned char* p)
{
    const quint32 count = readLE<quint32>(p);
    std::vector<std::pair<quint32, V>> tags;
    tags.reserve(count);
    for (quint32 i = 0; i < count; ++i)
        tags.emplace_back(readLE<quint32>(p + 4 + i * 8), readLE<V>(p + 8 + i * 8));
    return tags;
}

void store(TextStyleSlot& s, const Entry& e)
{
    const bool set = e.value != nullptr;
    const unsigned char* p = e.value;
    switch (e.field) {
    case VLQT_TEXT_STYLE_FIELD_FONT_FAMILY:
        s.fontFamily = set ? std::optional(QString::fromUtf8(reinterpret_cast<const char*>(p + 4), qsizetype(e.valueLen - 4)))
                           : std::nullopt;
        break;
    case VLQT_TEXT_STYLE_FIELD_FONT_SIZE: s.fontSize = set ? std::optional(readLE<float>(p)) : std::nullopt; break;
    case VLQT_TEXT_STYLE_FIELD_WEIGHT: s.weight = set ? std::optional(int(readLE<qint32>(p))) : std::nullopt; break;
    case VLQT_TEXT_STYLE_FIELD_ITALIC: s.italic = set ? std::optional(p[0] != 0) : std::nullopt; break;
    case VLQT_TEXT_STYLE_FIELD_COLOR:
        s.color = set ? std::optional(QColor::fromRgbF(readLE<float>(p), readLE<float>(p + 4), readLE<float>(p + 8), readLE<float>(p + 12)))
                      : std::nullopt;
        break;
    case VLQT_TEXT_STYLE_FIELD_LINE_HEIGHT: s.lineHeight = set ? std::optional(readLE<float>(p)) : std::nullopt; break;
    case VLQT_TEXT_STYLE_FIELD_LETTER_SPACING: s.letterSpacing = set ? std::optional(readLE<float>(p)) : std::nullopt; break;
    case VLQT_TEXT_STYLE_FIELD_UNDERLINE: s.underline = set ? std::optional(p[0] != 0) : std::nullopt; break;
    case VLQT_TEXT_STYLE_FIELD_STRIKEOUT: s.strikeout = set ? std::optional(p[0] != 0) : std::nullopt; break;
    case VLQT_TEXT_STYLE_FIELD_VARIABLE_AXES:
        s.axes = set ? std::optional(readTags<float>(p)) : std::nullopt;
        break;
    case VLQT_TEXT_STYLE_FIELD_FEATURES:
        s.features = set ? std::optional(readTags<quint32>(p)) : std::nullopt;
        break;
    default: break; // unknown fields are refused by readEntry
    }
}

} // namespace

void applyTextStyleToFont(const TextStyleSlot& s, QFont& font)
{
    if (s.fontFamily)
        font.setFamily(resolveFontFamily(*s.fontFamily));
    if (s.fontSize) {
        const float v = *s.fontSize;
        font.setPixelSize(qMax(1, qRound(!(v > 0) ? 1.0f : std::min(v, 1e6f))));
    }
    if (s.weight)
        font.setWeight(QFont::Weight(std::clamp(*s.weight, 1, 1000)));
    if (s.italic)
        font.setItalic(*s.italic);
    if (s.letterSpacing)
        font.setLetterSpacing(QFont::AbsoluteSpacing, *s.letterSpacing);
    if (s.underline)
        font.setUnderline(*s.underline);
    if (s.strikeout)
        font.setStrikeOut(*s.strikeout);
    // An unset list keeps the axes and features of font; a set one is applied in wire order (a later duplicate wins).
    if (s.axes)
        for (const auto& [tag, value] : *s.axes)
            if (const auto t = QFont::Tag::fromValue(tag))
                font.setVariableAxis(*t, value);
    if (s.features)
        for (const auto& [tag, value] : *s.features)
            if (const auto t = QFont::Tag::fromValue(tag))
                font.setFeature(*t, value);
}

QString resolveFontFamily(const QString& family)
{
    if (family.isEmpty())
        return QGuiApplication::font().family();
    warnMissingFontFamily(family);
    return family;
}

bool pixelSizeFromWire(float size, int& px, std::string& err)
{
    if (!(size > 0)) {
        err = "font size must be > 0";
        return false;
    }
    // Clamped before the rounding: qRound of a float above INT_MAX is undefined.
    px = qMax(1, qRound(std::min(size, 1e6f)));
    return true;
}

bool renderTypeFromWire(qint32 wire, QSGTextNode::RenderType& out, std::string& err)
{
    switch (wire) {
    case 0: out = QSGTextNode::QtRendering; return true;
    case 1: out = QSGTextNode::CurveRendering; return true;
    case 2: out = QSGTextNode::NativeRendering; return true;
    }
    err = "invalid render type " + std::to_string(wire);
    return false;
}

QString describeFont(const QFont& f)
{
    auto tags = [](QList<QFont::Tag> list, auto value) {
        std::sort(list.begin(), list.end(), [](QFont::Tag a, QFont::Tag b) { return a.value() < b.value(); });
        QStringList parts;
        for (const QFont::Tag& t : list)
            parts << QString::fromLatin1(t.toString()) + QLatin1Char(':') + QString::number(value(t));
        return parts.join(QLatin1Char(','));
    };
    QString out;
    out += QStringLiteral("family=%1\npixelSize=%2\nweight=%3\nitalic=%4\nunderline=%5\nstrikeout=%6\nletterSpacing=%7\n")
               .arg(f.family()).arg(f.pixelSize()).arg(int(f.weight())).arg(f.italic()).arg(f.underline()).arg(f.strikeOut())
               .arg(f.letterSpacing());
    out += QStringLiteral("axes=") + tags(f.variableAxisTags(), [&](QFont::Tag t) { return f.variableAxisValue(t); }) + QLatin1Char('\n');
    out += QStringLiteral("features=") + tags(f.featureTags(), [&](QFont::Tag t) { return f.featureValue(t); }) + QLatin1Char('\n');
    return out;
}

int decodeTextStyles(WireReader& r, int count, quint16 flags, TextStyleTable& table, std::string& err)
{
    if ((flags & ~quint16(VLQT_TEXT_STYLE_SET_CLEAR)) != 0) {
        err = "SET_TEXT_STYLES: unknown flags " + std::to_string(flags);
        return VLQT_ERR_BAD_ARGUMENT;
    }
    // Pass 1: check every entry, so a malformed command changes nothing.
    WireReader check = r;
    for (int i = 0; i < count; ++i) {
        Entry e;
        const int rc = readEntry(check, i, e, err);
        if (rc != VLQT_OK)
            return rc;
    }
    if (check.remaining() != 0) {
        err = "SET_TEXT_STYLES: " + std::to_string(check.remaining()) + " bytes after the last entry";
        return VLQT_ERR_BAD_LENGTH;
    }
    // Pass 2: apply.
    table.changed.clear();
    if (flags & VLQT_TEXT_STYLE_SET_CLEAR) {
        for (size_t s = 0; s < table.styles.size(); ++s)
            table.changed.push_back(quint16(s));
        std::fill(table.styles.begin(), table.styles.end(), TextStyleSlot{});
    }
    for (int i = 0; i < count; ++i) {
        Entry e;
        readEntry(r, i, e, err);
        if (e.slot >= table.styles.size())
            table.styles.resize(size_t(e.slot) + 1);
        store(table.styles[e.slot], e);
        table.changed.push_back(e.slot);
    }
    std::sort(table.changed.begin(), table.changed.end());
    table.changed.erase(std::unique(table.changed.begin(), table.changed.end()), table.changed.end());
    return VLQT_OK;
}

} // namespace vlqt
