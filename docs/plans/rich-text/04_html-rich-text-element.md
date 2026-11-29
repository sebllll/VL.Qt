# 04 – `Format` pin: Html through the new `RICH_TEXT` element (Issue #457)

## Goal

`Format = Html` shows Qt rich text (HTML 4 subset + CSS subset) in `Text`, with size, wrap, alignment, line height, render type, `Style` and `measuredSize` working as for plain text.

## Context

`QQuickText` does not expose its document, so QtNative gets a second element type `RICH_TEXT`: a `QQuickItem` that owns a `QTextDocument` and draws it with the public `QSGTextNode::addTextDocument` (Qt 6.7+). The C# `Text` node picks the element type; the reconciler replaces an element whose type changes. See [00_overview.md](00_overview.md) ("Two native text elements behind one node").

## Dependencies

- needs: 02 (`VLQT_PROPERTY_RENDER_TYPE`), 03 (`TextStyle`, `TextStyleWriter`), 03b (final `SET_TEXT_STYLES`: slot meaning, DIP)  · blocks: 05, 06

## Files

- new: `src/VL.Qt.Native/elements/type_rich_text.cpp`, `rich_text_item.h`, `rich_text_item.cpp` (QQuickItem, `QTextDocument`, `updatePaintNode` with `QSGTextNode::addTextDocument`)
- change: `src/VL.Qt.Native/protocol.h` + C# mirror (`VLQT_ELEMENT_TYPE_RICH_TEXT`, `VLQT_PROPERTY_TEXT_FORMAT`)
- change: `src/VL.Qt/Elements/Text.cs`, `src/VL.Qt/Nodes/Elements/TextNode.cs` (`Format` pin, element type choice)
- change: `src/VL.Qt.Native/elements/elements.h` head comment, only if a Qt private class is used
- change: `docs/text.md`, `docs/design/element-model.md` (line "no rich text")
- new: `help/Qt/HowTo Show HTML Text.vl`, line in `help/Help.xml`

## Interfaces

- `enum TextFormat { PlainText, Html }`; `Format = PlainText` → `TEXT`, `Format = Html` → `RICH_TEXT`.
- `RichTextItem::document()`, `applyStyleSlot(slot)`, `anchorAt(QPointF)` for 05–07.
- `RICH_TEXT` accepts `VLQT_PROPERTY_RENDER_TYPE` and slot 0 of `SET_TEXT_STYLES` (default char format).

## Behavior decided here

- `Elide` applies to plain text only (Qt does not elide rich text either); `docs/text.md` says so.
- `Autofit` on `RICH_TEXT`: QtNative scales the document's font sizes by one factor found by bisection (at most 8 layouts), only when text, size or style changed.

## Acceptance

- [ ] Switching `Format` at runtime replaces the element without a leak (SmokeTest leak check)
- [ ] `measuredSize` matches the document size
- [ ] SmokeTest reference image of an HTML sample with bold, italic, heading, list
- [ ] Help patch (`manual-check`), docs, snapshot

## Task cut

1. Interface: element type, item skeleton, props table (Opus) – files: `protocol.h`, `rich_text_item.h`, `type_rich_text.cpp`.
2. Paint node + layout + measure (Opus) – files: `rich_text_item.cpp`.
3. Autofit bisection (Sonnet) – files: `rich_text_item.cpp`.
4. C# pin + type switch in the node (Sonnet) – files: `Text.cs`, `TextNode.cs`, `node-api.txt`.
5. SmokeTest trace + leak test (Sonnet) – files: `src/VL.Qt.SmokeTest`.
6. Docs + help patch (Sonnet, `vvvv-fileformat` + `vvvv-pad-layout`).

## Verification

Gate of `AGENTS.md` (see overview), including the protocol drift tests; QtNative rebuilt and vvvv restarted before the help patch check; a person checks the help patch (`manual-check`).
