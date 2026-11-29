#include "elements/rich_text_item.h"

#include <QtGui/QAbstractTextDocumentLayout>
#include <QtGui/QGuiApplication>
#include <QtGui/QPalette>
#include <QtGui/QTextBlock>
#include <QtGui/QTextBlockFormat>
#include <QtGui/QTextCharFormat>
#include <QtGui/QTextCursor>
#include <QtGui/QTextFragment>
#include <QtQuick/QQuickWindow>

#include <algorithm>
#include <cmath>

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
    if (fontSizeMode_ == mode)
        return;
    fontSizeMode_ = mode;
    markDirty(DirtyFit);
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

QFont RichTextItem::composedFont(qreal scale) const
{
    QFont font = pinFont_;
    if (style_)
        applyTextStyleToFont(*style_, font);
    if (scale != 1) {
        // Whole pixels, as everywhere in QtNative (pixelSizeFromWire).
        if (font.pixelSize() > 0)
            font.setPixelSize(qMax(1, qRound(font.pixelSize() * scale)));
        else if (font.pointSizeF() > 0)
            font.setPointSizeF(font.pointSizeF() * scale);
    }
    return font;
}

void RichTextItem::collectExplicitSizes()
{
    explicitSizes_.clear();
    scale_ = 1;
    for (QTextBlock block = document_.begin(); block.isValid(); block = block.next()) {
        for (auto it = block.begin(); !it.atEnd(); ++it) {
            const QTextFragment fragment = it.fragment();
            const QTextCharFormat format = fragment.charFormat();
            // The sizes of the Html import (font-size, font tag): relative ones (headings, size adjustments) are
            // not here, they follow the default font.
            if (format.hasProperty(QTextFormat::FontPixelSize))
                explicitSizes_.push_back({fragment.position(), fragment.length(), true, qreal(format.intProperty(QTextFormat::FontPixelSize))});
            else if (format.hasProperty(QTextFormat::FontPointSize))
                explicitSizes_.push_back({fragment.position(), fragment.length(), false, format.fontPointSize()});
        }
    }
}

void RichTextItem::applyScale(qreal scale)
{
    if (scale == scale_)
        return;
    scale_ = scale;
    document_.setDefaultFont(composedFont(scale));
    if (explicitSizes_.empty())
        return;
    QTextCursor cursor(&document_);
    cursor.beginEditBlock();
    for (const ExplicitSize& e : explicitSizes_) {
        QTextCharFormat format;
        if (e.pixels)
            format.setProperty(QTextFormat::FontPixelSize, qMax(1, qRound(e.size * scale)));
        else
            format.setFontPointSize(qMax(0.5, e.size * scale));
        cursor.setPosition(e.position);
        cursor.setPosition(e.position + e.length, QTextCursor::KeepAnchor);
        cursor.mergeCharFormat(format);
    }
    cursor.endEditBlock();
}

qreal RichTextItem::overshoot() const
{
    qreal m = 0;
    if ((fontSizeMode_ & 1) && width() > 0) // HorizontalFit, Fit: the widest line, which only an unbreakable word can push out
        m = qMax(m, document_.idealWidth() / width());
    if ((fontSizeMode_ & 2) && height() > 0) // VerticalFit, Fit
        m = qMax(m, document_.size().height() / height());
    return m;
}

void RichTextItem::fitFontSize()
{
    // Autofit of rich text. One factor for the whole document, found by bisection, at most 8 layouts (trials):
    //  - The font size is the maximum, as on Text: the factor is at most 1, a text that fits stays as it is.
    //  - The factor scales the default font and every explicit font size of the document (font-size in pt/px). Scaling only
    //    the default font would leave such a document as big as before, and a document made of explicit sizes could never fit.
    //    Relative sizes (headings, big, small, size adjustments) follow the default font, so the proportions are kept.
    //  - The first trial at 1 usually ends the search for a text that fits; otherwise the next guess is the size divided by
    //    its overshoot (exact for text that scales linearly), and the middle of the bracket where the guess leaves it. That
    //    ends in two or three trials for text that does not wrap, and in the full eight for wrapped text.
    //  - The result is the largest factor that fit; none fit: the smallest tried. Sizes are whole pixels, so the end is
    //    +-1 px of the optimum, as with QQuickText.
    const int maxTrials = 8;
    const qreal epsilon = 1e-6;
    applyScale(1);
    qreal m = overshoot();
    if (m <= 1 + epsilon)
        return;

    qreal fits = 0;   // the largest factor that fit
    qreal hi = 1;     // the smallest factor that did not
    qreal guess = 1 / m;
    qreal last = 1;
    for (int trial = 2; trial <= maxTrials - 1; ++trial) {
        // Outside the open bracket (lo = fits, hi): the middle of it.
        if (!(guess > fits && guess < hi))
            guess = (fits + hi) / 2;
        last = guess;
        applyScale(guess);
        m = overshoot();
        if (m <= 1 + epsilon)
            fits = guess;
        else
            hi = guess;
        if (fits > 0 && hi - fits <= hi * 0.005)
            break;
        guess = guess / m;
    }
    // Last layout: the result, if the last trial was not it.
    const qreal result = fits > 0 ? fits : hi;
    if (result != last)
        applyScale(result);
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
        // At the applied scale; the parse below and Autofit set their own.
        const QFont font = composedFont(scale_);
        if (font == document_.defaultFont())
            d &= ~DirtyFont;
        else
            document_.setDefaultFont(font);
    }
    if (d & DirtyContent) {
        // Parsed at scale 1, so the sizes in the text are the baseline of Autofit and em sizes resolve against the real font.
        const QFont base = composedFont();
        if (document_.defaultFont() != base)
            document_.setDefaultFont(base);
        scale_ = 1; // the formats of the new parse are at scale 1
        if (format_ == Format::Html)
            document_.setHtml(text_);
        else
            document_.setPlainText(text_);
        collectExplicitSizes();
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
    if (!(d & (contentBits | DirtyWidth | DirtyFit)))
        return;

    // Layout width = item width, so alignment and wrapping work inside the item; no width yet = unconstrained.
    const bool wraps = wrapMode_ != QTextOption::NoWrap;
    const bool fit = fontSizeMode_ != 0;
    if (!fit) {
        // Back from a fit: the default font and the explicit sizes return to their parsed values (applyScale), and the
        // natural width is that of the unscaled text again, not of the fitted one, so measure it also after a fit
        // (scale_ != 1) and after a change of the mode (DirtyFit).
        const bool wasFitted = scale_ != 1;
        applyScale(1);
        if (wraps && ((d & (contentBits | DirtyFit)) || wasFitted)) {
            document_.setTextWidth(-1);
            naturalWidth_ = document_.idealWidth();
        }
        document_.setTextWidth(width() > 0 ? width() : -1);
        if (!wraps)
            naturalWidth_ = document_.idealWidth();
    } else {
        // Autofit sets its own scale from the font sizes of the text, then the natural width is that of the fitted text
        // (one more layout without the width for wrapped text).
        document_.setTextWidth(width() > 0 ? width() : -1);
        fitFontSize();
        if (wraps)
            document_.setTextWidth(-1);
        naturalWidth_ = document_.idealWidth();
        if (wraps)
            document_.setTextWidth(width() > 0 ? width() : -1);
    }

    setImplicitSize(naturalWidth_, document_.size().height());
    update();
}

void RichTextItem::geometryChange(const QRectF& newGeometry, const QRectF& oldGeometry)
{
    if (newGeometry.width() != oldGeometry.width())
        markDirty(DirtyWidth);
    else if (newGeometry.height() != oldGeometry.height()) {
        // Vertical alignment moves the drawing only; VerticalFit and Fit also fit the height.
        if (fontSizeMode_ & 2)
            markDirty(DirtyFit);
        else
            update();
    }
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
