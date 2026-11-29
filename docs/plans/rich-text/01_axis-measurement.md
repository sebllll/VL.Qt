# 01 – Measure animated variable-font axes with Qt's text (Issue #454)

## Goal

Know whether engine level 1 (Qt's text, font instances cached per quantized axis value) animates axes on a large block fast enough, before 06 builds on it.

## Context

the brainstorm (sections "Open" and "Findings"; now [docs/design/rich-text.md](../../design/rich-text.md)). Engine levels 2 and 3 (fixed layout, GPU interpolation) are only planned if this measurement fails. Overview: [00_overview.md](00_overview.md).

## Dependencies

- needs: –  · informs: 06 (quantization default, glyph limit)
- runs in parallel with 02 and 03

## Files

- new: `src/VL.Qt.SmokeTest/RichTextAxisBench.cs` (or a standalone switch of the SmokeTest, like `QtTexturePerfTest.cs`)
- new: `docs/research/rich-text-axes.md` (result), index entry in `docs/README.md`
- do not touch: product code under `src/VL.Qt/` and `src/VL.Qt.Native/` (a native test hook only if the bench cannot work without it)

## Method

A `QTextDocument` of ~2,000 words in a variable font (e.g. Roboto Flex, license checked), `wght` animated per frame, once on the whole document and once on 1 of 20 spans; quantization 1, 5, 25 units; render types `DistanceField` and `Curve`. Record layout time, glyph cache growth, frame time (median, p99) on arm64 and x64.

## Interfaces

None for other packages; the research page is the result 06 reads.

## Acceptance

- [ ] Research page with a result table per platform, quantization and render type
- [ ] Verdict: "level 1 enough up to N glyphs at 60 fps" or not
- [ ] Recommended quantization default for 03/06

## Task cut

1. Bench harness (Sonnet) – files: SmokeTest bench file.
2. Runs + research page (Sonnet) – files: `docs/research/rich-text-axes.md`.
3. Verdict review (Opus).

## Verification

- The bench runs headless (`dotnet run --project src/VL.Qt.SmokeTest -- <switch>`).
- On the busy arm64 notebook, numbers are repeated once before a FAIL counts.
- `python tools/check-source-rules.py`.
