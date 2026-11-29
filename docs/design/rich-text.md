# Rich text

How `Text` shows more than one style in one text: the `Format` pin (plain text or HTML), the `Rich Text` chain, `TextStyle` and `TextStyleSheet`, links, and the `Render Type` pin with its limits. The code is `src/VL.Qt/Text/` (`TextStyle`, `TextStyleSheet`, `RichText`, `TextRole`, the writers), `src/VL.Qt/Nodes/Text/` (the nodes), `src/VL.Qt.Native/elements/rich_text_item.cpp` and `text_style.cpp` (the `RICH_TEXT` element and the style table). The user page is [../text.md](../text.md); the help patches `HowTo Show HTML Text`, `HowTo Style HTML Roles`, `HowTo Build Rich Text` and `HowTo React to Links` show the nodes.

## Context

`QQuickText` draws plain text with one font. It does not expose its `QTextDocument`, so there is no way to give a word its own weight, a variable-font axis or a link through it. Qt's public API for a document we own is `QSGTextNode::addTextDocument` (Qt 6.7 and later, the repo builds against 6.12): the document is drawn into the scene graph like any other text.

Two requirements shape everything below. Variable fonts are a core case: an axis such as `wght` is animated, also on a large block of text. And VL.Qt maps Qt first: axes and features go through Qt's own text (`QTextCharFormat::setFontVariableAxes`, `setFontFeatures`, `QFont::setVariableAxis`), and an own glyph engine is built only if a measurement shows Qt is too slow. Qt's CSS parser has no `font-variation-settings`, so a style sheet cannot carry axes; this rules out the obvious route (generate CSS) and explains the shape of the style nodes.

Words as in the [glossary](../glossary.md).

## Design

### Two native elements behind one node

Plain text stays `TEXT` (`QQuickText`): today's behaviour and speed. HTML and the `Rich Text` chain use a second element, `RICH_TEXT`, a `QQuickItem` that owns a `QTextDocument` and draws it with `addTextDocument`. The C# `Text` node picks the element type from `Format` and `Rich Text`; a changed type replaces the element, which the reconciler already does for any type change ([reconciler-identity.md](reconciler-identity.md)), so QtNative has no runtime switch.

Because of that, switching between plain text and rich text rebuilds the element, while switching between `Html` and `Rich Text` does not. There is no separate `RichText` element next to `Text`: it would repeat nearly every pin of `Text`. The pin `Rich Text`, when connected, wins over `Text` and `Format`.

```mermaid
flowchart LR
  T[Text node] -->|PlainText, no Rich Text| P[TEXT: QQuickText]
  T -->|Format = Html| H[RICH_TEXT: setHtml]
  T -->|Rich Text connected| R[RICH_TEXT: document built from runs]
  S[TextStyle, TextStyleSheet] --> P & H & R
  H & R --> L[Link interaction: anchorAt]
```

`Elide` is ignored with HTML and `Rich Text`, because Qt does not elide rich text. `Autofit` is a bisection over one font scale factor in QtNative, so headings and body text keep their ratio and autofit works with styled text.

### One text style type

`TextStyle` is the only text style type: the `Style` pin of `Text` takes it for the whole text, a span takes it for a run, a role of the style sheet takes it for a role, and the widget `Style` takes one per state. Every field is optional and an unset field inherits.

Text is a type of its own and not a field group of the widget `Style`, because a text style addresses parts of a text, not states of a control. Widgets use the same type, because a second type with the same fields would double nodes, pins, documentation and native code, and every field added later (axes, features, letter spacing) would have to be added twice ([styles.md](styles.md#one-text-type)).

Styles travel as field lists in a per-element style table (`SET_TEXT_STYLES`): only fields that are set are sent, so "unset" costs nothing on the wire, and one changed value sends one slot. The meaning of a slot depends on the element: on `Text` slot 0 is the `Style` pin and the following slots are roles and span styles; on a widget the slots are its states. QtNative re-applies the char format of a changed slot to the ranges that use it, without rebuilding the document. This is the hot path of an animated axis.

Axes and features are typed spreads (`FontAxis`, `FontFeature`) with small create nodes, not strings, so they are patchable and map onto Qt's tag-to-value hash. A connected list replaces the list below it; lists are not merged per tag.

### Cascade and roles

The cascade from weak to strong: pins of `Text`, `Style`, role style from the `TextStyleSheet`, `style=""` inside the HTML. Each step sets field by field.

`TextStyleSheet` is one node with an optional `TextStyle` pin per role from a fixed set (`Strong`, `Emphasis`, `H1` to `H6`, `Code`, `Link`, `Quote`, `ListItem`). The role is an enum, not a string:

- A node per role would clutter the node browser.
- A string dictionary would not survive parsing, because Qt's HTML parser drops unknown tags and keeps no `class`. Custom looks therefore come through the chain, where a span carries its `TextStyle` directly.

**Role detection uses Qt's own CSS engine.** The parsed formats cannot tell `<b>` from `font-weight:bold` or `<blockquote>` from a margin, and a role style laid over the formats afterwards could not let `style=""` win. So QtNative writes the role styles as the document's default style sheet, with the tags of each role as selectors. Qt's importer applies it above the tag defaults and below `style=""`, field by field and through nested tags: the cascade, and "an unset field keeps Qt's look", come from Qt, the styles survive a new text, and a role's size is an explicit size that `Autofit` scales. Axes and features cannot go through CSS, so they are laid over the role's ranges after the parse. The ranges are found from the formats where they are unambiguous (heading level, list, anchor) and, for `Strong`, `Emphasis`, `Code` and `Quote`, from a probe parse with a marker word spacing on the role's tags, done only when such a role sets axes or features. The limits that follow (`Underline` and `Strikeout` of a role decide both; a `style=""` with a word spacing hides a span from the axes of its role; line height only for block roles) are listed on the user page.

### The RichText chain

The chain is an immutable list of runs (span, paragraph, break) built by `Span`, `Paragraph` and `LineBreak`, as in VL.RichTextKit. A span is an inline run: consecutive spans stay in one paragraph until a `Paragraph` or `LineBreak`. It is typed and not an HTML string because a span carries axes and features that HTML cannot express. `Span` has an optional `Role`, so the look of `Strong` stays central in the sheet, with the span's own `Style` on top, and an optional `Link`, which makes the role `Link` unless one is set.

A chain that did not change sends nothing, because the nodes return the same chain while their pins do not change. A changed style value updates one char format; a changed text, role, link or structure sends the whole text again and builds it again. That is why animating styles is cheap and animating texts is only for short texts.

### Links

Links come from `<a href>` and from the `Link` pin of a `Span`. The `Link` node is an Interaction node with the channels `Hovered Link` and `On Link Click`, opt-in like every other one ([events-and-interaction.md](events-and-interaction.md)). The hit test goes through the document layout (`anchorAt`), so it follows wrapping and alignment. The address is a plain string that the patch evaluates; VL.Qt opens no browser, because what a link means (a page, a scene, a state) belongs to the patch.

### Render type and its limit

`Render Type` names what a mode does (`DistanceField`, `Curve`, `Native`), not the Qt names. It stays the patcher's choice and is never switched automatically, because it changes the look.

- **`DistanceField`** is the default and is enough for animated axes up to about 3,000 animated glyphs per item at 60 fps. The limit counts the glyphs that change in a frame, not the document: layout is per paragraph, so a large document with one animated span stays cheap. The cost grows linearly above the limit, so the frame rate falls gently.
- **`Curve`** is for static or rarely changing text. Qt's curve glyph node rebuilds the vertices of every glyph occurrence of the whole item on every change, whatever the quantization. This is mostly inherent to how Qt renders curve text, with one avoidable third on top (a vertex list grown by reallocation although Qt has `reserve()`, and one extra copy into the geometry); even without it, Curve stays several times more expensive than `DistanceField`. It hits plain `Text` with per-frame text changes as well, so it is the limit of `Render Type` and not of rich text. Numbers and the reading of Qt's sources: [verdict in the research page](../research/rich-text-axes.md#verdict-inherent-cost-with-an-avoidable-third).
- **`Native`** is for small static text; it draws like the system and is not made for animation or scaling.

### Quantization of axes

An axis value is quantized before it reaches Qt: Qt keeps one font instance per distinct value, each with its own glyph cache, and the cost of a changed frame does not depend on the step (the step only decides how many frames change). The default is 0.5 % of the axis range, a relative step, so that `wght` (100 to 1000) and `slnt` (-10 to 0) step equally finely; an absolute step would be visible on one and wasteful on another. The step is stored per style and a pin may override it. Memory, not time, is the limit: instances are not evicted within a run, so animate a sub-range or use a coarser step for large blocks.

## Consequences

- Animate styles, not texts: an axis value in a span's `TextStyle` is cheap, a new text or a new chain is not. For animated axes keep `Render Type` on `DistanceField`.
- With `WordWrap`, the natural width of a text built from runs is kept per paragraph and only the paragraphs of a changed style are measured again, so an animated long text costs about as much as with `NoWrap`. HTML and plain text still measure the whole text with two layouts per change.
- Several animated axes multiply the font instances and so the memory.
- `TextStyle` has two units: scene units on `Text`, DIP on widgets. The pins say so.
- A role is found from its tag, never from a look: `<span style='font-weight:700'>` is no `Strong`.
- Not supported: images in HTML, text along a path (Qt's `Text` cannot do it; it would need own glyph placement as a separate element), custom classes in HTML, Markdown (Qt parses it, so it can become a third `Format` value).
- Protection: the unit tests, the drift tests of `protocol.h` and `vlqt.h` for the two ops and the role enum, SmokeTest images per role, and the node-API snapshot.

## Alternatives considered

- **Generate a CSS `<style>` block from the styles:** Qt's CSS has no `font-variation-settings`, so axes would be lost.
- **One `RichText` element next to `Text`:** it would repeat almost every pin of `Text`; a pin on `Text` does the same.
- **A text style type apart from the widget style:** doubles everything for the same fields (see One text style type).
- **A node per role, or a string dictionary for `TextStyleSheet`:** see Cascade and roles.
- **An own HTML pre-pass for role detection:** Qt's CSS engine already gives the cascade and "unset keeps Qt's look"; a pre-pass would have to rebuild both.
- **Own glyph engines for axes** (a fixed layout that shapes once, or GPU interpolation of outlines): not needed, `DistanceField` is fast enough with Qt's text.
- **Switching `Curve` to `DistanceField` automatically:** changes the look behind the patcher's back.
- **One node per span so that only the animated span is rebuilt:** would bring `Curve` down to the span's glyph count, not to frame time, and `DistanceField` does not need it.

## Open questions

- Qt's curve glyph node: the reallocation and the extra copy could be fixed upstream; the report is drafted in the research page and not filed.
- Keyboard focus and text input on rich text are not covered here: [#448](https://github.com/sebllll/VL.Qt/issues/448).

## Evidence

- [../research/rich-text-axes.md](../research/rich-text-axes.md): the axis measurement (frame, layout and node times per render type, cold and recurring instances, memory per instance, the quantization default, the limits above) and the profile of Curve with the reading of Qt 6.12.0's sources. Measured on the arm64 notebook with background load, 2026-11-28; the Curve bench and profile are also measured on x64. The axis matrix on x64 is not measured. Rerun: the Curve bench in `src/VL.Qt.Native/bench/` (see its README).
- Role detection and the style sheet were checked against test HTML in the SmokeTest (`vlqt_test_rich_text_format`), with a reference image per role.
