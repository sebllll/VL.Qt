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
 * the document height at the item's width. Public Qt API only.
 *
 * Role styles (slots 1..12 of SET_TEXT_STYLES = vlqt_text_role, 05): the parsed formats cannot tell a tag from a style=""
 * that does the same (<b> and font-weight:bold both give weight 700; <blockquote> and a margin both give margins), so a
 * role cannot be found from them and a role style laid over them afterwards could not let style="" win. Qt's own CSS
 * engine does the pre-pass instead: the role styles become the document's default style sheet with the tags of each role as
 * selectors (b, strong { ... }), which Qt's importer applies above the defaults of the tags and below style="" in the text,
 * field by field, nested tags included. So the cascade (pins < Style < role < style="") and "an unset field keeps Qt's
 * look of the tag" are Qt's, the styles survive a new text (setHtml applies the sheet again), and font sizes of a role are
 * explicit sizes that Autofit scales. Qt's CSS has no variable axes and no features: these two fields are laid over the
 * ranges of the role after the parse (applyRoleFontLists), found from the formats where they are unambiguous (heading
 * level, list, anchor href) and, for b/strong, i/em, code/pre/tt and blockquote, by a probe parse with a marker in the
 * style sheet (detectRoleRuns).
 *
 * Runs (SET_RICH_TEXT, 06): instead of a text, the document can be built from runs (setRuns) with QTextCursor inserts, no
 * HTML parse: a span is text with its char format, a paragraph starts a block, a line break is U+2028 in the block. The char
 * format of a span is the cascade of its layers, merged in this order over the document's default font (pins and slot 0):
 *   paragraph role < paragraph style < span role < span style; a link sets the anchor (href, for anchorAt).
 * A role layer is Qt's own look of the role's tag with the role style laid over it: the char format (and for H1-H6, Quote,
 * ListItem and Code the block format; Code takes <pre> for a block) of a probe parse of the tag ("<b>x</b>", "<h1>x</h1>")
 * with the role style sheet of the Html path, so a role looks the same in Html and in runs, and an unset field keeps the
 * tag's look. Axes and features, which CSS lacks, are laid per tag over those of the default font in the order of the layers.
 * A style layer (slots from VLQT_TEXT_STYLE_FIRST_SPAN_SLOT on) gives its set char fields; its line height applies to the
 * block of a paragraph only. The document keeps per style slot and per role the ranges whose format reads it: a changed slot
 * merges the formats of these ranges again and sets them (setCharFormat on each range), without a rebuild; Qt lays out only
 * the blocks that changed. Font sizes of the layers are explicit sizes that Autofit scales (the sized ranges are set again
 * per trial).
 *
 * Natural width with wrapping (runs): the document is laid out at the item's width, so its unwrapped width cannot be read
 * from it; laying it out again without a width and back would be two layouts of the whole document per change
 * (setTextWidth lays out every block). Instead each block keeps its unwrapped width, measured with a QTextLayout of its text
 * and formats plus its margins and indent (what QTextDocumentLayout adds for idealWidth), and a changed slot or role measures
 * only the blocks of its ranges again; the natural width is the widest block plus the margins of the root frame. Html and
 * plain text (tables, images, nested frames) keep the layout without a width. */
#pragma once

#include "elements/text_style.h"
#include "protocol.h"

#include <QtCore/QString>
#include <QtGui/QColor>
#include <QtGui/QFont>
#include <QtGui/QTextBlock>
#include <QtGui/QTextCharFormat>
#include <QtGui/QTextCursor>
#include <QtGui/QTextDocument>
#include <QtGui/QTextFormat>
#include <QtGui/QTextOption>
#include <QtQuick/QQuickItem>
#include <QtQuick/QSGTextNode>

#include <array>
#include <optional>
#include <vector>

namespace vlqt {

/* One run of SET_RICH_TEXT as decoded (protocol.h): kind vlqt_rich_text_run, slot 0 or from VLQT_TEXT_STYLE_FIRST_SPAN_SLOT
 * on, role 0 or vlqt_text_role, text and link as sent (text and link of a paragraph or line break are ignored). */
struct RichTextRun {
    quint16 kind = VLQT_RICH_TEXT_RUN_SPAN;
    quint16 slot = 0;
    quint16 role = 0;
    QString text;
    QString link;
};

class RichTextItem final : public QQuickItem
{
public:
    /* VLQT_PROPERTY_TEXT_FORMAT: how the text is read. */
    enum class Format : quint8 { PlainText = 0, Html = 1 };

    explicit RichTextItem(QQuickItem* parent = nullptr);

    // Text and format show the text; runs (setRuns) replace it until the next text or format.
    void setText(const QString& text);
    void setFormat(Format format);
    /* Shows the runs: the document is built from them at the next polish (head comment). */
    void setRuns(std::vector<RichTextRun> runs);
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

    // Slots of the role styles: 1..roleCount - 1 (vlqt_text_role); 0 is the Style pin.
    static constexpr int roleCount = VLQT_TEXT_ROLE_LIST_ITEM + 1;

    /* Lays one slot of the element's style table over the document. Slot 0 is the Style pin: the default font of the
     * document (applyTextStyleToFont over the pin font), the default text color and the line height. Slots 1..12 are the
     * role styles (vlqt_text_role, head comment): Html only, parsed again when the CSS of the roles changed, only the axes
     * and features laid over again when only these changed; with runs, the ranges of the role are set again. Slots from
     * VLQT_TEXT_STYLE_FIRST_SPAN_SLOT on are the styles of runs: their ranges are set again at the next polish. */
    void applyStyleSlot(quint16 slot, const TextStyleSlot& style);

    /* Read back (test hooks): what the runs cost. builds = documents built from runs; slotApplications = style slots and
     * roles whose ranges were set again after a change (one per changed slot); rangeApplications = char formats set by these;
     * blockMeasures = blocks whose unwrapped width was measured (head comment). */
    struct RunStats {
        qint64 builds = 0;
        qint64 slotApplications = 0;
        qint64 rangeApplications = 0;
        qint64 blockMeasures = 0;
    };
    const RunStats& runStats() const { return stats_; }
    int runCount() const { return int(runs_.size()); }

    /* The document, laid out for the current state (polishes first). For 05-07: a caller that edits it (char formats of
     * a role, runs) calls invalidateLayout() afterwards; a later text or format change parses the document again and drops
     * such edits.
     * TODO: font sizes that such an edit sets are not scaled by Autofit (only the sizes of the parse and of runs are, role
     * sizes included); 07 decides. */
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
    enum Dirty : quint16 {
        DirtyContent = 1,    // text or format: parse again
        DirtyFont = 2,       // pin font or style: default font of the document
        DirtyLineHeight = 4, // pin or style line height: block formats
        DirtyOption = 8,     // wrap mode, horizontal alignment: default text option
        DirtyWidth = 16,     // item width: layout width only
        DirtyLayout = 32,    // the document was edited from outside (invalidateLayout)
        DirtyFit = 64,       // item height or font size mode: only Autofit looks at it
        DirtyRoles = 128,    // axes or features of a role style: laid over the role ranges again (applyRoleFontLists)
        DirtySlots = 256     // runs: a style slot or role changed, its ranges are set again (applyPendingSlots)
    };
    // After these the natural width is measured again (not only the layout width).
    static constexpr quint16 contentBits = DirtyContent | DirtyFont | DirtyLineHeight | DirtyOption | DirtyLayout | DirtyRoles | DirtySlots;
    void markDirty(quint16 bits);
    // The layout width, set only when it changes: QTextDocument lays out the whole document again on every setTextWidth.
    void setLayoutWidth(qreal width);
    // The pin font with the style laid over it, its size times scale (Autofit).
    QFont composedFont(qreal scale = 1) const;
    // The factor on the default font and on the explicit sizes of the fragments; layouts nothing itself.
    void applyScale(qreal scale);
    // Records the explicit font sizes of the parsed document (the baseline applyScale multiplies) and drops the size
    // adjustment of a heading where an explicit size is set.
    void collectExplicitSizes();
    // Largest overshoot of the laid-out document against the item for the fitted axes: <= 1 fits.
    qreal overshoot() const;
    // Finds the scale that fits the item (see updatePolish) and leaves the document laid out with it.
    void fitFontSize();
    qreal topOffset() const; // vertical alignment of the document inside the item
    // The default style sheet of the role styles (head comment); empty when no role sets a field CSS has.
    QString roleStyleSheet() const;
    // Fills roleRuns_ for the current parse: the roles of every character, as runs.
    void detectRoleRuns();
    // Lays the axes and features of the role styles over their runs (and removes those of a role no longer set).
    void applyRoleFontLists();

    // --- runs (head comment) ---
    // A range of characters of one span or line break, with the paragraph run of its block (-1 = none).
    struct RunRange {
        int position;
        int length;
        int run;
        int paragraph;
        bool sized; // its format has an explicit font size (Autofit sets it again per scale)
        bool lists; // its format has axes or features (they start from those of the default font)
    };
    struct ParagraphBlock {
        int position;
        int run;
    };
    // Qt's look of a role's tag with the role style laid over it, from a probe parse (head comment).
    struct RoleFormat {
        QTextCharFormat chars;
        QTextBlockFormat block; // block roles only
        QTextListFormat list;   // ListItem only
        bool valid = false;
    };
    const RoleFormat& roleFormat(int role);
    const TextStyleSlot* spanStyle(quint16 slot) const; // nullptr = none sent
    // The merged char format of a run inside the block of paragraph (-1 = none): the paragraph layers, and the span layers
    // and link for a span; sized and lists as in RunRange. At scale_.
    QTextCharFormat runFormat(int run, int paragraph, bool& sized, bool& lists);
    QTextBlockFormat paragraphBlockFormat(int paragraph);
    void buildFromRuns();
    void addRange(int position, int length, int run, int paragraph, bool sized, bool lists);
    // Sets the merged formats of the ranges again; counted in stats_ when count is true.
    void setRangeFormats(QTextCursor& cursor, const std::vector<int>& ranges, bool count);
    // Sets block format and block char format of the paragraphs whose run uses slot (or role, when role is not 0).
    void setParagraphFormats(QTextCursor& cursor, quint16 slot, quint16 role);
    // Sets the ranges of the pending slots and roles again, and those with axes or features after a new default font.
    void applyPendingSlots(bool fontChanged);
    // The unwrapped width of the document from the widths of its blocks (head comment); all = measure every block again.
    qreal measureNaturalWidth(bool all);
    qreal blockNaturalWidth(const QTextBlock& block);
    // Marks the blocks of a range for measureNaturalWidth.
    void staleBlocks(int position, int length);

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
    float appliedLineHeight_ = 1;        // line height of the blocks in freeBlocks_; 1 = single
    std::vector<int> freeBlocks_;        // positions of the blocks without a line height of their own in the parse
    std::array<TextStyleSlot, roleCount> roles_{}; // index = role; [0] unused (the Style pin is style_)
    QString roleCss_;                    // roleStyleSheet() as set on the document
    // A run of characters with the same roles (bit 1 << role), from detectRoleRuns.
    struct RoleRun
    {
        int position;
        int length;
        quint16 roles;
    };
    std::vector<RoleRun> roleRuns_;
    bool roleRunsValid_ = false;         // roleRuns_ belong to the current parse
    quint16 probedRoles_ = 0;            // roles whose ranges came from a probe parse in detectRoleRuns
    bool roleFontListsApplied_ = false;  // a fragment carries axes or features of a role
    bool runsMode_ = false;                 // the document shows runs_, not text_
    std::vector<RichTextRun> runs_;
    std::vector<TextStyleSlot> spanStyles_; // index = slot - VLQT_TEXT_STYLE_FIRST_SPAN_SLOT
    std::vector<RunRange> ranges_;          // in document order
    std::vector<ParagraphBlock> paragraphs_;
    std::vector<std::vector<int>> slotRanges_;          // index = slot - first span slot: ranges whose format reads the slot
    std::array<std::vector<int>, roleCount> roleRanges_; // index = role: ranges whose format reads the role
    std::vector<quint16> pendingSlots_;     // changed span slots, each once
    quint16 pendingRoles_ = 0;              // changed roles (bit 1 << role) while runs are shown
    std::array<RoleFormat, roleCount> roleFormats_{};
    std::vector<qreal> blockWidths_;        // index = block number: unwrapped width, < 0 = measure again
    RunStats stats_;
    quint16 dirty_ = DirtyContent | DirtyFont | DirtyOption | DirtyWidth;
};

} // namespace vlqt
