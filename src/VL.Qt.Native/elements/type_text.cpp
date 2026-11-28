#include "elements/element_types.h"
#include "elements/text_style.h"
#include "app/fonts.h"

#include <QtCore/QStringList>
#include <QtGui/QFont>
#include <QtGui/QGuiApplication>
#include <QtQml/QQmlParserStatus>
#include <QtQuick/private/qquicktext_p.h> // QQuickText: built in C++, typed setters

#include <algorithm>

namespace vlqt {

namespace {

// ---------------------------------------------------------------------------------------------
// Text: a QQuickText built in C++, written through its typed setters (no QVariant per SET). A font field is a copy of
// the item's QFont (implicitly shared) with the one field changed, written back only when the field differs. With a style
// table (SET_TEXT_STYLES, below) the pins write TextStyleTable::pins instead and composeText lays slot 0 over them.

QQuickItem* makeText()
{
    // The QML creation order, as for a Text {} element: classBegin, properties, componentComplete (both are protected
    // in the class, public in QQmlParserStatus). Text lays out only after componentComplete.
    auto* t = new QQuickText();
    QQmlParserStatus* status = t;
    status->classBegin();
    // PlainText: the C# element is plain text, Qt's default AutoText would interpret markup. minimumPixelSize 1 lets
    // fontSizeMode Fit shrink freely; lineHeight is proportional.
    t->setTextFormat(QQuickText::PlainText);
    t->setMinimumPixelSize(1);
    t->setLineHeightMode(QQuickText::ProportionalHeight);
    status->componentComplete();
    return t;
}

QQuickText* text(ElementEntry& n) { return static_cast<QQuickText*>(n.item); }

// The one place that writes the font: drops the metrics the debug overlay cached for it (diagnostics/debug_overlay.cpp).
void setFont(ElementEntry& n, const QFont& font)
{
    if (text(n)->font() == font)
        return;
    text(n)->setFont(font);
    n.fontMetricsValid = false;
}

// The pin values once the element has a style table (null before: the pins write the item directly).
TextPins* pinValues(ElementEntry& n)
{
    return n.textStyles && n.textStyles->pins.known ? &n.textStyles->pins : nullptr;
}

void composeText(ElementEntry& n);

// The font the pins stand for, and its write: into the pin values, then laid under the style, or straight onto the item.
QFont pinFont(ElementEntry& n)
{
    const TextPins* pins = pinValues(n);
    return pins ? pins->font : text(n)->font();
}

void setPinFont(ElementEntry& n, const QFont& font)
{
    if (TextPins* pins = pinValues(n)) {
        pins->font = font;
        composeText(n);
    } else {
        setFont(n, font);
    }
}

bool setText(Elements&,ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    text(n)->setText(toQString(v));
    return true;
}

bool setColor(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    const QColor color = toColor(v.f);
    if (TextPins* pins = pinValues(n)) {
        pins->color = color;
        composeText(n);
    } else {
        text(n)->setColor(color);
    }
    return true;
}

bool setFontFamily(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    // Empty = default family (QGuiApplication font, like a fresh Text).
    const QString family = v.utf8.isEmpty() ? QGuiApplication::font().family() : toQString(v);
    if (!v.utf8.isEmpty())
        warnMissingFontFamily(family);
    QFont font = pinFont(n);
    if (font.family() != family) {
        font.setFamily(family);
        setPinFont(n, font);
    }
    return true;
}

bool setFontPixelSize(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    // QFont pixel sizes are integers; fractional sizes are rounded (scale via TRANSFORM for smooth zooms). Clamped
    // before the rounding: qRound of a float above INT_MAX is undefined.
    if (!(v.f[0] > 0)) {
        err = "font size must be > 0";
        return false;
    }
    const int px = qMax(1, qRound(std::min(v.f[0], 1e6f)));
    QFont font = pinFont(n);
    if (font.pixelSize() != px) {
        font.setPixelSize(px);
        setPinFont(n, font);
    }
    return true;
}

bool setFontWeight(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (v.i < 1 || v.i > 1000) {
        err = "font weight must be 1..1000";
        return false;
    }
    QFont font = pinFont(n);
    if (font.weight() != QFont::Weight(v.i)) {
        font.setWeight(QFont::Weight(v.i));
        setPinFont(n, font);
    }
    return true;
}

bool setFontItalic(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    QFont font = pinFont(n);
    if (font.italic() != v.b) {
        font.setItalic(v.b);
        setPinFont(n, font);
    }
    return true;
}

bool setLetterSpacing(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    QFont font = pinFont(n);
    if (font.letterSpacingType() != QFont::AbsoluteSpacing || font.letterSpacing() != v.f[0]) {
        font.setLetterSpacing(QFont::AbsoluteSpacing, v.f[0]);
        setPinFont(n, font);
    }
    return true;
}

bool setLineHeight(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    if (TextPins* pins = pinValues(n)) {
        pins->lineHeight = v.f[0];
        composeText(n);
    } else {
        text(n)->setLineHeight(v.f[0]);
    }
    return true;
}

/* i32 enum property of QQuickText: only the listed Qt values are accepted. */
template <class E, void (QQuickText::*Set)(E), int... Allowed>
bool setTextEnum(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (!checkEnum<Allowed...>(v, err))
        return false;
    (text(n)->*Set)(static_cast<E>(v.i));
    return true;
}

// The wire value of VLQT_PROPERTY_RENDER_TYPE (0 distance field, 1 curve, 2 native) as Qt's render type, which orders
// them differently. Kept in one place so the rich-text element can move it to a shared header.
bool renderTypeFromWire(const Value& v, QQuickText::RenderType& out, std::string& err)
{
    switch (v.i) {
    case 0: out = QQuickText::QtRendering; return true;
    case 1: out = QQuickText::CurveRendering; return true;
    case 2: out = QQuickText::NativeRendering; return true;
    }
    err = "invalid render type " + std::to_string(v.i);
    return false;
}

bool setRenderType(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    QQuickText::RenderType type;
    if (!renderTypeFromWire(v, type, err))
        return false;
    text(n)->setRenderType(type);
    return true;
}

std::vector<PropDef> textProps()
{
    return {
        {VLQT_PROPERTY_TEXT, VLQT_VALUE_TYPE_STRING, setText, nullptr},
        {VLQT_PROPERTY_FONT_FAMILY, VLQT_VALUE_TYPE_STRING, setFontFamily, nullptr},
        {VLQT_PROPERTY_FONT_SIZE, VLQT_VALUE_TYPE_F32, setFontPixelSize, nullptr},
        {VLQT_PROPERTY_FONT_WEIGHT, VLQT_VALUE_TYPE_I32, setFontWeight, nullptr},
        {VLQT_PROPERTY_FONT_ITALIC, VLQT_VALUE_TYPE_BOOL, setFontItalic, nullptr},
        {VLQT_PROPERTY_COLOR, VLQT_VALUE_TYPE_COLOR, setColor, nullptr},
        // Qt::AlignLeft/Right/HCenter/Justify, Qt::AlignTop/Bottom/VCenter
        {VLQT_PROPERTY_HORIZONTAL_ALIGNMENT, VLQT_VALUE_TYPE_I32,
         setTextEnum<QQuickText::HAlignment, &QQuickText::setHAlign, Qt::AlignLeft, Qt::AlignRight, Qt::AlignHCenter, Qt::AlignJustify>, nullptr},
        {VLQT_PROPERTY_VERTICAL_ALIGNMENT, VLQT_VALUE_TYPE_I32,
         setTextEnum<QQuickText::VAlignment, &QQuickText::setVAlign, Qt::AlignTop, Qt::AlignBottom, Qt::AlignVCenter>, nullptr},
        // Text.NoWrap/WordWrap/WrapAnywhere/Wrap
        {VLQT_PROPERTY_WRAP_MODE, VLQT_VALUE_TYPE_I32,
         setTextEnum<QQuickText::WrapMode, &QQuickText::setWrapMode, QQuickText::NoWrap, QQuickText::WordWrap, QQuickText::WrapAnywhere, QQuickText::Wrap>, nullptr},
        // Text.ElideLeft/Right/Middle/None
        {VLQT_PROPERTY_ELIDE, VLQT_VALUE_TYPE_I32,
         setTextEnum<QQuickText::TextElideMode, &QQuickText::setElideMode, QQuickText::ElideLeft, QQuickText::ElideRight, QQuickText::ElideMiddle, QQuickText::ElideNone>, nullptr},
        {VLQT_PROPERTY_LINE_HEIGHT, VLQT_VALUE_TYPE_F32, setLineHeight, nullptr},
        {VLQT_PROPERTY_LETTER_SPACING, VLQT_VALUE_TYPE_F32, setLetterSpacing, nullptr},
        // Text.FixedSize/HorizontalFit/VerticalFit/Fit
        {VLQT_PROPERTY_FONT_SIZE_MODE, VLQT_VALUE_TYPE_I32,
         setTextEnum<QQuickText::FontSizeMode, &QQuickText::setFontSizeMode, QQuickText::FixedSize, QQuickText::HorizontalFit, QQuickText::VerticalFit, QQuickText::Fit>, nullptr},
        {VLQT_PROPERTY_RENDER_TYPE, VLQT_VALUE_TYPE_I32, setRenderType, nullptr},
    };
}

} // namespace

// ---------------------------------------------------------------------------------------------
// Style table (SET_TEXT_STYLES): slot 0 is the Style pin, laid over the pins above (cascade: pins < Style). A set field wins
// over its pin, an unset one shows the pin again; so the pin values have to stay known when a field overrides them, and a
// later SET of a pin must not undo a set field. Underline, strikeout, axes and features have no pin (QFont defaults).

namespace {

// Pixel size and weight of a set style field: the wire carries the values as sent, the apply clamps them (the pins refuse
// a bad value instead, they have an error line to show it).
int stylePixelSize(float v) { return qMax(1, qRound(!(v > 0) ? 1.0f : std::min(v, 1e6f))); }
int styleWeight(int v) { return std::clamp(v, 1, 1000); }

// The item as the pins plus the set fields of slot 0 say. Idempotent: every field goes through a setter that does nothing
// when the value is the same, so a field that did not change costs a comparison and nothing reaches the layout.
void composeText(ElementEntry& n)
{
    const TextStyleTable& table = *n.textStyles;
    const TextPins& pins = table.pins;
    const TextStyleSlot* style = table.styles.empty() ? nullptr : &table.styles[0];
    QFont font = pins.font;
    QColor color = pins.color;
    float lineHeight = pins.lineHeight;
    if (style) {
        if (style->fontFamily) {
            // Empty = default family, as for the pin.
            font.setFamily(style->fontFamily->isEmpty() ? QGuiApplication::font().family() : *style->fontFamily);
            warnMissingFontFamily(*style->fontFamily);
        }
        if (style->fontSize)
            font.setPixelSize(stylePixelSize(*style->fontSize));
        if (style->weight)
            font.setWeight(QFont::Weight(styleWeight(*style->weight)));
        if (style->italic)
            font.setItalic(*style->italic);
        if (style->letterSpacing)
            font.setLetterSpacing(QFont::AbsoluteSpacing, *style->letterSpacing);
        if (style->underline)
            font.setUnderline(*style->underline);
        if (style->strikeout)
            font.setStrikeOut(*style->strikeout);
        // The pin font has no axes or features: an unset list is the QFont default, a set one is applied in wire order.
        if (style->axes)
            for (const auto& [tag, value] : *style->axes)
                if (const auto t = QFont::Tag::fromValue(tag))
                    font.setVariableAxis(*t, value);
        if (style->features)
            for (const auto& [tag, value] : *style->features)
                if (const auto t = QFont::Tag::fromValue(tag))
                    font.setFeature(*t, value);
        if (style->color)
            color = *style->color;
        if (style->lineHeight)
            lineHeight = *style->lineHeight;
    }
    setFont(n, font);
    text(n)->setColor(color);
    text(n)->setLineHeight(lineHeight);
}

} // namespace

void applyTextStylesToText(ElementEntry& n)
{
    TextStyleTable& table = *n.textStyles;
    if (std::find(table.changed.begin(), table.changed.end(), quint16(0)) == table.changed.end())
        return; // only other slots (roles, spans) changed
    if (!table.pins.known) {
        // The pins set so far went to the item: it holds their value from now on.
        table.pins.font = text(n)->font();
        table.pins.color = text(n)->color();
        table.pins.lineHeight = float(text(n)->lineHeight());
        table.pins.known = true;
    }
    composeText(n);
}

QString describeTextFont(ElementEntry& n)
{
    const QFont f = text(n)->font();
    auto tags = [](QList<QFont::Tag> list, auto value) {
        std::sort(list.begin(), list.end(), [](QFont::Tag a, QFont::Tag b) { return a.value() < b.value(); });
        QStringList parts;
        for (const QFont::Tag& t : list)
            parts << QString::fromLatin1(t.toString()) + QLatin1Char(':') + QString::number(value(t));
        return parts.join(QLatin1Char(','));
    };
    QString out;
    out += QStringLiteral("family=%1\npixelSize=%2\nweight=%3\nitalic=%4\nunderline=%5\nstrikeout=%6\n")
               .arg(f.family()).arg(f.pixelSize()).arg(int(f.weight())).arg(f.italic()).arg(f.underline()).arg(f.strikeOut());
    out += QStringLiteral("letterSpacing=%1\ncolor=%2\nlineHeight=%3\n")
               .arg(f.letterSpacing()).arg(text(n)->color().name(QColor::HexArgb)).arg(text(n)->lineHeight());
    out += QStringLiteral("axes=") + tags(f.variableAxisTags(), [&](QFont::Tag t) { return f.variableAxisValue(t); }) + QLatin1Char('\n');
    out += QStringLiteral("features=") + tags(f.featureTags(), [&](QFont::Tag t) { return f.featureValue(t); }) + QLatin1Char('\n');
    return out;
}

TypeDef textType()
{
    return {VLQT_ELEMENT_TYPE_TEXT, "TEXT", nullptr, textProps(), makeText};
}

} // namespace vlqt
