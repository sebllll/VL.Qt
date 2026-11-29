#include "elements/rich_text_item.h"

#include <QtGui/QAbstractTextDocumentLayout>
#include <QtGui/QGuiApplication>
#include <QtGui/QPalette>
#include <QtGui/QTextBlockFormat>
#include <QtGui/QTextCursor>
#include <QtQuick/QQuickWindow>

namespace vlqt {

RichTextItem::RichTextItem(QQuickItem* parent) : QQuickItem(parent)
{
    setFlag(ItemHasContents);
    // As QQuickText: no margin around the text; no undo stack for a document only QtNative edits.
    document_.setDocumentMargin(0);
    document_.setUndoRedoEnabled(false);
    polish();
}

void RichTextItem::markDirty(quint8 bits)
{
    dirty_ |= bits;
    polish();
}

void RichTextItem::setText(const QString& text)
{
    if (text_ == text)
        return;
    text_ = text;
    markDirty(DirtyContent);
}

void RichTextItem::setFormat(Format format)
{
    if (format_ == format)
        return;
    format_ = format;
    markDirty(DirtyContent);
}

void RichTextItem::setPinFont(const QFont& font)
{
    if (pinFont_ == font)
        return;
    pinFont_ = font;
    markDirty(DirtyFont);
}

void RichTextItem::setPinColor(const QColor& color)
{
    pinColor_ = color;
    const QColor composed = style_ && style_->color ? *style_->color : pinColor_;
    if (composed != color_) {
        color_ = composed;
        update();
    }
}

void RichTextItem::setPinLineHeight(float lineHeight)
{
    if (pinLineHeight_ == lineHeight)
        return;
    pinLineHeight_ = lineHeight;
    markDirty(DirtyLineHeight);
}

void RichTextItem::setHAlign(Qt::Alignment align)
{
    if (hAlign_ == align)
        return;
    hAlign_ = align;
    markDirty(DirtyOption);
}

void RichTextItem::setVAlign(Qt::Alignment align)
{
    // Moves the drawing only (topOffset), no layout.
    if (vAlign_ == align)
        return;
    vAlign_ = align;
    update();
}

void RichTextItem::setWrapMode(QTextOption::WrapMode mode)
{
    if (wrapMode_ == mode)
        return;
    wrapMode_ = mode;
    markDirty(DirtyOption);
}

void RichTextItem::setRenderType(QSGTextNode::RenderType type)
{
    if (renderType_ == type)
        return;
    renderType_ = type;
    update();
}

void RichTextItem::setFontSizeMode(int mode)
{
    // TODO: Autofit of rich text reads it in updatePolish; until then it has no effect.
    fontSizeMode_ = mode;
}

void RichTextItem::applyStyleSlot(quint16 slot, const TextStyleSlot& style)
{
    // TODO: role slots (05, TextStyleSheet) and span slots (06) as char formats of their cursor ranges.
    if (slot != 0)
        return;
    style_ = style;
    markDirty(DirtyFont | DirtyLineHeight);
    setPinColor(pinColor_); // the composed color: the style's over the pin
}

QTextDocument* RichTextItem::document()
{
    ensurePolished();
    return &document_;
}

void RichTextItem::invalidateLayout()
{
    markDirty(DirtyLayout);
}

QString RichTextItem::anchorAt(const QPointF& point)
{
    ensurePolished();
    return document_.documentLayout()->anchorAt(point - QPointF(0, topOffset()));
}

float RichTextItem::lineHeight() const
{
    return style_ && style_->lineHeight ? *style_->lineHeight : pinLineHeight_;
}

QFont RichTextItem::composedFont() const
{
    QFont font = pinFont_;
    if (style_)
        applyTextStyleToFont(*style_, font);
    return font;
}

qreal RichTextItem::topOffset() const
{
    const qreal free = height() - document_.size().height();
    if (vAlign_ & Qt::AlignBottom)
        return free;
    if (vAlign_ & Qt::AlignVCenter)
        return free / 2;
    return 0;
}

void RichTextItem::updatePolish()
{
    // Only after a change: Scene::polish calls ensurePolished on every item twice per poll, changed or not.
    if (!dirty_)
        return;
    quint8 d = dirty_;
    dirty_ = 0;

    // Line height back to 1: the parsed line heights of the text again (Html may set its own), so parse again.
    const float lh = lineHeight();
    if ((d & DirtyLineHeight) && lh == 1 && appliedLineHeight_ != 1)
        d |= DirtyContent;
    if (d & DirtyFont) {
        // Before the parse: Html sizes relative to the default font (headings, em) are resolved against it.
        const QFont font = composedFont();
        if (font == document_.defaultFont())
            d &= ~DirtyFont;
        else
            document_.setDefaultFont(font);
    }
    if (d & DirtyContent) {
        if (format_ == Format::Html)
            document_.setHtml(text_);
        else
            document_.setPlainText(text_);
        appliedLineHeight_ = 1;
    }
    if (d & (DirtyContent | DirtyLineHeight)) {
        // The pin and the style set one proportional line height for every block, as Line Height does on Text.
        if (lh != appliedLineHeight_) {
            QTextCursor cursor(&document_);
            cursor.select(QTextCursor::Document);
            QTextBlockFormat format;
            format.setLineHeight(qreal(lh) * 100, QTextBlockFormat::ProportionalHeight);
            cursor.mergeBlockFormat(format);
            appliedLineHeight_ = lh;
        } else {
            d &= ~DirtyLineHeight; // unchanged
        }
    }
    if (d & DirtyOption) {
        QTextOption option = document_.defaultTextOption();
        option.setAlignment(hAlign_);
        option.setWrapMode(wrapMode_);
        document_.setDefaultTextOption(option);
    }
    if (!(d & (contentBits | DirtyWidth)))
        return;

    // Layout width = item width, so alignment and wrapping work inside the item; no width yet = unconstrained.
    const bool wraps = wrapMode_ != QTextOption::NoWrap;
    if (wraps && (d & contentBits)) {
        document_.setTextWidth(-1);
        naturalWidth_ = document_.idealWidth();
    }
    document_.setTextWidth(width() > 0 ? width() : -1);
    if (!wraps)
        naturalWidth_ = document_.idealWidth();

    // TODO: Autofit of rich text: with fontSizeMode_ != 0 (FixedSize), find one scale factor of the document's font
    // sizes by bisection (at most 8 layouts) against width() / height() here, after the layout above and only when d has
    // a bit set (text, font, style, line height, option or size changed).

    setImplicitSize(naturalWidth_, document_.size().height());
    update();
}

void RichTextItem::geometryChange(const QRectF& newGeometry, const QRectF& oldGeometry)
{
    if (newGeometry.width() != oldGeometry.width())
        markDirty(DirtyWidth);
    else if (newGeometry.height() != oldGeometry.height())
        update(); // vertical alignment only
    QQuickItem::geometryChange(newGeometry, oldGeometry);
}

QSGNode* RichTextItem::updatePaintNode(QSGNode* old, UpdatePaintNodeData*)
{
    // Called only after update(): something visible changed, so the glyph nodes are built again from the laid-out document.
    auto* node = static_cast<QSGTextNode*>(old);
    if (!node)
        node = window()->createTextNode();
    node->clear();
    node->setColor(color_);
    node->setLinkColor(QGuiApplication::palette().color(QPalette::Link));
    node->setRenderType(renderType_);
    node->setFiltering(smooth() ? QSGTexture::Linear : QSGTexture::Nearest);
    node->addTextDocument(QPointF(0, topOffset()), &document_);
    return node;
}

} // namespace vlqt
