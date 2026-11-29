#include "elements/rich_text_item.h"

#include <QtGui/QAbstractTextDocumentLayout>
#include <QtGui/QGuiApplication>
#include <QtGui/QPalette>
#include <QtGui/QTextBlock>
#include <QtGui/QTextBlockFormat>
#include <QtGui/QTextCharFormat>
#include <QtGui/QTextCursor>
#include <QtGui/QTextFragment>
#include <QtGui/QTextFrame>
#include <QtGui/QTextLayout>
#include <QtGui/QTextList>
#include <QtQuick/QQuickWindow>

#include <algorithm>
#include <cmath>

namespace vlqt {

namespace {

// The tags of each role (vlqt_text_role) as CSS selectors; index = role.
constexpr const char* roleSelectors[RichTextItem::roleCount] = {
    nullptr, "b, strong", "i, em", "h1", "h2", "h3", "h4", "h5", "h6", "code, pre, tt", "a[href]", "blockquote", "li"};

// Cascade order of the axes and features of the roles of one character: block roles under inline roles, a later role wins
// a tag both set.
constexpr int roleOrder[] = {VLQT_TEXT_ROLE_LIST_ITEM, VLQT_TEXT_ROLE_QUOTE, VLQT_TEXT_ROLE_H1, VLQT_TEXT_ROLE_H2,
    VLQT_TEXT_ROLE_H3, VLQT_TEXT_ROLE_H4, VLQT_TEXT_ROLE_H5, VLQT_TEXT_ROLE_H6, VLQT_TEXT_ROLE_CODE, VLQT_TEXT_ROLE_LINK,
    VLQT_TEXT_ROLE_EMPHASIS, VLQT_TEXT_ROLE_STRONG};

// Roles whose tags the parsed formats cannot tell from a style="" (head comment of rich_text_item.h): their ranges come
// from a probe parse that marks the tags with this word spacing.
constexpr quint16 probeRoles = (1 << VLQT_TEXT_ROLE_STRONG) | (1 << VLQT_TEXT_ROLE_EMPHASIS) | (1 << VLQT_TEXT_ROLE_CODE)
    | (1 << VLQT_TEXT_ROLE_QUOTE);
constexpr int probeWordSpacing = 13;

bool hasFontLists(const TextStyleSlot& s) { return s.axes.has_value() || s.features.has_value(); }

// The probe parse of each role (RichTextItem::roleFormat): the tag whose look the role has. Code takes <pre> for a block.
constexpr const char* roleProbes[RichTextItem::roleCount] = {nullptr, "<b>x</b>", "<i>x</i>", "<h1>x</h1>", "<h2>x</h2>",
    "<h3>x</h3>", "<h4>x</h4>", "<h5>x</h5>", "<h6>x</h6>", "<code>x</code>", "<a href=\"#\">x</a>", "<blockquote>x</blockquote>",
    "<ul><li>x</li></ul>"};

bool isBlockRole(int role)
{
    return (role >= VLQT_TEXT_ROLE_H1 && role <= VLQT_TEXT_ROLE_H6) || role == VLQT_TEXT_ROLE_CODE || role == VLQT_TEXT_ROLE_QUOTE
        || role == VLQT_TEXT_ROLE_LIST_ITEM;
}

// The set char fields of a style slot (the font fields of applyTextStyleToFont and the color; axes, features and line height
// are laid over separately).
QTextCharFormat charFormatOf(const TextStyleSlot& s)
{
    QTextCharFormat f;
    if (s.fontFamily)
        f.setFontFamilies({resolveFontFamily(*s.fontFamily)});
    if (s.fontSize) {
        const float v = *s.fontSize;
        f.setProperty(QTextFormat::FontPixelSize, qMax(1, qRound(!(v > 0) ? 1.0f : std::min(v, 1e6f))));
    }
    if (s.weight)
        f.setFontWeight(std::clamp(*s.weight, 1, 1000));
    if (s.italic)
        f.setFontItalic(*s.italic);
    if (s.color)
        f.setForeground(*s.color);
    if (s.letterSpacing) {
        f.setFontLetterSpacingType(QFont::AbsoluteSpacing);
        f.setFontLetterSpacing(*s.letterSpacing);
    }
    if (s.underline)
        f.setFontUnderline(*s.underline);
    if (s.strikeout)
        f.setFontStrikeOut(*s.strikeout);
    return f;
}

// Span text: a new line inside a span is a line break of the block (U+2028), as in plain text; a block separator would
// split the block of the paragraph.
QString spanText(const QString& text)
{
    QString out = text;
    out.replace(QLatin1String("\r\n"), QString(QChar::LineSeparator));
    for (QChar& c : out)
        if (c == QLatin1Char('\n') || c == QLatin1Char('\r') || c == QChar::ParagraphSeparator)
            c = QChar::LineSeparator;
    return out;
}

QString cssString(const QString& s)
{
    QString out = s;
    out.replace(QLatin1Char('\\'), QLatin1String("\\\\")).replace(QLatin1Char('"'), QLatin1String("\\\""));
    return QLatin1Char('"') + out + QLatin1Char('"');
}

} // namespace

RichTextItem::RichTextItem(QQuickItem* parent) : QQuickItem(parent)
{
    setFlag(ItemHasContents);
    // As QQuickText: no margin around the text; no undo stack for a document only QtNative edits.
    document_.setDocumentMargin(0);
    document_.setUndoRedoEnabled(false);
    polish();
}

void RichTextItem::markDirty(quint16 bits)
{
    dirty_ |= bits;
    polish();
}

void RichTextItem::setText(const QString& text)
{
    if (text_ == text && !runsMode_)
        return;
    text_ = text;
    runsMode_ = false;
    markDirty(DirtyContent);
}

void RichTextItem::setFormat(Format format)
{
    if (format_ == format && !runsMode_)
        return;
    format_ = format;
    runsMode_ = false;
    markDirty(DirtyContent);
}

void RichTextItem::setRuns(std::vector<RichTextRun> runs)
{
    // The sender sends runs only when they changed (RichTextWriter), so they are not compared here.
    runs_ = std::move(runs);
    runsMode_ = true;
    markDirty(DirtyContent);
}

void RichTextItem::setLayoutWidth(qreal width)
{
    if (document_.textWidth() != width)
        document_.setTextWidth(width);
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
    if (slot >= 1 && slot < roleCount) {
        // Change detection: parse again only when the CSS of the roles changed, lay the axes and features over again only
        // when these changed.
        TextStyleSlot& role = roles_[slot];
        const bool fontLists = role.axes != style.axes || role.features != style.features;
        role = style;
        const QString css = roleStyleSheet();
        const bool cssChanged = css != roleCss_;
        if (cssChanged) {
            roleCss_ = css;
            document_.setDefaultStyleSheet(css);
            // Only the probe of this role can change: the other selectors do not match its tag.
            roleFormats_[slot].valid = false;
        }
        if (runsMode_) {
            if (cssChanged || fontLists) {
                pendingRoles_ |= quint16(1 << slot);
                markDirty(DirtySlots);
            }
            return;
        }
        if (cssChanged && format_ == Format::Html)
            markDirty(DirtyContent);
        if (fontLists)
            markDirty(DirtyRoles);
        return;
    }
    if (slot >= VLQT_TEXT_STYLE_FIRST_SPAN_SLOT) {
        const size_t index = size_t(slot - VLQT_TEXT_STYLE_FIRST_SPAN_SLOT);
        if (index >= spanStyles_.size())
            spanStyles_.resize(index + 1);
        spanStyles_[index] = style;
        if (std::find(pendingSlots_.begin(), pendingSlots_.end(), slot) == pendingSlots_.end())
            pendingSlots_.push_back(slot);
        if (runsMode_)
            markDirty(DirtySlots);
        return;
    }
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
    std::vector<std::pair<QTextCharFormat, ExplicitSize>> adjusted;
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
            else
                continue;
            // A heading keeps the size adjustment of its tag beside a font-size from CSS (a role style or style="") and
            // the adjustment wins when the font is resolved: the explicit size must win, as in CSS.
            if (format.hasProperty(QTextFormat::FontSizeAdjustment)) {
                QTextCharFormat changed = format;
                changed.clearProperty(QTextFormat::FontSizeAdjustment);
                adjusted.push_back({changed, explicitSizes_.back()});
            }
        }
    }
    if (adjusted.empty())
        return;
    QTextCursor cursor(&document_);
    cursor.beginEditBlock();
    for (const auto& [format, e] : adjusted) {
        cursor.setPosition(e.position);
        cursor.setPosition(e.position + e.length, QTextCursor::KeepAnchor);
        cursor.setCharFormat(format);
    }
    cursor.endEditBlock();
}

void RichTextItem::applyScale(qreal scale)
{
    if (scale == scale_)
        return;
    scale_ = scale;
    document_.setDefaultFont(composedFont(scale));
    if (runsMode_) {
        // The sized ranges get their merged format at the new scale (runFormat).
        QTextCursor cursor(&document_);
        cursor.beginEditBlock();
        std::vector<int> sized;
        for (int i = 0; i < int(ranges_.size()); ++i)
            if (ranges_[size_t(i)].sized)
                sized.push_back(i);
        setRangeFormats(cursor, sized, false);
        cursor.endEditBlock();
        return;
    }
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

QString RichTextItem::roleStyleSheet() const
{
    // One rule per role with the fields CSS has (head comment of rich_text_item.h); an unset field writes nothing, so Qt's
    // look of the tag stays. Sizes in whole pixels as everywhere in QtNative.
    QString css;
    for (int role = 1; role < roleCount; ++role) {
        const TextStyleSlot& s = roles_[role];
        QString decl;
        if (s.fontFamily)
            decl += QStringLiteral("font-family:%1;").arg(cssString(resolveFontFamily(*s.fontFamily)));
        if (s.fontSize) {
            const float v = *s.fontSize;
            decl += QStringLiteral("font-size:%1px;").arg(qMax(1, qRound(!(v > 0) ? 1.0f : std::min(v, 1e6f))));
        }
        if (s.weight)
            decl += QStringLiteral("font-weight:%1;").arg(std::clamp(*s.weight, 1, 1000));
        if (s.italic)
            decl += *s.italic ? QStringLiteral("font-style:italic;") : QStringLiteral("font-style:normal;");
        if (s.color)
            decl += QStringLiteral("color:%1;").arg(s.color->name(QColor::HexArgb));
        if (s.letterSpacing)
            decl += QStringLiteral("letter-spacing:%1px;").arg(double(*s.letterSpacing));
        if (s.underline || s.strikeout) {
            // CSS sets both decorations at once: the unset one is that of the tag (a link is underlined).
            const bool underline = s.underline.value_or(role == VLQT_TEXT_ROLE_LINK);
            const bool strikeout = s.strikeout.value_or(false);
            decl += !underline && !strikeout
                ? QStringLiteral("text-decoration:none;")
                : QStringLiteral("text-decoration:%1%2;")
                      .arg(underline ? QStringLiteral(" underline") : QString(), strikeout ? QStringLiteral(" line-through") : QString());
        }
        if (!decl.isEmpty())
            css += QLatin1String(roleSelectors[role]) + QLatin1Char('{') + decl + QLatin1Char('}');
        // Line height is a block property: headings, quotes, list items and pre (of Code).
        if (s.lineHeight && role != VLQT_TEXT_ROLE_STRONG && role != VLQT_TEXT_ROLE_EMPHASIS && role != VLQT_TEXT_ROLE_LINK) {
            css += QStringLiteral("%1{line-height:%2%;}")
                       .arg(role == VLQT_TEXT_ROLE_CODE ? QStringLiteral("pre") : QLatin1String(roleSelectors[role]))
                       .arg(double(*s.lineHeight) * 100);
        }
    }
    return css;
}

void RichTextItem::detectRoleRuns()
{
    const int count = document_.characterCount();
    std::vector<quint16> roles(size_t(count), 0);
    auto mark = [&](int position, int length, int role) {
        const int end = std::min(position + length, count);
        for (int i = std::max(position, 0); i < end; ++i)
            roles[size_t(i)] |= quint16(1 << role);
    };
    // Unambiguous in the formats: heading level, list membership, anchor href.
    for (QTextBlock block = document_.begin(); block.isValid(); block = block.next()) {
        const int level = block.blockFormat().headingLevel();
        if (level >= 1 && level <= 6)
            mark(block.position(), block.length(), VLQT_TEXT_ROLE_H1 + level - 1);
        if (block.textList())
            mark(block.position(), block.length(), VLQT_TEXT_ROLE_LIST_ITEM);
        for (auto it = block.begin(); !it.atEnd(); ++it) {
            const QTextFragment fragment = it.fragment();
            const QTextCharFormat format = fragment.charFormat();
            if (format.isAnchor() && !format.anchorHref().isEmpty())
                mark(fragment.position(), fragment.length(), VLQT_TEXT_ROLE_LINK);
        }
    }
    // The others only for a role that needs ranges (sets axes or features): one probe parse of the same text with a word
    // spacing on the tags of the role, the only rule of its sheet. Characters of the probe are those of the document (CSS
    // changes no text); a style="" with a word spacing on such a tag hides it (documented).
    probedRoles_ = 0;
    for (int role = 1; role < roleCount; ++role) {
        if (!(probeRoles & (1 << role)) || !hasFontLists(roles_[role]))
            continue;
        probedRoles_ |= quint16(1 << role);
        QTextDocument probe;
        probe.setUndoRedoEnabled(false);
        probe.setDefaultStyleSheet(QStringLiteral("%1{word-spacing:%2px;}").arg(QLatin1String(roleSelectors[role])).arg(probeWordSpacing));
        probe.setHtml(text_);
        if (probe.characterCount() != count)
            continue;
        for (QTextBlock block = probe.begin(); block.isValid(); block = block.next()) {
            for (auto it = block.begin(); !it.atEnd(); ++it) {
                const QTextFragment fragment = it.fragment();
                if (fragment.charFormat().fontWordSpacing() == probeWordSpacing)
                    mark(fragment.position(), fragment.length(), role);
            }
        }
    }
    roleRuns_.clear();
    for (int i = 0; i < count;) {
        int j = i + 1;
        while (j < count && roles[size_t(j)] == roles[size_t(i)])
            ++j;
        if (roles[size_t(i)])
            roleRuns_.push_back({i, j - i, roles[size_t(i)]});
        i = j;
    }
    roleRunsValid_ = true;
}

void RichTextItem::applyRoleFontLists()
{
    quint16 needed = 0;
    for (int role = 1; role < roleCount; ++role)
        if (hasFontLists(roles_[role]))
            needed |= quint16(1 << role);
    if (!needed && !roleFontListsApplied_)
        return;
    if (needed && (!roleRunsValid_ || (needed & probeRoles & ~probedRoles_)))
        detectRoleRuns();

    // The axes and features of one set of roles: those of the default font (pins and Style; a format with its own list
    // replaces the default one, it does not add to it) with the roles laid over in cascade order. Empty optional = none of
    // the roles sets the field, the format keeps no list of its own.
    const QFont base = document_.defaultFont();
    auto listsOf = [&](quint16 roles, std::optional<QMap<QFont::Tag, float>>& axes, std::optional<QMap<QFont::Tag, quint32>>& features) {
        for (const int role : roleOrder) {
            if (!(roles & needed & (1 << role)))
                continue;
            const TextStyleSlot& s = roles_[role];
            if (s.axes) {
                if (!axes) {
                    axes.emplace();
                    for (const QFont::Tag t : base.variableAxisTags())
                        axes->insert(t, base.variableAxisValue(t));
                }
                for (const auto& [tag, value] : *s.axes)
                    if (const auto t = QFont::Tag::fromValue(tag))
                        axes->insert(*t, value);
            }
            if (s.features) {
                if (!features) {
                    features.emplace();
                    for (const QFont::Tag t : base.featureTags())
                        features->insert(t, base.featureValue(t));
                }
                for (const auto& [tag, value] : *s.features)
                    if (const auto t = QFont::Tag::fromValue(tag))
                        features->insert(*t, value);
            }
        }
    };

    // Collected first, applied after: a format change would invalidate the fragment iterators. Per fragment, cut at the
    // runs, the fragment's own format with the lists set or removed (the parse never sets them, so removing is safe).
    struct Edit
    {
        int position;
        int length;
        QTextCharFormat format;
    };
    std::vector<Edit> edits;
    size_t run = 0;
    bool applied = false;
    for (QTextBlock block = document_.begin(); block.isValid(); block = block.next()) {
        for (auto it = block.begin(); !it.atEnd(); ++it) {
            const QTextFragment fragment = it.fragment();
            const QTextCharFormat format = fragment.charFormat();
            int position = fragment.position();
            const int end = position + fragment.length();
            while (position < end) {
                while (needed && run < roleRuns_.size() && roleRuns_[run].position + roleRuns_[run].length <= position)
                    ++run;
                quint16 roles = 0;
                int next = end;
                if (needed && run < roleRuns_.size()) {
                    const RoleRun& r = roleRuns_[run];
                    if (r.position <= position) {
                        roles = r.roles;
                        next = std::min(end, r.position + r.length);
                    } else {
                        next = std::min(end, r.position);
                    }
                }
                std::optional<QMap<QFont::Tag, float>> axes;
                std::optional<QMap<QFont::Tag, quint32>> features;
                if (roles)
                    listsOf(roles, axes, features);
                applied = applied || axes || features;
                const bool hadAxes = format.hasProperty(QTextFormat::FontVariableAxes);
                const bool hadFeatures = format.hasProperty(QTextFormat::FontFeatures);
                if (axes || features || hadAxes || hadFeatures) {
                    QTextCharFormat changed = format;
                    if (axes)
                        changed.setFontVariableAxes(*axes);
                    else
                        changed.clearProperty(QTextFormat::FontVariableAxes);
                    if (features)
                        changed.setFontFeatures(*features);
                    else
                        changed.clearProperty(QTextFormat::FontFeatures);
                    if (changed != format)
                        edits.push_back({position, next - position, changed});
                }
                position = next;
            }
        }
    }
    roleFontListsApplied_ = applied;
    if (edits.empty())
        return;
    QTextCursor cursor(&document_);
    cursor.beginEditBlock();
    for (const Edit& e : edits) {
        cursor.setPosition(e.position);
        cursor.setPosition(e.position + e.length, QTextCursor::KeepAnchor);
        cursor.setCharFormat(e.format);
    }
    cursor.endEditBlock();
}

const RichTextItem::RoleFormat& RichTextItem::roleFormat(int role)
{
    RoleFormat& r = roleFormats_[size_t(role)];
    if (r.valid)
        return r;
    // Qt's look of the tag with the role style sheet (head comment), from the format of the probe's "x".
    auto probe = [&](const char* html, auto take) {
        QTextDocument doc;
        doc.setUndoRedoEnabled(false);
        doc.setDefaultStyleSheet(roleCss_);
        doc.setHtml(QLatin1String(html));
        for (QTextBlock block = doc.begin(); block.isValid(); block = block.next()) {
            for (auto it = block.begin(); !it.atEnd(); ++it) {
                if (it.fragment().text().contains(QLatin1Char('x'))) {
                    take(block, it.fragment().charFormat());
                    return;
                }
            }
        }
    };
    r = RoleFormat{};
    probe(roleProbes[role], [&](const QTextBlock& block, QTextCharFormat chars) {
        // The anchor of the probe is not the run's: a run sets its own link.
        chars.clearProperty(QTextFormat::IsAnchor);
        chars.clearProperty(QTextFormat::AnchorHref);
        chars.clearProperty(QTextFormat::AnchorName);
        chars.clearProperty(QTextFormat::ObjectIndex);
        r.chars = chars;
        if (isBlockRole(role) && role != VLQT_TEXT_ROLE_CODE) {
            r.block = block.blockFormat();
            r.block.clearProperty(QTextFormat::ObjectIndex);
        }
        if (block.textList())
            r.list = block.textList()->format();
    });
    if (role == VLQT_TEXT_ROLE_CODE)
        probe("<pre>x</pre>", [&](const QTextBlock& block, const QTextCharFormat&) { r.block = block.blockFormat(); });
    r.valid = true;
    return r;
}

const TextStyleSlot* RichTextItem::spanStyle(quint16 slot) const
{
    if (slot < VLQT_TEXT_STYLE_FIRST_SPAN_SLOT)
        return nullptr;
    const size_t index = size_t(slot - VLQT_TEXT_STYLE_FIRST_SPAN_SLOT);
    return index < spanStyles_.size() ? &spanStyles_[index] : nullptr;
}

QTextCharFormat RichTextItem::runFormat(int run, int paragraph, bool& sized, bool& lists)
{
    const RichTextRun& r = runs_[size_t(run)];
    // The layers in cascade order (head comment): role and style of the paragraph, then of the span.
    struct Layer {
        int role;
        const TextStyleSlot* style;
    };
    Layer layers[2] = {{0, nullptr}, {0, nullptr}};
    if (paragraph >= 0)
        layers[0] = {runs_[size_t(paragraph)].role, spanStyle(runs_[size_t(paragraph)].slot)};
    if (r.kind == VLQT_RICH_TEXT_RUN_SPAN)
        layers[1] = {r.role, spanStyle(r.slot)};

    QTextCharFormat f;
    std::optional<QMap<QFont::Tag, float>> axes;
    std::optional<QMap<QFont::Tag, quint32>> features;
    const QFont& base = document_.defaultFont();
    auto overlay = [&](const TextStyleSlot& s) {
        if (s.axes) {
            if (!axes) {
                axes.emplace();
                for (const QFont::Tag t : base.variableAxisTags())
                    axes->insert(t, base.variableAxisValue(t));
            }
            for (const auto& [tag, value] : *s.axes)
                if (const auto t = QFont::Tag::fromValue(tag))
                    axes->insert(*t, value);
        }
        if (s.features) {
            if (!features) {
                features.emplace();
                for (const QFont::Tag t : base.featureTags())
                    features->insert(t, base.featureValue(t));
            }
            for (const auto& [tag, value] : *s.features)
                if (const auto t = QFont::Tag::fromValue(tag))
                    features->insert(*t, value);
        }
    };
    for (const Layer& layer : layers) {
        if (layer.role > 0 && layer.role < roleCount) {
            f.merge(roleFormat(layer.role).chars);
            overlay(roles_[size_t(layer.role)]);
        }
        if (layer.style) {
            f.merge(charFormatOf(*layer.style));
            overlay(*layer.style);
        }
    }
    if (r.kind == VLQT_RICH_TEXT_RUN_SPAN && !r.link.isEmpty()) {
        f.setAnchor(true);
        f.setAnchorHref(r.link);
    }
    lists = axes || features;
    if (axes)
        f.setFontVariableAxes(*axes);
    if (features)
        f.setFontFeatures(*features);
    // An explicit size wins over the size adjustment of a heading (as in collectExplicitSizes) and follows Autofit.
    sized = f.hasProperty(QTextFormat::FontPixelSize) || f.hasProperty(QTextFormat::FontPointSize);
    if (sized) {
        f.clearProperty(QTextFormat::FontSizeAdjustment);
        if (scale_ != 1) {
            if (f.hasProperty(QTextFormat::FontPixelSize))
                f.setProperty(QTextFormat::FontPixelSize, qMax(1, qRound(f.intProperty(QTextFormat::FontPixelSize) * scale_)));
            else
                f.setFontPointSize(qMax(0.5, f.fontPointSize() * scale_));
        }
    }
    return f;
}

QTextBlockFormat RichTextItem::paragraphBlockFormat(int paragraph)
{
    const RichTextRun& p = runs_[size_t(paragraph)];
    QTextBlockFormat b;
    if (p.role > 0 && p.role < roleCount)
        b = roleFormat(p.role).block;
    if (const TextStyleSlot* s = spanStyle(p.slot); s && s->lineHeight) {
        const float lh = *s->lineHeight;
        if (lh == 1)
            b.setLineHeight(0, QTextBlockFormat::SingleHeight);
        else
            b.setLineHeight(qreal(lh) * 100, QTextBlockFormat::ProportionalHeight);
    }
    return b;
}

void RichTextItem::addRange(int position, int length, int run, int paragraph, bool sized, bool lists)
{
    const int index = int(ranges_.size());
    ranges_.push_back({position, length, run, paragraph, sized, lists});
    auto addTo = [&](std::vector<int>& list) {
        if (list.empty() || list.back() != index)
            list.push_back(index);
    };
    auto add = [&](const RichTextRun& r) {
        if (r.slot >= VLQT_TEXT_STYLE_FIRST_SPAN_SLOT) {
            const size_t s = size_t(r.slot - VLQT_TEXT_STYLE_FIRST_SPAN_SLOT);
            if (s >= slotRanges_.size())
                slotRanges_.resize(s + 1);
            addTo(slotRanges_[s]);
        }
        if (r.role > 0 && r.role < roleCount)
            addTo(roleRanges_[size_t(r.role)]);
    };
    if (paragraph >= 0)
        add(runs_[size_t(paragraph)]);
    if (runs_[size_t(run)].kind == VLQT_RICH_TEXT_RUN_SPAN)
        add(runs_[size_t(run)]);
}

void RichTextItem::buildFromRuns()
{
    document_.setPlainText(QString());
    ranges_.clear();
    paragraphs_.clear();
    for (std::vector<int>& list : slotRanges_)
        list.clear();
    for (std::vector<int>& list : roleRanges_)
        list.clear();
    pendingSlots_.clear();
    pendingRoles_ = 0;

    QTextCursor cursor(&document_);
    cursor.beginEditBlock();
    int paragraph = -1;
    bool started = false;      // something was inserted, or a paragraph styled the first block
    QTextList* list = nullptr; // the list of the ListItem paragraphs just before
    bool sized = false;
    bool lists = false;
    for (int i = 0; i < int(runs_.size()); ++i) {
        const RichTextRun& r = runs_[size_t(i)];
        switch (r.kind) {
        case VLQT_RICH_TEXT_RUN_PARAGRAPH: {
            const QTextBlockFormat block = paragraphBlockFormat(i);
            const QTextCharFormat chars = runFormat(i, i, sized, lists);
            // The first block exists already: a paragraph at the start styles it instead of adding an empty one.
            if (started) {
                cursor.insertBlock(block, chars);
            } else {
                cursor.setBlockFormat(block);
                cursor.setBlockCharFormat(chars);
            }
            started = true;
            paragraph = i;
            if (r.role == VLQT_TEXT_ROLE_LIST_ITEM) {
                if (list)
                    list->add(cursor.block());
                else
                    list = cursor.createList(roleFormat(VLQT_TEXT_ROLE_LIST_ITEM).list);
            } else {
                list = nullptr;
            }
            paragraphs_.push_back({cursor.block().position(), i});
            break;
        }
        case VLQT_RICH_TEXT_RUN_LINE_BREAK: {
            const int position = cursor.position();
            cursor.insertText(QString(QChar::LineSeparator), runFormat(i, paragraph, sized, lists));
            addRange(position, 1, i, paragraph, sized, lists);
            started = true;
            break;
        }
        default: {
            const QString text = spanText(r.text);
            if (text.isEmpty())
                break;
            const int position = cursor.position();
            cursor.insertText(text, runFormat(i, paragraph, sized, lists));
            addRange(position, int(text.size()), i, paragraph, sized, lists);
            started = true;
            break;
        }
        }
    }
    cursor.endEditBlock();
    ++stats_.builds;
}

void RichTextItem::setRangeFormats(QTextCursor& cursor, const std::vector<int>& ranges, bool count)
{
    for (const int index : ranges) {
        RunRange& g = ranges_[size_t(index)];
        const QTextCharFormat format = runFormat(g.run, g.paragraph, g.sized, g.lists);
        cursor.setPosition(g.position);
        cursor.setPosition(g.position + g.length, QTextCursor::KeepAnchor);
        cursor.setCharFormat(format);
        staleBlocks(g.position, g.length);
        if (count)
            ++stats_.rangeApplications;
    }
}

void RichTextItem::setParagraphFormats(QTextCursor& cursor, quint16 slot, quint16 role)
{
    bool sized = false;
    bool lists = false;
    for (const ParagraphBlock& p : paragraphs_) {
        const RichTextRun& r = runs_[size_t(p.run)];
        if (role ? r.role != role : r.slot != slot)
            continue;
        QTextBlockFormat block = paragraphBlockFormat(p.run);
        // The element line height on a block without one of its own (as updatePolish does), and the list it is in.
        const bool own = block.hasProperty(QTextFormat::LineHeight);
        if (!own && appliedLineHeight_ != 1)
            block.setLineHeight(qreal(appliedLineHeight_) * 100, QTextBlockFormat::ProportionalHeight);
        cursor.setPosition(p.position);
        if (cursor.blockFormat().hasProperty(QTextFormat::ObjectIndex))
            block.setObjectIndex(cursor.blockFormat().objectIndex());
        cursor.setBlockFormat(block);
        cursor.setBlockCharFormat(runFormat(p.run, p.run, sized, lists));
        staleBlocks(p.position, 0);
        const auto at = std::lower_bound(freeBlocks_.begin(), freeBlocks_.end(), p.position);
        const bool listed = at != freeBlocks_.end() && *at == p.position;
        if (own && listed)
            freeBlocks_.erase(at);
        else if (!own && !listed)
            freeBlocks_.insert(at, p.position);
    }
}

void RichTextItem::applyPendingSlots(bool fontChanged)
{
    QTextCursor cursor(&document_);
    cursor.beginEditBlock();
    for (const quint16 slot : pendingSlots_) {
        const size_t s = size_t(slot - VLQT_TEXT_STYLE_FIRST_SPAN_SLOT);
        ++stats_.slotApplications;
        if (s < slotRanges_.size())
            setRangeFormats(cursor, slotRanges_[s], true);
        setParagraphFormats(cursor, slot, 0);
    }
    for (int role = 1; role < roleCount; ++role) {
        if (!(pendingRoles_ & (1 << role)))
            continue;
        ++stats_.slotApplications;
        setRangeFormats(cursor, roleRanges_[size_t(role)], true);
        setParagraphFormats(cursor, 0, quint16(role));
    }
    if (fontChanged) {
        // Axes and features start from those of the default font.
        std::vector<int> withLists;
        for (int i = 0; i < int(ranges_.size()); ++i)
            if (ranges_[size_t(i)].lists)
                withLists.push_back(i);
        setRangeFormats(cursor, withLists, false);
    }
    cursor.endEditBlock();
    pendingSlots_.clear();
    pendingRoles_ = 0;
}

void RichTextItem::staleBlocks(int position, int length)
{
    if (blockWidths_.empty())
        return;
    for (QTextBlock block = document_.findBlock(position); block.isValid(); block = block.next()) {
        const size_t n = size_t(block.blockNumber());
        if (n < blockWidths_.size())
            blockWidths_[n] = -1;
        if (block.position() + block.length() >= position + length)
            break;
    }
}

qreal RichTextItem::blockNaturalWidth(const QTextBlock& block)
{
    // As QTextDocumentLayout::layoutBlock without a width: each line from the left margin, the indent of the block and its
    // list and, on the first line, the text indent; its natural text width; then the right margin.
    const QTextBlockFormat format = block.blockFormat();
    QTextOption option = document_.defaultTextOption();
    option.setWrapMode(QTextOption::NoWrap);
    option.setAlignment(Qt::AlignLeft);
    if (format.hasProperty(QTextFormat::TabPositions))
        option.setTabs(format.tabPositions());
    QTextLayout layout(block.text(), document_.defaultFont());
    layout.setTextOption(option);
    layout.setFormats(block.textFormats());
    qreal widest = 0;
    bool first = true;
    layout.beginLayout();
    for (QTextLine line = layout.createLine(); line.isValid(); line = layout.createLine()) {
        line.setLineWidth(qreal(1 << 24));
        widest = qMax(widest, line.naturalTextWidth() + (first ? format.textIndent() : 0));
        first = false;
    }
    layout.endLayout();
    qreal indent = format.indent();
    if (const QTextList* list = block.textList())
        indent += list->format().indent();
    ++stats_.blockMeasures;
    return format.leftMargin() + indent * document_.indentWidth() + widest + format.rightMargin();
}

qreal RichTextItem::measureNaturalWidth(bool all)
{
    const size_t count = size_t(document_.blockCount());
    if (all || blockWidths_.size() != count)
        blockWidths_.assign(count, -1);
    qreal widest = 0;
    size_t n = 0;
    for (QTextBlock block = document_.begin(); block.isValid() && n < count; block = block.next(), ++n) {
        qreal& width = blockWidths_[n];
        if (width < 0)
            width = blockNaturalWidth(block);
        widest = qMax(widest, width);
    }
    const QTextFrameFormat root = document_.rootFrame()->frameFormat();
    return widest + root.leftMargin() + root.rightMargin() + 2 * (root.border() + root.padding());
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
    quint16 d = dirty_;
    dirty_ = 0;

    const float lh = lineHeight();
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
        if (runsMode_) {
            buildFromRuns();
            explicitSizes_.clear(); // the sized ranges follow Autofit themselves (applyScale)
        } else {
            if (format_ == Format::Html)
                document_.setHtml(text_);
            else
                document_.setPlainText(text_);
            collectExplicitSizes();
        }
        freeBlocks_.clear();
        for (QTextBlock block = document_.begin(); block.isValid(); block = block.next())
            if (!block.blockFormat().hasProperty(QTextFormat::LineHeight))
                freeBlocks_.push_back(block.position());
        appliedLineHeight_ = 1;
        roleRunsValid_ = false;
        roleFontListsApplied_ = false;
    }
    if (d & (DirtyContent | DirtyLineHeight)) {
        // The pin and the style set one proportional line height, as Line Height does on Text, on every block without one
        // of its own (cascade: a role style or a style="" in the text wins); 1 = single again.
        if (lh != appliedLineHeight_) {
            QTextBlockFormat format;
            if (lh == 1)
                format.setLineHeight(0, QTextBlockFormat::SingleHeight);
            else
                format.setLineHeight(qreal(lh) * 100, QTextBlockFormat::ProportionalHeight);
            QTextCursor cursor(&document_);
            cursor.beginEditBlock();
            for (const int position : freeBlocks_) {
                cursor.setPosition(position);
                cursor.mergeBlockFormat(format);
            }
            cursor.endEditBlock();
            appliedLineHeight_ = lh;
        } else {
            d &= ~DirtyLineHeight; // unchanged
        }
    }
    // Axes and features of the role styles: after a parse, a change of them, or a new default font (their base).
    if ((d & (DirtyContent | DirtyRoles | DirtyFont)) && format_ == Format::Html && !runsMode_)
        applyRoleFontLists();
    // Runs: the ranges of changed slots and roles, without a rebuild (a build has applied them all).
    if (runsMode_ && !(d & DirtyContent) && (d & (DirtySlots | DirtyFont)))
        applyPendingSlots((d & DirtyFont) != 0);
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
        if (wraps && runsMode_) {
            // Per block (head comment): after only a slot change, the blocks of its ranges.
            if ((d & (contentBits | DirtyFit)) || wasFitted)
                naturalWidth_ = measureNaturalWidth((d & ((contentBits & ~DirtySlots) | DirtyFit)) || wasFitted);
        } else if (wraps && ((d & (contentBits | DirtyFit)) || wasFitted)) {
            setLayoutWidth(-1);
            naturalWidth_ = document_.idealWidth();
        }
        setLayoutWidth(width() > 0 ? width() : -1);
        if (!wraps)
            naturalWidth_ = document_.idealWidth();
    } else {
        // Autofit sets its own scale from the font sizes of the text, then the natural width is that of the fitted text
        // (with runs measured per block, otherwise one more layout without the width for wrapped text).
        setLayoutWidth(width() > 0 ? width() : -1);
        fitFontSize();
        if (wraps && runsMode_) {
            naturalWidth_ = measureNaturalWidth(true);
        } else {
            if (wraps)
                setLayoutWidth(-1);
            naturalWidth_ = document_.idealWidth();
            if (wraps)
                setLayoutWidth(width() > 0 ? width() : -1);
        }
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
