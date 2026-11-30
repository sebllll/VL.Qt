# 10 – Profile Qt's Curve text rebuild (Issue #466)

## Goal

Know why a Curve-rendered text node costs about 26–35 µs and ~60 KB per glyph on every rebuild, and whether that is inherent or a defect, before the design note (09) records the limits of `Render Type = Curve`.

## Context

Package 01 ([01_axis-measurement.md](01_axis-measurement.md), result in [docs/research/rich-text-axes.md](../../research/rich-text-axes.md)) found that Curve does not hold 60 fps beyond about 300 animated glyphs: on the arm64 notebook (Adreno X1-45, D3D11) a changed Curve frame costs about 450–520 ms at 2,000 words, cold and warm alike, all in the render phase; Distance costs about 3 ms for the same document. The plain `Text` element with `Render Type = Curve` and changing text probably pays the same. 01 took no profile; this package does. Overview: [00_overview.md](00_overview.md).

## Dependencies

- needs: 04 (the `RICH_TEXT` element exists, so both text elements can be measured)  · blocks: 09
- 09 takes the result into the design note.

## Files

- change: bench in `src/VL.Qt.Native/bench` (a Curve case for `QQuickText` with changing text, one for `RICH_TEXT`; product code stays untouched)
- change: `docs/research/rich-text-axes.md` (result), `docs/text.md` (the Curve warning, only if the numbers change)
- new, only if a defect is found: a minimal reproducer for Qt (C++ file in the bench folder, report text on the research page)

## Method

Profile Qt's Curve path (`QSGCurveGlyphNode`, the curve glyph atlas, `QSGTextNode::addTextDocument` with `CurveRendering`) with the bench on arm64 and x64. Compare static text, changing text and animated axes, on `QQuickText` and `RICH_TEXT`. Find out whether the cost is curve tessellation per glyph occurrence and rebuild (inherent) or something avoidable (no reuse of glyph geometry, repeated atlas work). If it is a defect, report it to Qt with the reproducer; Qt itself is not changed here.

## Interfaces

None for other packages; the research page is the result 09 reads.

## Acceptance

- [x] Profile with the hot path named (function level), on x64; no arm64 profile (decided 2026-11-29: the x64 profile shows the mechanism, which is Qt code independent of the CPU, and the arm64 numbers are in the tables)
- [x] Verdict on the research page: inherent or defect, with numbers per glyph for both text elements (mostly inherent, an avoidable third: [verdict](../../research/rich-text-axes.md#verdict-inherent-cost-with-an-avoidable-third))
- [x] If a defect: reproducer and Qt report linked (QML reproducer and a draft report on the research page, not filed: Sebastian decides); the Curve warning in `docs/text.md` stays, the numbers do not change it

## Task cut

1. Bench cases for both elements (Sonnet) – files: `src/VL.Qt.Native/bench`.
2. Profiling runs on arm64 and x64 (Sonnet; a person starts the profiler where it needs elevation).
3. Verdict, reproducer, research page, `docs/text.md` (Opus).

## Verification

The bench runs headless. On the busy arm64 notebook, numbers are repeated once before they count. `python tools/check-source-rules.py`.
