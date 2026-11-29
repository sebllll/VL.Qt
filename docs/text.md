# Text

`Text` (category `Qt.Elements`) draws one piece of text: plain text with one style (one font, one size, one color), HTML with bold, italic, headings, lists and more inside one text, or a rich text that you chain together from spans. Connect it to a `Renderer` or a `Group`. This page describes the pins that change how the text looks.

## The Text node

- `Size` is the box the text is aligned, wrapped and elided in; the position comes from `Transform` and `Anchor`.
- `Font Family`, `Font Size`, `Weight`, `Italic` and `Color` set the look. An empty `Font Family` is the system default.
- `Horizontal Alignment`, `Vertical Alignment`, `Wrap`, `Elide`, `Line Height`, `Letter Spacing` and `Autofit` lay the text out inside `Size`.
- `Measured Size` returns the size of the laid-out text of the last frame, `Scene Bounds` its place in the scene.
- The optional pin `Render Type` chooses how the glyphs are drawn (see [Render type](#render-type)).
- The optional pin `Style` takes a `TextStyle` (see [Style](#style)).
- The optional pin `Format` says whether `Text` is plain text or HTML (see [Format](#format)).
- The optional pin `Rich Text` takes a text chained from `Span`, `Paragraph` and `LineBreak` nodes (see [Rich Text](#rich-text)).
- The `Link` node at `Interaction` reports the link under the mouse and the clicks on links (see [Links](#links)).
- The common pins (`Opacity`, `Clip`, `Debug`, `Interaction`, `Effect`, `Enabled`) are the same as on `Rectangle`.

## Format

The optional pin `Format` says how the `Text` pin is read.

| Value | The text is | Use it for |
|---|---|---|
| `PlainText` (default) | shown as it is, in one style | labels, captions, text that gets its look from the pins and `Style` |
| `Html` | HTML: parts of the text can differ in weight, slant, size, color and underline | a sentence with a bold word, headings, lists, links |

`Html` understands the HTML 4 tags and the CSS properties that Qt's text engine knows: bold, italic, underline, headings (`<h1>` … `<h6>`), paragraphs, lists, links, colors (`<span style='color:#ff8c33'>`) and sizes. Anything else is ignored. Tags in a plain text are not read, they are drawn as typed.

- **Same pins for both formats.** `Size`, `Wrap`, `Horizontal Alignment`, `Vertical Alignment`, `Line Height`, `Render Type`, `Style`, `Autofit`, `Measured Size` and `Scene Bounds` work as for plain text. `Font Family`, `Font Size`, `Weight`, `Italic` and `Color` (and the same fields of `Style`) are the default look: HTML that sets a font, size, weight or color itself wins over them.
- **`Elide`** applies to plain text only. With `Html` it is ignored.
- **`Line Height`** is applied to every block of the text that has no line height of its own: a block with a `line-height` in the HTML, or in the role style of the [Text Style Sheet](#text-style-sheet), keeps it. At 1 those blocks are single-spaced again.
- **`Autofit`** scales the text with one factor: the default font and the sizes that the HTML sets explicitly shrink together, so headings and body text keep their ratio. It never grows the text beyond what the pins and the HTML ask for, and it works in whole pixels. `VerticalFit` and `Fit` fit again when the height of `Size` changes.
- **Changing `Format` replaces the element.** The old element is removed and a new one is built. Keep one `Format` per `Text` node where you can, and use a second `Text` node for the other format.

The help patch `HowTo Show HTML Text` shows both a wrapped HTML text and one with `Autofit`. How the parts of an HTML text (bold, headings, code, links) get a look of their own: [Text Style Sheet](#text-style-sheet).

## Render type

The optional pin `Render Type` chooses how the glyphs are drawn. The text, its layout and its size do not change, only the quality at the edges and the cost of changing it.

| Value | Use it for | Notes |
|---|---|---|
| `DistanceField` (default) | most text, and text that is animated, scaled or moved | Smooth at every size and cheap to change. Very large text can round off sharp corners. |
| `Curve` | very large text, or small text that is scaled up a lot | Keeps sharp outlines and corners at any size. For static or rarely changing text only (see below). |
| `Native` | small text such as labels, and text that stays still | The system's own text drawing with its hinting, crisp at small sizes. Not made for animation or scaling. |

- `Curve` redraws every glyph each time the text changes (new text, size, weight or an animated font axis). On the arm64 notebook a changed frame costs about 26–35 µs per glyph, so beyond a few hundred glyphs it drops below 60 fps. `DistanceField` animates about 3,000 glyphs at 60 fps. For animated text or animated font axes use `DistanceField`.
- Leave the pin on `DistanceField` unless the edges of large text look soft (use `Curve`) or small text looks blurry (try `Native`).
- `Native` looks different between systems (Windows, Linux), because each draws with its own rules.

## Style

The optional pin `Style` gives the whole text one look made with the `TextStyle` node (category `Qt.Text`). `TextStyle` has the pins `Font Family`, `Font Size`, `Weight`, `Italic`, `Color`, `Line Height`, `Letter Spacing`, `Underline`, `Strikeout`, `Variable Axes` and `Features`. Every pin is optional.

- **Unset inherits.** A pin you do not connect on `TextStyle` leaves the value of the matching pin on `Text` untouched. Cascade: pins of `Text` < `Style`. `Underline` and `Strikeout` only exist on `TextStyle`.
- **Variable axes.** `Variable Axes` takes a spread of `FontAxis` (`Tag`, `Value`), for example `wght` 650 or `wdth` 87. An axis the font does not have is ignored. A `Weight` on `TextStyle` or `Text` and a `wght` axis both set the weight; give only one of them.
- **Features.** `Features` takes a spread of `FontFeature` (`Tag`, `Value`, default 1), for example `smcp` (small capitals), `tnum` (tabular numbers) or `ss01`. Value 0 switches a feature off, higher values pick an alternate. A feature the font does not have is ignored, so check the font: the Roboto Flex of the help patches has `liga` and `pnum` (proportional figures) but no `frac`, `smcp` or `tnum`. Features work in every `Render Type`.
- **Whole lists.** A connected `Variable Axes` or `Features` replaces the list below it; lists are not merged per tag. An empty spread on the pin means "none", while an unconnected pin means "inherit".
- **Units.** `Font Size` and `Letter Spacing` are in units of the scene here (`0.12` = 12 DIP with `DIPTopLeft`). The same `TextStyle` also styles the text of widgets through `SetText`, where they are DIP (see [Styles](styles.md#text-of-a-widget)).
- **Tags.** A tag is four printable ASCII characters ("wght"); anything else is skipped.
- Animating one axis value changes only that value in QtNative, not the whole text style. To animate axes, keep `Render Type` on `DistanceField` (see above).
- `TextStyle`, `FontAxis` and `FontFeature` return the same value as in the last frame while their pins do not change, so a still style costs nothing.

## Text Style Sheet

The optional pin `Text Style Sheet` of `Text` gives the parts of an HTML text a look of their own, by role. The `TextStyleSheet` node (category `Qt.Text`) has one optional pin per role, each taking a `TextStyle`: `Strong` (`<b>`, `<strong>`), `Emphasis` (`<i>`, `<em>`), `H1` … `H6` (headings), `Code` (`<code>`, `<pre>`, `<tt>`), `Link` (`<a href>`), `Quote` (`<blockquote>`) and `ListItem` (`<li>`). Connect its output to `Text Style Sheet`. The help patch `HowTo Style HTML Roles` shows four roles.

- **Format `Html` only.** With `PlainText` the pin has no effect.
- **Cascade.** Pins of `Text` < `Style` < role style < `style=""` in the HTML. A role style is set field by field: it wins over the default look, and HTML that sets the same field itself (`<b style='color:#00ff00'>`) wins over it. A `style=""` that only looks like a tag, `<span style='font-weight:700'>`, is no role.
- **Unset keeps the default look.** A role you do not connect, and a field you do not set on its `TextStyle`, keep the look of the tag: bold text stays bold, `<h1>` stays large, a link stays underlined.
- **Units.** `Font Size` and `Letter Spacing` are in units of the scene, as on `Style`. A role's size is a fixed size: `Autofit` scales it with the rest of the text.
- **Limits.**
  - `Underline` and `Strikeout` on a role are decided together: set one and the other is the tag's. A link stays underlined.
  - `Line Height` applies to block roles only (headings, `Quote`, `ListItem`).
  - A `style=""` that sets a word spacing on a tagged span hides that span from `Variable Axes` and `Features` of its role.
- **Animating.** A new `Color` or `Font Size` on a role lays the whole text out again, so animate them on short texts only. A new axis value or feature does not.
- `TextStyleSheet` returns the same value as in the last frame while its pins do not change.

## Rich Text

The optional pin `Rich Text` of `Text` shows a text that you build in the patch, without HTML. Three nodes (category `Qt.Text`) make the chain, each takes the chain so far at `Input` and returns a longer one; connect the last node to `Rich Text`. The help patch `HowTo Build Rich Text` shows a heading with an animated span, a line break and a link.

- `Paragraph` (`Input`, `Style`, `Role`) starts a block. The roles `H1` … `H6`, `Quote`, `ListItem` and `Code` give the block its format, as the same tags do in HTML. `Role` and `Style` may stay unset: the paragraph is then a normal block.
- `Span` (`Input`, `Text`, `Style`, `Role`, `Link`) adds a piece of text with its own look. `Style` is a `TextStyle`; `Role` is a part such as `Strong` or `Code`. A `Link` makes the span a link: its role is `Link` unless you set a `Role`. A new line in `Text` becomes a line break inside the paragraph.
- `LineBreak` (`Input`) ends the line inside a block.
- **The pin wins.** With `Rich Text` connected, `Text` and `Format` are ignored. The pins of `Text` (`Font Family`, `Font Size`, `Size`, `Wrap`, alignment, `Line Height`, `Render Type`, `Autofit`), `Style` and `Text Style Sheet` work as for HTML.
- **Cascade.** Pins of `Text` < `Style` of `Text` < role of the paragraph < `Style` of the paragraph < role of the span < `Style` of the span. A role takes its look from the [Text Style Sheet](#text-style-sheet), or the default look of its tag when the sheet leaves it out, the same as in HTML.
- **Switching.** Changing `Text` between plain text and `Rich Text` replaces the element, so keep one of them per `Text` node where you can. Switching between `Rich Text` and `Format` = `Html` does not.
- **Animating.** A new value in the `Style` of one span, for example a variable font axis (`Variable Axes` with `FontAxis`), changes only that value: it is cheap. A new `Text`, `Role` or `Link`, or a node added to or removed from the chain, sends the whole text again and builds it again. Animate styles, and animate texts on short texts only.
- A chain that did not change sends nothing: the nodes return the same chain as in the last frame while their pins do not change, and a `TextStyle` returns the same style while its pins do not change.
- **Limits** (measured on the arm64 notebook with Bahnschrift `wght` and background load; the time is the work per changed frame):
  - Without wrapping (`Wrap` = `NoWrap`), 3,000 animated glyphs take about 6.6 ms and 6,000 about 13.4 ms.
  - With `Wrap` = `WordWrap`, 3,000 animated glyphs take about 11.8 ms: every change measures the width of the whole text with two layouts.
  - A very long text with wrapping gets slow even when little of it changes: 13,000 glyphs of which 650 are animated take about 5.5 ms without wrapping, but about 39.6 ms with `WordWrap`. For a long text that animates, keep `Wrap` on `NoWrap`, or keep the text short.

## Links

The `Link` node (category `Qt.Interaction`) tells the patch which link of a rich text is under the mouse and which was clicked. Links come from `Format` = `Html` (`<a href='…'>`) and from the `Link` pin of a `Span` in a `Rich Text` chain. Connect `Output` of `Link` to the `Interaction` pin of the `Text` (or chain it with other interaction nodes). The help patch `HowTo React to Links` shows both.

- `Hovered Link` (optional channel, string) holds the address of the link under the mouse and is empty while there is none.
- `On Link Click` (optional channel, string) receives the address of every click on a link. A click is a press and a release on the same link, and a second click on the same link sends the same address again.
- **The patch decides.** VL.Qt opens nothing: use the address for what you want, for example to open it in a browser with a shell node, to switch a page or to start an animation.
- **One element.** A `Link` node acts on the one `Text` it is connected to. Like `Click`, it takes the clicks on the whole text, not only on the words; a click beside a link sends nothing. Input only reaches the element within its `Size`: a link drawn beyond it (text that overflows the box) is visible but can be neither hovered nor clicked, so make `Size` large enough for the text.
- **With Click.** `Link` and `Click` at one `Text` work together, in either order of the chain: a click on a link reaches both, a click beside it only `Click`.
- **Mouse and touch.** Only the mouse hovers; clicks also work with touch and pen.
- **Plain text has no links.** At a `Text` with `Format` = `PlainText` and no `Rich Text` the node does nothing and shows one warning at the node.
- **Look.** The mouse cursor does not change over a link. For a hover effect use `Hovered Link` and give the link another look, for example through the `Link` role of a [Text Style Sheet](#text-style-sheet).
- Values arrive one frame after the input, as with every interaction node.
