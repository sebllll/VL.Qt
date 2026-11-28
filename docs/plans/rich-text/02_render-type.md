# 02 – `Render Type` pin on `Text` (Issue #TBD)

## Goal

Choose `DistanceField` (default), `Curve` or `Native` text rendering per `Text` element.

## Context

Qt Quick renders text by default with signed distance fields; `CurveRendering` keeps large text sharp, `NativeRendering` uses the platform's hinting. Overview: [00_overview.md](00_overview.md).

## Dependencies

- needs: –  · blocks: 04 (reuses the property for `RICH_TEXT`)
- runs in parallel with 01 and 03

## Files

- new: `src/VL.Qt/Elements/Enums/TextRenderType.cs`
- change: `src/VL.Qt/Elements/Text.cs`, `src/VL.Qt/Nodes/Elements/TextNode.cs`
- change: `src/VL.Qt.Native/protocol.h` + C# mirror (`VLQT_PROPERTY_RENDER_TYPE`), `src/VL.Qt.Native/elements/type_text.cpp` (`QQuickText::setRenderType`)
- new: `docs/text.md` (user page for text, extended by every later package), index entry in `docs/README.md`
- new: `help/Qt/HowTo Choose a Text Render Type.vl`, line in `help/Help.xml` (topic "Text")

## Interfaces

`enum TextRenderType { DistanceField, Curve, Native }` → `QQuickText::QtRendering / CurveRendering / NativeRendering`. 04 reuses `VLQT_PROPERTY_RENDER_TYPE` for `RICH_TEXT`.

## Acceptance

- [ ] Pin optional, default `DistanceField` (`[DefaultValue(typeof(TextRenderType), nameof(TextRenderType.DistanceField))]`)
- [ ] SmokeTest trace for each value
- [ ] Help patch shows the three side by side at large size (`manual-check`)
- [ ] `docs/text.md` created, node-API snapshot regenerated

## Task cut

1. Protocol + native setter (Sonnet) – files: `protocol.h`, C# mirror, `type_text.cpp`.
2. C# pin, docs, snapshot (Sonnet) – files: enum, `Text.cs`, `TextNode.cs`, `docs/text.md`, `node-api.txt`.
3. Help patch (Sonnet, skills `vvvv-fileformat` + `vvvv-pad-layout`) – files: help patch, `help/Help.xml`.

## Verification

Gate of `AGENTS.md`: `tools/build.ps1 -Test` (protocol drift tests included), `VLQT_UPDATE_SNAPSHOT=1`, `python tools/check-source-rules.py`, `python tools/vl-patch-check.py "help/Qt/HowTo Choose a Text Render Type.vl"`, `tools/vvvvc.ps1 -File` on the patch. A person looks at the help patch in vvvv (`manual-check`).
