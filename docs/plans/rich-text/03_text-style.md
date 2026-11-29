# 03 – `TextStyle` node and the `Style` pin of `Text` (Issue #456)

## Goal

One look for the whole text, including variable-font axes and OpenType features, with every value optional: an unset value inherits.

## Context

the brainstorm ("Decided", now [docs/design/rich-text.md](../../design/rich-text.md)); wire format and pin list in [00_overview.md](00_overview.md). Qt 6.7+ exposes axes and features on `QFont` (`setVariableAxis`, `setFeature`).

## Dependencies

- needs: –  · blocks: 04, 05, 06 (they reuse `Merge` and `TextStyleWriter`)
- runs in parallel with 01 and 02

## Files

- new: `src/VL.Qt/Text/TextStyle.cs` (immutable record with `Optional<T>` fields), `src/VL.Qt/Text/FontAxis.cs`, `src/VL.Qt/Text/FontFeature.cs`
- new: nodes `src/VL.Qt/Nodes/Text/TextStyleNode.cs`, `FontAxisNode.cs`, `FontFeatureNode.cs`
- change: `src/VL.Qt/Nodes/Elements/TextNode.cs` (`Style` pin)
- change: `src/VL.Qt.Native/protocol.h` + C# mirror (`VLQT_OP_SET_TEXT_STYLES = 19`, field enum `vlqt_text_style_field`), `src/VL.Qt.Native/elements/type_text.cpp` (apply slot 0 to the `QFont`)
- change: `docs/text.md`
- new: `help/Qt/HowTo Style Text.vl` (animated `wght`), line in `help/Help.xml`

## Interfaces

- `TextStyle` pins: Font Family, Font Size, Weight, Italic, Color, Line Height, Letter Spacing, Underline, Strikeout, Variable Axes (`Spread<FontAxis>`), Features (`Spread<FontFeature>`); every pin optional.
- `FontAxis(Tag, Value)`, `FontFeature(Tag, Value = 1)`.
- `TextStyle.Merge(TextStyle over)`: set fields of `over` win; used by 05 and 06.
- `TextStyleWriter`: wire encoder of `SET_TEXT_STYLES` (u32 id, u16 count, u16 flags; entries u16 slot, u16 field, u8 valueType, value; axes and features as tag/value lists), reused by 04–06. 03 writes slot 0 only.
- Cascade: element pins < `Style`.

## Acceptance

- [ ] Unset fields keep the element's pin values
- [ ] Axes and features reach Qt (`QFont::variableAxisTags`, unit test via SmokeTest readback)
- [ ] A changed axis value sends one field, not the whole element
- [ ] No allocation per frame when nothing changed
- [ ] Help patch with animated `wght` (`manual-check`), `docs/text.md` extended, snapshot regenerated

## Task cut

1. Interface: types, `Merge`, field enum, wire layout (Opus) – files: `Text/*.cs`, `protocol.h`, C# mirror.
2. Native apply on `QQuickText` (Sonnet) – files: `type_text.cpp`.
3. Nodes + docs + snapshot (Sonnet) – files: `Nodes/Text/*`, `TextNode.cs`, `docs/text.md`, `node-api.txt`.
4. Tests (Sonnet) – files: `src/VL.Qt.Tests`, `src/VL.Qt.SmokeTest`.
5. Help patch (Sonnet, `vvvv-fileformat` + `vvvv-pad-layout`).

## Verification

Gate of `AGENTS.md` (see overview). Unit tests for `Merge` and the writer (field-level diff); SmokeTest readback of `QFont` axes/features; a person checks the help patch (`manual-check`).
