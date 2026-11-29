/* elements/text_style.h - the style table of an element: what SET_TEXT_STYLES (protocol.h) sends, decoded into one record
 * per slot. TEXT and RICH_TEXT: slot 0 is the Style pin, higher slots belong to later users (roles, spans). A styled widget:
 * slot = style state (VlStyle, style/vl_style.h). The table only holds the values: laying them over the element is the apply
 * of its type (TEXT: applyTextStylesToText in type_text.cpp; RICH_TEXT: applyTextStylesToRichText in type_rich_text.cpp;
 * widgets: VlStyle::setTextStyles); applyTextStyleToFont is shared by all. Also the wire rules of the pins both text
 * elements share (font size, render type). */
#pragma once

#include <QtCore/QString>
#include <QtCore/QtTypes>
#include <QtGui/QColor>
#include <QtGui/QFont>
#include <QtQuick/QSGTextNode>

#include <optional>
#include <string>
#include <utility>
#include <vector>

namespace vlqt {

class WireReader;      // wire.h
struct ElementEntry;   // elements/element_entry.h

/* The fields of one slot; an empty optional = unset (inherited). Values as sent: the decoder checks the format, not ranges
 * (a font size <= 0 or a weight outside 1..1000 arrive as sent; the apply clamps). */
struct TextStyleSlot {
    std::optional<QString> fontFamily;   // "" = the default family of the app
    std::optional<float> fontSize;       // pixel size
    std::optional<int> weight;           // 1..1000
    std::optional<bool> italic;
    std::optional<QColor> color;         // straight alpha
    std::optional<float> lineHeight;     // proportional
    std::optional<float> letterSpacing;  // logical pixels
    std::optional<bool> underline;
    std::optional<bool> strikeout;
    std::optional<std::vector<std::pair<quint32, float>>> axes;       // (tag, value), wire order; a later duplicate wins
    std::optional<std::vector<std::pair<quint32, quint32>>> features; // (tag, value), wire order; a later duplicate wins
};

/* The values of the element's own pins (Font Family .. Letter Spacing, Color, Line Height) once a style table exists: the
 * pins write here, and applyTextStylesToText lays the set fields of slot 0 over them onto the item, so an unset field
 * shows the pin value again. known = filled from the item by the first apply (the pins set before were written to it). */
struct TextPins {
    QFont font;
    QColor color;
    float lineHeight = 1;
    bool known = false;
};

/* The style table of one element (ElementEntry::textStyles, made by the first SET_TEXT_STYLES). */
struct TextStyleTable {
    std::vector<TextStyleSlot> styles; // index = slot; grows to the highest slot sent
    std::vector<quint16> changed;     // slots the last SET_TEXT_STYLES touched, ascending, each once (all of them after CLEAR)
    TextPins pins;                    // TEXT only
};

/* Decodes the entries of a SET_TEXT_STYLES after its u32 id, u16 count and u16 flags into table: validates every entry
 * first, then applies them, so a malformed command changes nothing. Returns VLQT_OK or an error code with err set. */
int decodeTextStyles(WireReader& r, int count, quint16 flags, TextStyleTable& table, std::string& err);

/* Lays the set font fields of s over font: family, size, weight, italic, letter spacing, underline, strikeout, axes and
 * features (color and line height are not font fields). An empty family is the default family of the app; a family the
 * system lacks is reported once. Size and weight arrive as sent and are clamped here (size >= 1, weight 1..1000). */
void applyTextStyleToFont(const TextStyleSlot& s, QFont& font);

/* FONT_FAMILY pin and style field: empty = the default family of the app (as a fresh Text); a family the system lacks is
 * reported once. */
QString resolveFontFamily(const QString& family);

/* FONT_SIZE pin of TEXT and RICH_TEXT: QFont pixel sizes are integers, a fractional size is rounded (scale via TRANSFORM
 * for smooth zooms). Returns false + err for a size <= 0 (or NaN). */
bool pixelSizeFromWire(float size, int& px, std::string& err);

/* RENDER_TYPE of TEXT and RICH_TEXT: the wire value (0 distance field, 1 curve, 2 native) as Qt's render type, which orders
 * them differently. QQuickText::RenderType has the values of QSGTextNode::RenderType (type_text.cpp checks it). */
bool renderTypeFromWire(qint32 wire, QSGTextNode::RenderType& out, std::string& err);

/* Test hooks: a font as "key=value" lines (family, pixelSize, weight, italic, underline, strikeout, letterSpacing, axes,
 * features; the last two as tag:value pairs, sorted by tag). */
QString describeFont(const QFont& f);

/* TEXT (type_text.cpp): lays the slots of n.textStyles listed in changed over the element's pins. */
void applyTextStylesToText(ElementEntry& n);

/* TEXT, test hook of vlqt_test_text_font: describeFont of the QQuickText plus color and lineHeight. */
QString describeTextFont(ElementEntry& n);

/* RICH_TEXT (type_rich_text.cpp): lays the slots of n.textStyles listed in changed over the item (RichTextItem::applyStyleSlot). */
void applyTextStylesToRichText(ElementEntry& n);

/* RICH_TEXT (type_rich_text.cpp): decodes the count runs of a SET_RICH_TEXT after its u32 id and u32 runCount, checks them
 * all, then gives them to the item (RichTextItem::setRuns). Returns VLQT_OK or an error code with err set. */
int applyRichTextRuns(ElementEntry& n, WireReader& r, quint32 count, std::string& err);

/* RICH_TEXT, test hook of vlqt_test_text_font: describeFont of the document's default font plus color, lineHeight,
 * renderType, textFormat, the document size at the item's width, fontScale, the run counters (runs, runBuilds,
 * slotApplications, rangeApplications, blockMeasures: RichTextItem::RunStats) and naturalWidth. */
QString describeRichTextFont(ElementEntry& n);

/* RICH_TEXT, test hook of vlqt_test_rich_text_format: the format at the first character of the first occurrence of find in
 * the document's text (polished first), empty if find is not there. */
QString describeRichTextRange(ElementEntry& n, const QString& find);

} // namespace vlqt
