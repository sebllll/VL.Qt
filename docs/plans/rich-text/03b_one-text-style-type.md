# 03b – One text style type for `Text` and widget `Style` (Issue #467)

## Goal

The text of a widget and the text of `Text` are styled by the same type: `TextStyle` (03). A widget gets axes, features, italic, letter spacing and the other fields of `TextStyle` without a second set of nodes and pins.

## Context

03 adds `TextStyle` for the `Style` pin of `Text`. The widget `Style` already has a text part, `TextStylePart` (`src/VL.Qt/Styles/`): color, font family, size and weight as `StateValues` per `StyleState`, sent in `SET_STYLE`. Two types for the same thing would double nodes, pins, docs and native code. Decision of the design spike (option b), taken by Sebastian: widgets use `TextStyle`, one per state. Overview: [00_overview.md](00_overview.md). The brainstorm kept the two apart ([docs/topics/rich-text.md](../../topics/rich-text.md), "Decided"); this package replaces that decision.

## Dependencies

- needs: 03 (`TextStyle`, `Merge`, `TextStyleWriter`, `text_style.cpp`)  · blocks: 04
- 04 waits for this package so that `SET_TEXT_STYLES` has its final shape (slot meaning, units) before `RICH_TEXT` builds on it.

## Files

- change: `src/VL.Qt/Styles/Style.cs` (`Text` becomes one `TextStyle` per state), `StyleMerge.cs`, `StyleWriter.cs`, `TextNodes.cs`, `BaseStyle.cs`
- delete: `src/VL.Qt/Styles/TextStylePart.cs`
- change: `src/VL.Qt/Text/TextStyle.cs` (pin name, see below), `TextStyleWriter.cs` (slot = state index for widgets)
- change: `src/VL.Qt.Native/protocol.h` + `src/VL.Qt/Wire/Protocol.cs` (drop `StyleField.TextColor`, `FontFamily`, `FontSize`, `FontWeight` from `SET_STYLE`), `docs/contributing/protocol.md`
- change: `src/VL.Qt.Native/style/vl_style.h`, `vl_style.cpp`, `src/VL.Qt.Native/style/VLQt/*.qml` (`VlStyle` builds one font per state with `text_style.cpp`; the controls bind it)
- change: `tools/vl-patch-mapping.txt`, `help/Qt/HowTo Style a Widget.vl` (migrated by `tools/vl-patch-migrate.py`, label `manual-check`)
- change: `src/VL.Qt.Tests/Api/node-api.txt`, the release note of the next release under `docs/releases/`
- change: `docs/styles.md`, `docs/design/styles.md`, `docs/topics/rich-text.md`

## Interfaces

- **Model:** `Style.Text` is one `TextStyle` per state (`StateValues<TextStyle>`) and replaces `TextStylePart`. States are merged field by field through `TextStyle.Merge` (rule S1 of the style merge stays: set fields of the stronger style win; the state fallback stays).
- **Wire:** the text part of a widget goes as `SET_TEXT_STYLES`, slot = state index. Sizes are in DIP; widget slots get no unit conversion. `StyleField.TextColor`, `FontFamily`, `FontSize`, `FontWeight` leave `SET_STYLE` and `protocol.h`; the drift test follows. The slot meaning depends on the element: `TEXT` and `RICH_TEXT` use slot 0 for the `Style` pin and 1.. for roles (03, 05); a widget uses the slots 0..n for its states.
- **QtNative:** `VlStyle` builds one `QFont` and color per state with `text_style.cpp`; the `VLQt/*.qml` controls bind them. Axes, features, italic, letter spacing, underline and strikeout reach widgets with no QML change beyond the binding.
- **Nodes** (shipped in 0.10.0, so the change goes through the mapping): `SetText` gets the pins `Style` (`TextStyle`) and `States`; the single setters of `Qt.Style.Text` (`SetColor`, `SetFontFamily`, `SetFontSize`, `SetFontWeight`) are removed; the reader `Text` returns a `TextStyle` for one state; `SetColors` writes the text color into the `TextStyle`.
- **Pin name:** the name of `TextStyle` wins: `Weight`. `FontWeight` maps to it (`tools/vl-patch-mapping.txt`). Unset stays inherited.
- **Migration:** old patches are migrated through `tools/vl-patch-mapping.txt` and `tools/vl-patch-migrate.py`, never by hand in a `.vl`; a removed single setter is replaced by `SetText` with a `TextStyle` of one field.

## Effects on later packages

- **05:** the role style of `TextStyleSheet` can later go to widgets as well, since widgets already take a `TextStyle`; not part of this plan.
- **06:** the slot writer of 03 gets a second user. Its single-slot change path (a changed value sends one slot) must not assume that the target is a text element: the writer takes the element id and the slot only.

## Acceptance

- [ ] `TextStylePart` is gone; `Style.Text` holds one `TextStyle` per state
- [ ] A widget shows an animated `wght` and an OpenType feature set through `SetText` (`manual-check`)
- [ ] Existing widget styles look as before (reference images of the SmokeTest unchanged)
- [ ] `SET_STYLE` and `protocol.h` carry no text fields; the drift tests pass
- [ ] A patch saved with 0.10.x opens migrated; mapping rows and `tools/test-vl-patch-migrate.py` cover the removed setters and `FontWeight`
- [ ] Snapshot regenerated; the release note names the removed nodes and the pin rename
- [ ] `docs/styles.md`, `docs/design/styles.md`, `docs/topics/rich-text.md` describe one text style type

## Task cut

1. C# model: `Style.Text` as `StateValues<TextStyle>`, merge, drop `TextStylePart`, unit tests (Sonnet) – files: `Styles/*.cs`, `Text/TextStyle.cs`, `src/VL.Qt.Tests`.
2. Wire: `SET_TEXT_STYLES` for widget slots, remove the four fields from `SET_STYLE`, C# mirror, protocol doc (Opus) – files: `StyleWriter.cs`, `TextStyleWriter.cs`, `protocol.h`, `Protocol.cs`.
3. QtNative: `VlStyle` and the QML controls (Opus) – files: `style/vl_style.*`, `style/VLQt/*.qml`, `elements/text_style.cpp`.
4. Nodes and migration: `SetText`, removed setters, reader, `SetColors`, mapping rows, migrated help patch, snapshot, release note (Sonnet, `vvvv-fileformat` + `vvvv-pad-layout` for the patch) – files: `Styles/TextNodes.cs`, `tools/vl-patch-mapping.txt`, `help/Qt/HowTo Style a Widget.vl`, `node-api.txt`, `docs/releases/`.
5. Docs (Sonnet) – files: `docs/styles.md`, `docs/design/styles.md`, `docs/topics/rich-text.md`.

## Verification

Gate of `AGENTS.md` (see overview). Unit tests for the merge per state and the writer (slot = state index, no unit conversion); SmokeTest readback of the font of a widget per state; `tools/test-vl-patch-migrate.py`; a person checks the migrated help patch (`manual-check`).
