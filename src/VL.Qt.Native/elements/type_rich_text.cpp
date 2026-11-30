#include "elements/element_types.h"
#include "elements/rich_text_item.h"
#include "elements/text_style.h"
#include "wire.h"

#include <QtGui/QFont>
#include <QtGui/QGlyphRun>
#include <QtGui/QRawFont>
#include <QtGui/QTextBlock>
#include <QtGui/QTextCursor>
#include <QtGui/QTextDocument>
#include <QtGui/QTextLayout>
#include <QtGui/QTextList>

namespace vlqt {

namespace {

// ---------------------------------------------------------------------------------------------
// Rich text: a RichTextItem (rich_text_item.h) written through its setters. The properties are those of Text where they
// apply, with the same wire values and checks; ELIDE is checked and ignored (Qt does not elide rich text), FONT_SIZE_MODE
// is kept for Autofit. A font field is a copy of the pin font with the one field changed, written back only when it differs.

QQuickItem* makeRichText() { return new RichTextItem(); }

RichTextItem* item(ElementEntry& n) { return static_cast<RichTextItem*>(n.item); }

template <class Change>
void changeFont(ElementEntry& n, Change change)
{
    QFont font = item(n)->pinFont();
    change(font);
    item(n)->setPinFont(font);
}

bool setText(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    item(n)->setText(toQString(v));
    return true;
}

bool setFormat(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (!checkEnum<int(RichTextItem::Format::PlainText), int(RichTextItem::Format::Html)>(v, err))
        return false;
    item(n)->setFormat(RichTextItem::Format(v.i));
    return true;
}

bool setColor(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    item(n)->setPinColor(toColor(v.f));
    return true;
}

bool setFontFamily(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    const QString family = resolveFontFamily(toQString(v));
    changeFont(n, [&](QFont& f) { f.setFamily(family); });
    return true;
}

bool setFontPixelSize(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    int px = 0;
    if (!pixelSizeFromWire(v.f[0], px, err))
        return false;
    changeFont(n, [&](QFont& f) { f.setPixelSize(px); });
    return true;
}

bool setFontWeight(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (v.i < 1 || v.i > 1000) {
        err = "font weight must be 1..1000";
        return false;
    }
    changeFont(n, [&](QFont& f) { f.setWeight(QFont::Weight(v.i)); });
    return true;
}

bool setFontItalic(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    changeFont(n, [&](QFont& f) { f.setItalic(v.b); });
    return true;
}

bool setLetterSpacing(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    changeFont(n, [&](QFont& f) { f.setLetterSpacing(QFont::AbsoluteSpacing, v.f[0]); });
    return true;
}

bool setLineHeight(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    item(n)->setPinLineHeight(v.f[0]);
    return true;
}

bool setHAlign(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (!checkEnum<Qt::AlignLeft, Qt::AlignRight, Qt::AlignHCenter, Qt::AlignJustify>(v, err))
        return false;
    item(n)->setHAlign(Qt::Alignment(v.i));
    return true;
}

bool setVAlign(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (!checkEnum<Qt::AlignTop, Qt::AlignBottom, Qt::AlignVCenter>(v, err))
        return false;
    item(n)->setVAlign(Qt::Alignment(v.i));
    return true;
}

bool setWrapMode(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    // The values of Text (QQuickText::WrapMode is QTextOption's).
    if (!checkEnum<QTextOption::NoWrap, QTextOption::WordWrap, QTextOption::WrapAnywhere, QTextOption::WrapAtWordBoundaryOrAnywhere>(v, err))
        return false;
    item(n)->setWrapMode(QTextOption::WrapMode(v.i));
    return true;
}

bool setElide(Elements&, ElementEntry&, const ResolvedProp&, const Value& v, std::string& err)
{
    // Text's values (QQuickText ElideLeft 0, Right 1, Middle 2, None 3), accepted so that one Text node can send it to
    // either element; rich text is not elided (docs/text.md).
    return checkEnum<0, 1, 2, 3>(v, err);
}

bool setFontSizeMode(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    // Text's values: QQuickText FixedSize 0, HorizontalFit 1, VerticalFit 2, Fit 3.
    if (!checkEnum<0, 1, 2, 3>(v, err))
        return false;
    item(n)->setFontSizeMode(v.i);
    return true;
}

bool setRenderType(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    QSGTextNode::RenderType type;
    if (!renderTypeFromWire(v.i, type, err))
        return false;
    item(n)->setRenderType(type);
    return true;
}

std::vector<PropDef> richTextProps()
{
    return {
        {VLQT_PROPERTY_TEXT, VLQT_VALUE_TYPE_STRING, setText, nullptr},
        {VLQT_PROPERTY_TEXT_FORMAT, VLQT_VALUE_TYPE_I32, setFormat, nullptr},
        {VLQT_PROPERTY_FONT_FAMILY, VLQT_VALUE_TYPE_STRING, setFontFamily, nullptr},
        {VLQT_PROPERTY_FONT_SIZE, VLQT_VALUE_TYPE_F32, setFontPixelSize, nullptr},
        {VLQT_PROPERTY_FONT_WEIGHT, VLQT_VALUE_TYPE_I32, setFontWeight, nullptr},
        {VLQT_PROPERTY_FONT_ITALIC, VLQT_VALUE_TYPE_BOOL, setFontItalic, nullptr},
        {VLQT_PROPERTY_COLOR, VLQT_VALUE_TYPE_COLOR, setColor, nullptr},
        {VLQT_PROPERTY_HORIZONTAL_ALIGNMENT, VLQT_VALUE_TYPE_I32, setHAlign, nullptr},
        {VLQT_PROPERTY_VERTICAL_ALIGNMENT, VLQT_VALUE_TYPE_I32, setVAlign, nullptr},
        {VLQT_PROPERTY_WRAP_MODE, VLQT_VALUE_TYPE_I32, setWrapMode, nullptr},
        {VLQT_PROPERTY_ELIDE, VLQT_VALUE_TYPE_I32, setElide, nullptr},
        {VLQT_PROPERTY_LINE_HEIGHT, VLQT_VALUE_TYPE_F32, setLineHeight, nullptr},
        {VLQT_PROPERTY_LETTER_SPACING, VLQT_VALUE_TYPE_F32, setLetterSpacing, nullptr},
        {VLQT_PROPERTY_FONT_SIZE_MODE, VLQT_VALUE_TYPE_I32, setFontSizeMode, nullptr},
        {VLQT_PROPERTY_RENDER_TYPE, VLQT_VALUE_TYPE_I32, setRenderType, nullptr},
    };
}

} // namespace

int applyRichTextRuns(ElementEntry& n, WireReader& r, quint32 count, std::string& err)
{
    // Wire format: protocol.h "SET_RICH_TEXT". Every run is checked before the item gets them, so a malformed command
    // changes nothing. A run takes at least its header and two lengths: a larger count cannot fit (and is not reserved).
    if (qint64(count) * (VLQT_RICH_TEXT_RUN_HEADER_SIZE + 8) > r.remaining()) {
        err = "SET_RICH_TEXT: " + std::to_string(count) + " runs do not fit in " + std::to_string(r.remaining()) + " bytes";
        return VLQT_ERR_BAD_LENGTH;
    }
    std::vector<RichTextRun> runs(count);
    for (quint32 i = 0; i < count; ++i) {
        RichTextRun& run = runs[i];
        run.kind = r.u16();
        run.slot = r.u16();
        run.role = r.u16();
        r.u16(); // reserved
        const quint32 textLen = r.u32();
        const unsigned char* text = r.bytes(textLen);
        r.align();
        const quint32 linkLen = r.u32();
        const unsigned char* link = r.bytes(linkLen);
        r.align();
        if (!r.ok()) {
            err = "SET_RICH_TEXT: run " + std::to_string(i) + " is truncated";
            return VLQT_ERR_BAD_LENGTH;
        }
        if (run.kind < VLQT_RICH_TEXT_RUN_SPAN || run.kind > VLQT_RICH_TEXT_RUN_LINE_BREAK) {
            err = "SET_RICH_TEXT: run " + std::to_string(i) + " has the unknown kind " + std::to_string(run.kind);
            return VLQT_ERR_BAD_ARGUMENT;
        }
        if (run.role > VLQT_TEXT_ROLE_LIST_ITEM) {
            err = "SET_RICH_TEXT: run " + std::to_string(i) + " has the unknown role " + std::to_string(run.role);
            return VLQT_ERR_BAD_ARGUMENT;
        }
        if (run.slot != 0 && run.slot < VLQT_TEXT_STYLE_FIRST_SPAN_SLOT) {
            err = "SET_RICH_TEXT: run " + std::to_string(i) + " uses slot " + std::to_string(run.slot)
                + " (0 or " + std::to_string(VLQT_TEXT_STYLE_FIRST_SPAN_SLOT) + "..)";
            return VLQT_ERR_BAD_ARGUMENT;
        }
        run.text = QString::fromUtf8(reinterpret_cast<const char*>(text), qsizetype(textLen));
        run.link = QString::fromUtf8(reinterpret_cast<const char*>(link), qsizetype(linkLen));
    }
    if (r.remaining() != 0) {
        err = "SET_RICH_TEXT: " + std::to_string(r.remaining()) + " bytes after the last run";
        return VLQT_ERR_BAD_LENGTH;
    }
    item(n)->setRuns(std::move(runs));
    return VLQT_OK;
}

void applyTextStylesToRichText(ElementEntry& n)
{
    const TextStyleTable& table = *n.textStyles;
    for (const quint16 slot : table.changed)
        item(n)->applyStyleSlot(slot, table.styles[slot]);
}

QString describeRichTextFont(ElementEntry& n)
{
    RichTextItem* t = item(n);
    // documentWidth/documentHeight: what the document measures at the item's width; fontScale: the factor of the last
    // Autofit; runs and the counters of RichTextItem::RunStats; naturalWidth: the measured (implicit) width.
    // document() polishes first, before the counters and the natural width are read.
    const QTextDocument* doc = t->document();
    const RichTextItem::RunStats& stats = t->runStats();
    return describeFont(doc->defaultFont())
        + QStringLiteral("color=%1\nlineHeight=%2\nrenderType=%3\ntextFormat=%4\ndocumentWidth=%5\ndocumentHeight=%6\nfontScale=%7\n")
              .arg(t->color().name(QColor::HexArgb))
              .arg(t->lineHeight())
              .arg(int(t->renderType()))
              .arg(int(t->format()))
              .arg(doc->idealWidth())
              .arg(doc->size().height())
              .arg(t->fontScale())
        + QStringLiteral("runs=%1\nrunBuilds=%2\nslotApplications=%3\nrangeApplications=%4\nblockMeasures=%5\nnaturalWidth=%6\n")
              .arg(t->runCount())
              .arg(stats.builds)
              .arg(stats.slotApplications)
              .arg(stats.rangeApplications)
              .arg(stats.blockMeasures)
              .arg(t->implicitWidth());
}

QString describeRichTextRange(ElementEntry& n, const QString& find)
{
    QTextDocument* doc = item(n)->document();
    const QTextCursor found = doc->find(find, 0, QTextDocument::FindCaseSensitively);
    if (found.isNull())
        return {};
    const int position = found.selectionStart();
    const QTextBlock block = doc->findBlock(position);
    QTextCursor at(doc);
    at.setPosition(position + 1); // the format of a cursor is that of the character before it
    const QTextCharFormat format = at.charFormat();
    // The size as drawn: the font of the glyph run of the character (heading sizes are relative to the default font).
    int pixelSize = 0;
    QString family;
    if (const QTextLayout* layout = block.layout()) {
        const int inBlock = position - block.position();
        const QTextLine line = layout->lineForTextPosition(inBlock);
        if (line.isValid()) {
            const QList<QGlyphRun> runs = line.glyphRuns(inBlock, 1);
            if (!runs.isEmpty()) {
                const QRawFont raw = runs.first().rawFont();
                pixelSize = qRound(raw.pixelSize());
                family = raw.familyName();
            }
        }
    }
    auto tags = [](auto map) {
        QStringList parts;
        for (auto it = map.cbegin(); it != map.cend(); ++it)
            parts << QString::fromLatin1(it.key().toString()) + QLatin1Char(':') + QString::number(it.value());
        parts.sort();
        return parts.join(QLatin1Char(','));
    };
    const QBrush fg = format.foreground();
    return QStringLiteral("position=%1\nfamily=%2\npixelSize=%3\nweight=%4\nitalic=%5\nunderline=%6\nstrikeout=%7\n"
                          "color=%8\nletterSpacing=%9\n")
               .arg(position)
               .arg(family)
               .arg(pixelSize)
               .arg(format.fontWeight())
               .arg(format.fontItalic())
               .arg(format.fontUnderline())
               .arg(format.fontStrikeOut())
               .arg(fg.style() == Qt::NoBrush ? QStringLiteral("none") : fg.color().name(QColor::HexArgb))
               .arg(format.fontLetterSpacing())
        + QStringLiteral("href=%1\nheadingLevel=%2\nlistItem=%3\nlineHeight=%4\nlineHeightType=%5\naxes=%6\nfeatures=%7\n")
              .arg(format.anchorHref())
              .arg(block.blockFormat().headingLevel())
              .arg(block.textList() != nullptr)
              .arg(block.blockFormat().lineHeight())
              .arg(block.blockFormat().lineHeightType())
              .arg(tags(format.fontVariableAxes()))
              .arg(tags(format.fontFeatures()));
}

TypeDef richTextType()
{
    return {VLQT_ELEMENT_TYPE_RICH_TEXT, "RICH_TEXT", nullptr, richTextProps(), makeRichText};
}

} // namespace vlqt
