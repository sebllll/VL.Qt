# Animated variable-font axes with Qt's text (research, 2026-11-28)

Question of package 01 of the [rich-text plan](../plans/rich-text/00_overview.md) (issue #454): does engine level 1 of [rich-text.md](../topics/rich-text.md) (Qt's text, a font instance per quantized axis value, relayout per step) animate an axis on a large block fast enough, or are levels 2 and 3 needed? The numbers, the verdict and the quantization default are here; the verdict and the default were decided in the review of task 3 (2026-11-28) and hold for arm64 until x64 is measured.

## Sources

- Machine: Windows 11 arm64, Snapdragon X Plus (8 cores), 16 GB, Qualcomm Adreno X1-45 (driver 31.0.152.0), Qt 6.12.0, Direct3D 11, RelWithDebInfo build, 2026-11-28. The notebook carried a **background load of about 50-70 %** during the runs (measured before, between and after: 71 %, 49 %, 51 %). **x64: open - to be measured on the x64 workstation.**
- Bench: [src/VL.Qt.Native/bench/](../../src/VL.Qt.Native/bench/README.md) (`vlqt-axis-bench`, standalone, not part of `vlqt.dll`). Switches, columns and build are in its README.
- Raw data: [rich-text-axes-data/](rich-text-axes-data/) (five CSV files: matrix, coldwarm, static, scaling, repeat; one row per run, columns as in the bench README). The runs below were started from a driver script that is not kept; each row lists its switches in the "Rerun" section.
- Font: Roboto Flex (SIL OFL 1.1, from `ofl/robotoflex` of `google/fonts`), axis `wght` 100..1000.

## Method

A `QQuickItem` owns a `QTextDocument` of 2,000 words in 20 paragraphs (12,932 glyphs, 22 px, 1280 px wide) and draws it with `QSGTextNode::addTextDocument`, the path package 06 will use. Qt's `basic` render loop, the real GPU (the bench refuses a software rasterizer), swap interval 0 so that the frame time is work and not the display, a window outside the desktop.

`wght` follows a triangle wave (frame based: a fixed number of frames per sweep, so runs stay comparable at any frame rate). The value is quantized; a new font instance is applied to the document (`QTextCharFormat::setFontVariableAxes` on the range, then a forced layout) **only when the quantized value changes**; then the text node is cleared and the document added again. Mode A animates the whole document, mode B 1 of the 20 paragraphs. Render types: `QtRendering` (distance field, called Distance below) and `CurveRendering` (Curve). Quantization 1, 5, 25 units.

Per frame the bench records: **layout** (apply + force layout), **node** (`clear` + `addTextDocument`), **render** (`beforeRendering` to `afterRendering`: command recording and glyph cache upload, not the GPU execution), **frame** (`frameSwapped` to `frameSwapped`). Layout and node are counted over the frames that changed the axis only; render and frame over all frames. A frame that changes the axis is **cold** when the quantized value is new in this run (a new font instance), **recurring** when the value was used before (the instance is in Qt's caches); a triangle sweep revisits values on its way back, and the cold/recurring runs below use a sweep whose step equals the quantization, so every value is visited again on the way down.

## Glyph cache proxy and its limits

The distance-field glyph cache and the curve glyph atlas are not reachable without private Quick headers that this Qt install does not ship. Two proxies stand in:

- `font_engines`: font engines in Qt's `QFontCache` of the GUI/render thread (private `qfont_p.h`). It was **2 per distinct instance** in every run (74 for 37 instances, 348 for 174) and never evicted within 30 s, so it counts instances, not glyphs.
- Private bytes of the process, at the start, after the first frame and at the end. They contain the document, the nodes, the glyph caches **and driver memory**, so they are an upper bound for the glyph cache and cannot tell the atlas from node geometry. On this integrated GPU the texture memory is system memory and is in the number too.

Not measured: GPU execution time (the render time is CPU side), the size of the atlas textures, behaviour over minutes (growth was only watched within one run, 30 s to 5 min).

## Results (arm64)

### The matrix as specified (30 s, whole sweep of 240 frames, two runs)

Medians and p99 over **all** frames; two runs, shown as `run 1 / run 2`. With quantization 25 and 240 frames per sweep the axis changes only every 3rd-4th frame, so the median is mostly unchanged frames; read the cold/recurring table below for the cost of a changing frame. Layout and node: median over the changing frames.

| Render | Mode | Quant | Frame median (ms) | Frame p99 (ms) | Layout (ms) | Node (ms) | Changing frames | x64 |
|---|---|---|---|---|---|---|---|---|
| Distance | whole | 1 | 31.5 / 25.4 | 57.3 / 49.5 | 11.3 / 8.3 | 11.7 / 8.6 | 920 / 1131 | open |
| Distance | whole | 5 | 27.2 / 29.6 | 42.0 / 54.0 | 9.4 / 10.6 | 9.7 / 11.0 | 1066 / 994 | open |
| Distance | whole | 25 | 6.3 / 6.2 | 41.0 / 45.9 | 8.8 / 9.3 | 9.4 / 10.2 | 711 / 695 | open |
| Distance | span | 1 | 10.1 / 9.9 | 20.7 / 16.1 | 0.6 / 0.5 | 1.8 / 1.7 | 2778 / 2914 | open |
| Distance | span | 5 | 9.9 / 10.9 | 23.9 / 27.3 | 0.6 / 0.7 | 1.8 / 1.9 | 2713 / 2463 | open |
| Distance | span | 25 | 5.9 / 6.1 | 19.9 / 19.9 | 0.6 / 0.6 | 2.2 / 2.1 | 1230 / 1191 | open |
| Curve | whole | 1 | 549.7 / 518.2 | 719.5 / 865.4 | 14.1 / 13.3 | 24.1 / 25.3 | 55 / 55 | open |
| Curve | whole | 5 | 514.6 / 553.9 | 685.4 / 747.2 | 13.7 / 14.3 | 21.7 / 22.3 | 57 / 55 | open |
| Curve | whole | 25 | 16.5 / 16.6 | 771.4 / 631.3 | 11.0 / 12.0 | 20.1 / 22.5 | 60 / 57 | open |
| Curve | span | 1 | 409.4 / 470.4 | 508.7 / 608.8 | 2.8 / 3.0 | 9.8 / 12.1 | 72 / 64 | open |
| Curve | span | 5 | 493.8 / 489.2 | 862.3 / 814.7 | 3.2 / 3.3 | 11.8 / 12.8 | 58 / 57 | open |
| Curve | span | 25 | 16.4 / 17.7 | 953.8 / 1165.1 | 2.0 / 2.7 | 12.3 / 13.5 | 58 / 42 | open |

The two runs agree within about 20 % for Distance and 10 % for Curve; p99 of Curve varies more (one 6.1 s stall in the first cold/recurring run of Curve whole q=5 did not repeat, see below).

### Cold vs recurring values

Frames that changed the axis, median (ms) (the two Curve rows q=25 span and q=5 whole are the repeats of two suspicious first runs, see below); sweep with step = quantization (range 100..1000 for q=25, 100..400 for q=5, 100..200 for q=1; 30 s Distance, 150-300 s Curve). `n` is the number of frames.

| Render | Mode | Quant | Cold frame | Cold render | Cold n | Recurring frame | Recurring p99 | Recurring render | Recurring n | x64 |
|---|---|---|---|---|---|---|---|---|---|---|
| Distance | whole | 25 | 36.8 | 3.1 | 37 | 28.6 | 43.5 | 1.9 | 990 | open |
| Distance | whole | 5 | 30.7 | 2.4 | 61 | 24.8 | 35.4 | 1.5 | 1099 | open |
| Distance | whole | 1 | 39.4 | 3.3 | 101 | 28.4 | 61.3 | 1.9 | 845 | open |
| Distance | span | 25 | 15.7 | 2.9 | 37 | 10.7 | 19.5 | 1.9 | 2617 | open |
| Distance | span | 5 | 16.5 | 3.2 | 61 | 10.3 | 15.3 | 2.0 | 2717 | open |
| Distance | span | 1 | 20.3 | 3.9 | 101 | 14.1 | 22.9 | 3.2 | 1921 | open |
| Curve | whole | 25 | 527 | 404 | 37 | 479 | 823 | 395 | 260 | open |
| Curve | whole | 5 | 516 | 416 | 61 | 497 | 556 | 412 | 302 | open |
| Curve | whole | 1 | 488 | 386 | 101 | 468 | 603 | 389 | 550 | open |
| Curve | span | 25 | 507 | 417 | 37 | 488 | 599 | 424 | 268 | open |
| Curve | span | 5 | 497 | 391 | 61 | 489 | 817 | 408 | 292 | open |
| Curve | span | 1 | 492 | 422 | 101 | 481 | 539 | 415 | 519 | open |

Distance: a cold step (new instance) costs about 5-10 ms more than a recurring one (glyph cache fill: render 2.4-3.9 vs 1.5-3.2 ms, node and layout slightly higher). Curve: **cold and recurring are the same, about 400-500 ms**; all Curve rows stay in a 470-520 ms band. Two first runs were off and were repeated once: Curve span q=25 (cold frames 1023 ms, recurring 482 ms, 138 frames) and Curve whole q=5 (recurring 611 ms median with one 6.1 s stall, 132 frames); the repeats gave 507 / 488 ms and 516 / 497 ms (max 611 and 571 ms), so both were disturbed by the background load and are not used.

### Is the 450 ms of Curve real? Yes, and it is not a cache miss

- It is **steady state**: recurring values cost as much as cold ones (table above), so a coarser quantization does **not** make a changing Curve frame cheaper; it only makes fewer frames change (q=25 changes a frame in 3 to 4, q=1 in every one).
- It is **in the render phase** (`beforeRendering` to `afterRendering`, 390-420 ms), not in layout (11-14 ms) or the node build (20-25 ms).
- It grows **linearly with the glyph count of the node that is rebuilt**, not with the font instance. Curve, animated whole document, q=25, one frame that changes the axis (frame, includes about 6 ms of loop floor):

  | Words | Glyphs | Frame median (ms) | Render median (ms) |
  |---|---|---|---|
  | 100 | 647 | 22.8 | 13.3 |
  | 200 | 1,292 | 46.7 | 32.7 |
  | 500 | 3,232 | 118.7 | 97.7 |
  | 2,000 | 12,932 | 479 | 395 |

  That is about 26-35 us per glyph and rebuild.
- A **static** Curve document is cheap after its first frame: 6.0 ms median at 100 to 2,000 words (the same 6 ms as Distance and as the loop floor of an unchanged frame). The first frame costs 81 / 104 / 197 / 331 / 564 ms for 647 / 1,292 / 3,232 / 6,467 / 12,932 glyphs (Distance: 52-65 ms for all sizes). That is the same order as one changed frame, which is why the cost looks like "building the Curve geometry of all glyph occurrences of a node once", paid again on each `clear()` + `addTextDocument`.
- The **1 GB** is the memory of that node, not a leak and not per instance: private bytes after the first frame of a static document are 90 / 124 / 248 / 438 / 818 MB for the five sizes (about 60 KB per glyph occurrence, after 30 MB at the start), falling to 653 MB after a few seconds; with animation the process sits at 1.0-1.2 GB at the end of every Curve run, independent of the number of instances (37 to 101) and of the mode (the span mode rebuilds the whole node too, since `addTextDocument` takes the whole document).
- Why Qt's Curve node costs this much per glyph occurrence is **not established** here (no profile taken); the measurement only shows that the cost follows the rebuilt glyph count and is independent of the font instance cache. Not a fix attempt either: Qt is not changed.

Consequence for 06: see the verdict below.

### Distance: glyph count at 60 fps

Distance, animated whole document, every frame changes the axis (q=5 over 100..400 / q=25 over 100..1000, sweeps with step = quantization), frame median over the changing frames (ms), p99 in brackets:

| Words | Glyphs | q=5 | q=25 | Layout + node + render (q=5) |
|---|---|---|---|---|
| 100 | 647 | 10.0 (15.4) | 10.0 (15.1) | 1.8 + 1.8 + 0.3 |
| 250 | 1,552 | 14.2 (21.3) | 11.0 (20.4) | 3.3 + 3.4 + 0.6 |
| 500 | 3,232 | 17.0 (29.0) | 16.5 (28.0) | 4.7 + 4.9 + 0.8 |
| 1,000 | 6,467 | 22.9 (45.1) | 22.3 (43.7) | 7.2 + 7.5 + 1.3 |
| 2,000 | 12,932 | 24.8 (35.4) | 28.6 (43.5) | 8.2 + 8.8 + 1.5 |

(The 2,000-word row is from the cold/recurring runs above.) The frame has a floor of about 6 ms on this machine (a static document: 6.0 ms median, 9.5-11 ms p99), so one changing frame costs roughly `6 ms + 2.9 ms per 1,000 glyphs` (layout and node each about half of that). **60 fps (16.7 ms) is met up to about 3,000 glyphs when every frame changes the axis**, with p99 already at 28 ms there. Where only 1 of 20 paragraphs changes (mode B, 12,932 glyphs in the document, 650 animated), a changing frame costs 10-14 ms median (p99 15-23 ms): the layout of the changed paragraph is 0.6 ms and the node build 1.8 ms, because the glyphs of unchanged paragraphs are cache hits. With q=25 on a slow sweep most frames do not change the axis at all and cost the 6 ms floor.

### Memory growth with instances (Distance)

Private bytes at the end of a 30 s run, over the distinct instances reached (matrix runs, 12,932 glyphs, about 30 distinct letters in the text):

| Quant | Distinct instances | Whole (MB) | Span (MB) |
|---|---|---|---|
| 1 | 165-177 | 554-624 | 602-622 |
| 5 | 167-177 | 510-657 | 562-747 |
| 25 | 37 | 163-191 | 224-232 |

About **3-5 MB per distinct instance**, linear, no plateau within these runs; at the 31 MB start. A full sweep at q=1 is 901 instances, a full sweep at q=5 181, at q=25 37. The text here uses few distinct letters; real text with more glyphs fills more of the atlas per instance, so treat the figure as a lower bound. Curve runs do not show it (the node memory of 1 GB hides it).

## Verdict

Reviewed against what 06 does: one `RICH_TEXT` item, char formats per span merged into its `QTextDocument`, the whole document drawn again with `clear()` + `addTextDocument` on each change. The bench does exactly that, so its numbers transfer; the 50-70 % background load inflates p99 more than the median, which makes the limits below conservative.

**Distance (`QtRendering`): level 1 is enough up to about 3,000 animated glyphs per item at 60 fps** (median of the changing frames; p99 stays under 16.7 ms only up to about 650 glyphs). The limit counts the glyphs whose axis changes in a frame, not the document: a 13,000-glyph document with one animated 650-glyph span stays at 10-14 ms, because layout is per paragraph and the node build of unchanged paragraphs is cheap. Above the limit the cost grows linearly (about 2.9 ms per 1,000 animated glyphs), so the frame rate falls gently instead of breaking. Engine levels 2 and 3 are not needed. x64 is open.

**Curve (`CurveRendering`): level 1 is not enough for animated axes** beyond about 300 glyphs per item: every rebuild costs 26-35 us per glyph of the **whole** document, cold or recurring, whatever the quantization (450 ms for 13,000 glyphs). Static Curve text keeps the floor frame time, but its first frame and its memory follow the same rate (about 60 KB per glyph, 650-800 MB for 13,000 glyphs).

What 06 takes from this:

- Render Type stays the patcher's choice; 06 does not switch Curve to Distance by itself (that changes the look). The help of the Render Type pin and the rich-text docs say: *Curve is for static or rarely changing text; for animated axes or text that changes per frame use DistanceField.*
- One node per span (so that only the animated span is rebuilt) is not planned: it would bring Curve down to the span's glyph count, not to frame time, and Distance does not need it.
- The cause of the Curve cost is unknown (no profile); it is Qt's, and a follow-up issue profiles it and reports it to Qt if it is a defect. It likely hits the plain `Text` element with Curve and per-frame text changes too.

## Quantization default for 03/06

**Default: 0.5 % of the axis range** (wght 100..1000: 4.5, i.e. the measured q=5; about 200 instances over the full range of one axis).

- Quantization does not change what a changing frame costs (q=1 and q=5 are equal within noise, Curve is independent of it); it changes how many frames change and how many font instances exist. q=1 gives 5 times the instances for no visible gain at normal speeds (a 1 s sweep moves about 15 wght units per frame anyway).
- The default is relative, not in axis units: Roboto Flex alone has `wght` 100..1000 but `slnt` -10..0 and `wdth` 25..151; an absolute 5 would step `slnt` in 3 values and `wdth` visibly. 0.5 % is the measured point on `wght` and an equal step on every axis. 03 stores it per style; a pin may override it.
- Memory is the limit, not time: each distinct instance kept about 3-5 MB in Distance (a lower bound for real text), with no eviction seen within a run, so a full sweep at the default costs about 0.6-0.9 GB per document. 06 must therefore document the cost and keep the reachable range bounded (animate a sub-range, or a coarser step for large blocks); whether Qt frees old instances when the document no longer references their formats is open below. Several animated axes multiply the instances.

## Open

- x64 workstation: the whole matrix and the cold/recurring runs (all "x64" cells above).
- Profile of the Curve render phase (why 26-35 us per glyph occurrence), if Curve animation matters.
- Growth over minutes, and whether Qt evicts distance-field glyph caches of old instances at higher instance counts.
- A document with realistic glyph variety (more distinct letters, accents) for the memory per instance.
- Whether old instances are freed: the document keeps merged formats (and their fonts) in its format table, which may be why no eviction was seen; 06 should check this before it bounds instances.
- The sweep speed against the visible stepping at the default (visual check, not measured).

## Rerun

Build and switches: [bench README](../../src/VL.Qt.Native/bench/README.md). The runs of this page:

- Matrix: `run-matrix.ps1 -Repeat 2` (30 s each).
- Cold/recurring: `--mode <whole|span> --render <distance|curve> --quant 25 --range 100,1000 --sweep-frames 72`, `--quant 5 --range 100,400 --sweep-frames 120`, `--quant 1 --range 100,200 --sweep-frames 200`; `--duration 30` for Distance, 150 / 180 / 300 for Curve.
- Static reference: `--static --render <distance|curve> --words <100|200|500|1000|2000> --duration 5`.
- Scaling: `--mode whole --words <100|250|500|1000>` with `--render distance --quant 5 --range 100,400 --sweep-frames 120` and `--quant 25 --sweep-frames 72` (15 s), and `--render curve --quant 25 --range 100,1000 --sweep-frames 72 --words <100|200|500>` (60 s).
