# Rich text (brainstorm)

Brainstorm record for rich text in VL.Qt. Becomes a design note under [../design/](../design/) once built.

## Decided

- **Format pin on `Text`** (2026-11-28): enum `PlainText` / `Html`; `Html` uses Qt's full rich text (HTML 4 subset + CSS subset), not `StyledText`. Markdown is not a priority; it can be added later as a third value because Qt parses it.
- **Render type pin on `Text`** (2026-11-28): values named for what they do, not Qt names: `DistanceField` (default, Qt `QtRendering`), `Curve` (`CurveRendering`), `Native` (`NativeRendering`).
- **Text styles are a type of their own** (2026-11-28), not part of the existing `Style` (`SetText`), because they address parts of a text, not states of a control. Amended 2026-11-29: one text style type for text and widgets; the widget `Style` takes a `TextStyle` per state instead of its own text part (package 03b).
- **`TextStyle` node** (2026-11-28): one look (font, size, weight, italic, color, line height, letter spacing, variable axes, OpenType features, …). Every property optional: unset means inherited. Connects to the style pin of `Text` (look of the whole text) or to a mapping node.
- **`TextStyleSheet` node** (2026-11-28): assigns a `TextStyle` to a role (`Strong`, `Emphasis`, `H1`–`H6`, `Code`, `Link`, `Quote`, `ListItem`, …). Not CSS, but patchable; good defaults per role (as with widget styles), so only what differs is set. QtNative applies the styles to the parsed document's char and block formats, not through a `<style>` block, because CSS cannot carry axes.
- **Shape of `TextStyleSheet`** (2026-11-28): one node with an optional `TextStyle` pin per role (fixed set, no strings). Custom looks come through the snippet chain (a span carries its `TextStyle` directly); custom classes in hand-written HTML only later, if needed, through our own pre-pass.
- **Cascade** (2026-11-28): element pins → `TextStyle` on the style pin → role style → inline `style=""` in the HTML.
- **Snippet node set** (2026-11-28), as in VL.RichTextKit: type `RichText`, an immutable list of inline spans (text + optional `TextStyle`) and breaks; nodes `Span (Input, Text, Style)`, `Paragraph (Input, Style)`, `LineBreak (Input)`, optionally `FromHtml`. A span is an inline run, not a block: consecutive spans stay in one paragraph until a `Paragraph` or `LineBreak`. Typed instead of an HTML string because a span carries axes and features that HTML loses. The chain is rebuilt only when an input changes; a changed style value updates only that char format in the document.
- **Optional `Role` pin on `Span`** (2026-11-28): the `TextStyleSheet` style of that role applies (e.g. `Strong`), the span's own `Style` on top; the look stays central in the sheet.
- **Optional `Rich Text` pin on `Text`** (2026-11-28): when connected it wins over `Text` and `Format`; `TextStyleSheet` applies to `Html` and `Rich Text` alike. No separate element, because it would duplicate almost all pins of `Text`.
- **Variable fonts: animated axes are a core case** (2026-11-28), with maximum performance, also for large text blocks.
- **Map Qt first, invent nothing** (2026-11-28): axes and features go through Qt's own text (cached, quantized font instances). Own glyph engines only if measurements show Qt is not fast enough.
- **Links** (2026-11-28): an Interaction node `Link` with the channels `Hovered Link` (state, the address under the pointer, empty if none) and `On Link Click` (event, the address); opt-in like every Interaction node, hit test through the document layout (`anchorAt`). In the chain an optional `Link` pin on `Span` (sets the address, role `Link` by default); in HTML `<a href>`. The address is a plain string the patch evaluates; VL.Qt opens no browser.

## Rejected

- **Images in HTML (`<img>`)** (2026-11-28): left out for now.
- **Text along paths** (2026-11-28): not built. Qt's `Text` cannot do it; it would need own glyph placement, a separate element.
- **One `RichText` element next to `Text`** (2026-11-28): replaced by the pins on the existing `Text`.
- **A node per role, or a string dictionary for `TextStyleSheet`** (2026-11-28): a node per role clutters the browser; Qt's HTML parser drops unknown tags and does not keep `class`, so dictionary names would not survive parsing.
- **Styles as a generated CSS `<style>` block** (2026-11-28): Qt's CSS has no `font-variation-settings`, so axes would be lost.

## Open

- Engine for animated axes, if Qt is too slow:
  1. Qt's text with font instances cached by quantized axis value; cost per step: relayout + glyph cache for the new instance.
  2. Fixed layout: shape once, swap only glyph appearance, no reflow (matches "duplexed" axes such as `GRAD`).
  3. GPU interpolation: glyph outlines plus variation deltas in GPU buffers, axis values as uniforms; per-glyph axes possible. Needs an own curve glyph renderer; Qt has nothing like it.
- First measurement: level 1 on a large block, with `DistanceField` and `Curve` (layout time, glyph cache growth, frame time).

## Findings

- Qt 6.12 headers (2026-11-28): `QTextCharFormat` has `setFontVariableAxes` and `setFontFeatures` (properties `FontVariableAxes`, `FontFeatures`), so axes and features work per span without private API. The CSS parser (`qcssparser_p.h`) has no variation property. `QQuickText` does not expose its document; a document we build ourselves is drawn through the public `QSGTextNode::addTextDocument` (Qt 6.7+) or a read-only `TextEdit`.
