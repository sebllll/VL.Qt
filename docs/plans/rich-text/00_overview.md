# Rich text in VL.Qt – overview (Issue #447)

Today `Text` draws one style per element: no bold word in a sentence, no link, no variable-font axes. When these packages are done, `Text` takes HTML or a patched `RichText` chain, styles parts of it through `TextStyle` and `TextStyleSheet` (axes and OpenType features included), chooses its render type, and reports links through a `Link` interaction. Everything maps Qt's own text engine; a measurement at the start shows whether animated axes are fast enough with it.

The decisions of the brainstorm are in [docs/design/rich-text.md](../../design/rich-text.md) (the brainstorm file is gone) and are not reopened here. The technical decisions the brainstorm left to the build are in the table "Decisions" below.

## Packages

| # | Package | Issue | Depends on | Status |
| --- | --- | --- | --- | --- |
| 01 | [Measure animated variable-font axes with Qt's text](01_axis-measurement.md) | #454 | – | done (#463) |
| 02 | [Render Type pin on Text](02_render-type.md) | #455 | – | done (#464) |
| 03 | [TextStyle node and Style pin on Text](03_text-style.md) | #456 | – | done (#465) |
| 03b | [One text style type for Text and widget Style](03b_one-text-style-type.md) | #467 | 03 | done (#469) |
| 04 | [Format pin: Html through the RICH_TEXT element](04_html-rich-text-element.md) | #457 | 02, 03, 03b | done (#470) |
| 05 | [TextStyleSheet: text styles per role](05_text-style-sheet.md) | #458 | 04 | done (#471) |
| 06 | [RichText chain and Rich Text pin](06_rich-text-chain.md) | #459 | 04, 05; informed by 01 | done (#472) |
| 07 | [Link interaction](07_link-interaction.md) | #460 | 06 | done (#476) |
| 08 | [FromHtml node (optional)](08_from-html.md) | #461 | 06 | dropped |
| 09 | [Design note and cleanup](09_design-note.md) | #462 | 07, 10 | done (#481) |
| 10 | [Profile Qt's Curve text rebuild](10_curve-profiling.md) | #466 | 04 | done (#478) |

```mermaid
flowchart LR
  P01[01 Axis measurement] -.informs.-> P06
  P02[02 Render Type] --> P04
  P03[03 TextStyle + Style pin] --> P03b[03b One text style type]
  P03 --> P04[04 Html + RICH_TEXT element]
  P03b --> P04
  P04 --> P05[05 TextStyleSheet]
  P04 --> P10[10 Curve profiling]
  P04 --> P06[06 RichText chain]
  P05 --> P06
  P06 --> P07[07 Link interaction]
  P06 -.dropped.-> P08[08 FromHtml]
  P07 --> P09[09 Design note]
  P10 --> P09
```

01 runs in parallel with 02 and 03. 02 and 03 can run in parallel. 03b follows 03 and comes before 04: it settles the final shape of `SET_TEXT_STYLES` (slot meaning, units) that 04 builds on. 10 follows 04 and comes before 09. One PR per package, against `develop`.

## Two native text elements behind one node

`QQuickText` keeps drawing plain text, as now. Html and `RichText` need a document that QtNative builds and edits itself (char formats with axes and features, role styles, link hit test); `QQuickText` does not expose its document. So QtNative gets a second element type, `RICH_TEXT`: a `QQuickItem` that owns a `QTextDocument` and draws it with the public `QSGTextNode::addTextDocument` (Qt 6.7+).

The C# `Text` node picks the element type from its inputs; the reconciler already replaces an element whose type changes.

```mermaid
flowchart LR
  T[Text node] -->|Format = PlainText, Rich Text not connected| P[TEXT: QQuickText]
  T -->|Format = Html| H[RICH_TEXT: QTextDocument.setHtml]
  T -->|Rich Text connected| R[RICH_TEXT: document built from runs]
  S[TextStyle / TextStyleSheet] --> P & H & R
  H & R --> L[Link interaction: anchorAt]
```

`TextStyle` on the `Style` pin works on both: on `TEXT` through `QFont` (`setVariableAxis`, `setFeature`), on `RICH_TEXT` as the document's default char format.

## New pins and nodes (node browser view)

```text
Text        … existing pins …, Format (PlainText|Html), Render Type (DistanceField|Curve|Native),
            Style (TextStyle), Rich Text (RichText, optional), Text Style Sheet (TextStyleSheet, optional)
SetText     (Qt.Style, widget style) Style (TextStyle), States – the same TextStyle type as on Text (03b)
TextStyle   Font Family, Font Size, Weight, Italic, Color, Line Height, Letter Spacing,
            Underline, Strikeout, Variable Axes (Spread<FontAxis>), Features (Spread<FontFeature>)
            – every pin optional; an unset pin inherits
FontAxis    Tag ("wght"), Value      FontFeature   Tag ("smcp"), Value (default 1)
TextStyleSheet  Strong, Emphasis, H1 … H6, Code, Link, Quote, ListItem   (each an optional TextStyle)
Span        Input (RichText), Text, Style, Role, Link      Paragraph  Input, Style      LineBreak  Input
Link        Input (Interaction), Hovered Link (channel, string), On Link Click (channel, string)
```

## Wire format

Styles travel as field lists, like `SET_STYLE`: only set fields are sent, so "unset = inherited" costs nothing. Two new ops:

```c
VLQT_OP_SET_TEXT_STYLES = 19, /* u32 id, u16 count, u16 flags: style table of a text element
                                 (slot 0 = Style pin, 1.. = roles, then span styles); entries u16 slot,
                                 u16 field, u8 valueType, value; axes and features as tag/value lists */
VLQT_OP_SET_RICH_TEXT   = 20, /* u32 id, u32 runCount: runs of kind span|paragraph|break,
                                 each with UTF-8 text, u16 style slot, u16 role, link UTF-8 */
```

A changed style value sends one slot; QtNative re-applies that char format to the cursor ranges that use it, without rebuilding the document. That is the hot path for animated axes, and package 01 measures it.

## Gate of every package

Every package ends with the gate of `AGENTS.md`: `tools/build.ps1 -Test`, node-API snapshot (`VLQT_UPDATE_SNAPSHOT=1`), `python tools/check-source-rules.py`, `python tools/vl-patch-check.py` and `tools/vvvvc.ps1 -File` on its help patch, docs page updated, encoding. A new help patch is listed in `help/Help.xml` (topic "Text") and gets `manual-check`. The user page `docs/text.md` is created by 02 and extended by every later package.

## Decisions

| Decision | Choice | Why |
| --- | --- | --- |
| Native element for Html and `RichText` | New `RICH_TEXT` type owning a `QTextDocument`, drawn with `QSGTextNode::addTextDocument`; plain text stays `QQuickText` | `QQuickText` hides its document; plain text keeps today's behavior and speed |
| Choice of element type | Made by the C# `Text` node from `Format` and `Rich Text`; type change = element replaced | The reconciler already does this; no runtime switch inside QtNative |
| Style transport | Field lists in a per-element style table (`SET_TEXT_STYLES`), one slot per style | Optional fields cost nothing; one changed value updates one char format |
| Axes and features as pins | `Spread<FontAxis>` and `Spread<FontFeature>` with small create nodes | Typed, patchable, matches `QHash<QFont::Tag, …>` |
| `Elide` with Html/`RichText` | Ignored, documented | Qt does not elide rich text |
| `Autofit` with Html/`RichText` | Bisection over one font scale factor in QtNative | Keeps #447's requirement that autofit works with styled text |
| Role detection (05) | Rules on the parsed formats, pre-pass only where a rule fails | Smallest step that keeps inline `style=""` on top |
| One text style type | `TextStyle` for `Text` and for the widget `Style`, one per state, sent as `SET_TEXT_STYLES` (03b) | Two types for the same thing would double nodes, pins, docs and native code |
| Tracking | #447 as parent with the packages as GitHub sub-issues, milestone 2.0 | GitHub shows progress itself |
| 08 `FromHtml` | Dropped (#461 closed) | `Text` with `Format = Html` shows HTML; a converted run list has no handle on the span to animate, so mixing or animating needs patched spans anyway; the C API, native walk and tests would be much surface for no concrete case |

## Risks

- `addTextDocument` with `DistanceField` and per-span axes may fill the glyph cache fast (one instance per axis value); 01 measures it and sets the quantization default before 06.
- Role detection on parsed HTML may not tell `<b>` from `style="font-weight:bold"`; 05 starts with that spike and has the pre-pass as fallback.
- `QSGTextNode::addTextDocument` is Qt 6.7+; the repo builds against 6.12, Linux packages must ship ≥ 6.7.

## Out of scope

- Engine levels 2 and 3 for axes (fixed layout, GPU interpolation): planned only if 01 says Qt is too slow.
- Images in HTML, text along paths, Markdown (later as a third `Format` value), custom HTML classes.
