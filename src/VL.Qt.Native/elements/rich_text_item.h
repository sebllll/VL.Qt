/* elements/rich_text_item.h - RichTextItem, the item of a RICH_TEXT element: a QQuickItem that owns a QTextDocument and
 * draws it with the public QSGTextNode::addTextDocument (Qt 6.7+). QQuickText does not expose its document, so Html (and
 * later documents built from runs, roles and links) needs an item of its own; plain text stays a QQuickText (TEXT).
 *
 * The setters only store a value and mark what it invalidates; the work happens once per frame in updatePolish (Scene::polish
 * before a poll, or Qt's polish before a render): the document is parsed again only after a text or format change, its
 * default font set again only after a font or style change, and laid out only after one of these or a width change.
 * A height change or vertical alignment only moves the drawing, except with Autofit that fits the height (VerticalFit, Fit): then
 * the font size is found again (up to 8 layouts, see fitFontSize). Nothing is allocated per frame without a change.
 *
 * Measured size (implicit size, EVENT_MEASURED) as QQuickText: width = the natural width of the text (unwrapped), height =
 * the document height at the item's width. Public Qt API only. */
#pragma once

#include "elements/text_style.h"

#include <QtCore/QString>
#include <QtGui/QColor>
#include <QtGui/QFont>
#include <QtGui/QTextDocument>
#include <QtGui/QTextOption>
#include <QtQuick/QQuickItem>
#include <QtQuick/QSGTextNode>

#include <optional>
#include <vector>

namespace vlqt {

class RichTextItem final : public QQuickItem
{
public:
    /* VLQT_PROPERTY_TEXT_FORMAT: how the text is read. */
    enum class Format : quint8 { PlainText = 0, Html = 1 };

    explicit RichTextItem(QQuickItem* parent = nullptr);

    void setText(const QString& text);
    void setFormat(Format format);
    // The font of the pins (Font Family .. Letter Spacing); slot 0 of the style table is laid over it.
    const QFont& pinFont() const { return pinFont_; }
    void setPinFont(const QFont& font);
    void setPinColor(const QColor& color);
    void setPinLineHeight(float lineHeight);
    void setHAlign(Qt::Alignment align); // Qt::AlignLeft/Right/HCenter/Justify
    void setVAlign(Qt::Alignment align); // Qt::AlignTop/Bottom/VCenter
    void setWrapMode(QTextOption::WrapMode mode);
    void setRenderType(QSGTextNode::RenderType type);
    /* FONT_SIZE_MODE (QQuickText::FontSizeMode values: 0 Fixed, 1 HorizontalFit, 2 VerticalFit, 3 Fit). With a Fit mode one
     * scale factor (at most 1: the font size is the maximum, as on Text) is found by bisection and applied to the document's
     * default font and to every explicit font size in it, see fitFontSize in rich_text_item.cpp. */
    void setFontSizeMode(int mode);
    // Read back (test hook): the factor of the last fit, 1 = none.
    qreal fontScale() const { return scale_; }

    /* Lays one slot of the element's style table over the document. Slot 0 is the Style pin: the default font of the
     * document (applyTextStyleToFont over the pin font), the default text color and the line height. Other slots (roles of
     * 05, spans of 06) are not used yet. */
    void applyStyleSlot(quint16 slot, const TextStyleSlot& style);

    /* The document, laid out for the current state (polishes first). For 05-07: a caller that edits it (char formats of
     * a role, runs) calls invalidateLayout() afterwards; a later text or format change parses the document again and drops
     * such edits.
     * TODO: font sizes that such an edit sets are not scaled by Autofit (only the sizes of the parse are); 05-07 decide. */
    QTextDocument* document();
    /* The document changed outside the setters: lay it out and draw it again (next polish). */
    void invalidateLayout();
    /* The href of the anchor at point (item coordinates), empty if none. */
    QString anchorAt(const QPointF& point);

    // Read back (test hooks): the composed values that reach the text node; the font is document()->defaultFont().
    QColor color() const { return color_; }
    float lineHeight() const;
    QSGTextNode::RenderType renderType() const { return renderType_; }
    Format format() const { return format_; }

protected:
    void updatePolish() override;
    QSGNode* updatePaintNode(QSGNode* old, UpdatePaintNodeData*) override;
    void geometryChange(const QRectF& newGeometry, const QRectF& oldGeometry) override;

private:
    // What a change invalidates, done in updatePolish.
    enum Dirty : quint8 {
        DirtyContent = 1,    // text or format: parse again
        DirtyFont = 2,       // pin font or style: default font of the document
        DirtyLineHeight = 4, // pin or style line height: block formats
        DirtyOption = 8,     // wrap mode, horizontal alignment: default text option
        DirtyWidth = 16,     // item width: layout width only
        DirtyLayout = 32,    // the document was edited from outside (invalidateLayout)
        DirtyFit = 64        // item height or font size mode: only Autofit looks at it
    };
    // After these the natural width is measured again (not only the layout width).
    static constexpr quint8 contentBits = DirtyContent | DirtyFont | DirtyLineHeight | DirtyOption | DirtyLayout;
    void markDirty(quint8 bits);
    // The pin font with the style laid over it, its size times scale (Autofit).
    QFont composedFont(qreal scale = 1) const;
    // The factor on the default font and on the explicit sizes of the fragments; layouts nothing itself.
    void applyScale(qreal scale);
    // Records the explicit font sizes of the parsed document (the baseline applyScale multiplies).
    void collectExplicitSizes();
    // Largest overshoot of the laid-out document against the item for the fitted axes: <= 1 fits.
    qreal overshoot() const;
    // Finds the scale that fits the item (see updatePolish) and leaves the document laid out with it.
    void fitFontSize();
    qreal topOffset() const; // vertical alignment of the document inside the item

    QTextDocument document_;
    QString text_;
    Format format_ = Format::Html;
    QFont pinFont_;
    QColor pinColor_ = Qt::black;
    float pinLineHeight_ = 1;
    std::optional<TextStyleSlot> style_; // slot 0, the Style pin
    QColor color_ = Qt::black;           // composed: style color over the pin
    Qt::Alignment hAlign_ = Qt::AlignLeft;
    Qt::Alignment vAlign_ = Qt::AlignTop;
    QTextOption::WrapMode wrapMode_ = QTextOption::NoWrap;
    QSGTextNode::RenderType renderType_ = QSGTextNode::QtRendering;
    int fontSizeMode_ = 0;               // QQuickText::FixedSize
    // One explicit font size of the parsed document (Html: font-size in a style, a font tag with a size in pt/px).
    struct ExplicitSize
    {
        int position;
        int length;
        bool pixels;
        qreal size;
    };
    std::vector<ExplicitSize> explicitSizes_; // of the last parse, at scale 1
    qreal scale_ = 1;                         // applied to the default font and to explicitSizes_
    qreal naturalWidth_ = 0;             // unwrapped width of the document, valid after the last content/font/option change
    float appliedLineHeight_ = 1;        // line height in the block formats; 1 = the parsed ones of the text
    quint8 dirty_ = DirtyContent | DirtyFont | DirtyOption | DirtyWidth;
};

} // namespace vlqt
