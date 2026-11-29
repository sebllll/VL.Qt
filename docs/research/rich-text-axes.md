# Animated variable-font axes with Qt's text (research, 2026-11-28)

Question of package 01 of the [rich-text plan](../plans/rich-text/00_overview.md) (issue #454): does engine level 1 of [the rich-text design note](../design/rich-text.md) (Qt's text, a font instance per quantized axis value, relayout per step) animate an axis on a large block fast enough, or are levels 2 and 3 needed? The numbers, the verdict and the quantization default are here; the verdict and the default were decided in the review of task 3 (2026-11-28) and hold for arm64 until x64 is measured.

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
- This measurement only shows that the cost follows the rebuilt glyph count and is independent of the font instance cache; why Qt's Curve node costs this much per glyph occurrence is answered by the x64 profile of package 10 ([Profile of the Curve render phase](#profile-of-the-curve-render-phase-x64)). Not a fix attempt either: Qt is not changed.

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
- The cost is Qt's and hits the plain `Text` element with Curve and per-frame text changes too (package 10 below measured both elements and profiled the cause on x64); it is mostly inherent to Qt's curve glyph node, with an avoidable third ([verdict of package 10](#verdict-inherent-cost-with-an-avoidable-third)).

## Quantization default for 03/06

**Default: 0.5 % of the axis range** (wght 100..1000: 4.5, i.e. the measured q=5; about 200 instances over the full range of one axis).

- Quantization does not change what a changing frame costs (q=1 and q=5 are equal within noise, Curve is independent of it); it changes how many frames change and how many font instances exist. q=1 gives 5 times the instances for no visible gain at normal speeds (a 1 s sweep moves about 15 wght units per frame anyway).
- The default is relative, not in axis units: Roboto Flex alone has `wght` 100..1000 but `slnt` -10..0 and `wdth` 25..151; an absolute 5 would step `slnt` in 3 values and `wdth` visibly. 0.5 % is the measured point on `wght` and an equal step on every axis. 03 stores it per style; a pin may override it.
- Memory is the limit, not time: each distinct instance kept about 3-5 MB in Distance (a lower bound for real text), with no eviction seen within a run, so a full sweep at the default costs about 0.6-0.9 GB per document. 06 must therefore document the cost and keep the reachable range bounded (animate a sub-range, or a coarser step for large blocks); whether Qt frees old instances when the document no longer references their formats is open below. Several animated axes multiply the instances.

## Open

- x64 workstation: the whole matrix and the cold/recurring runs (all "x64" cells above).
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

## Package 10: Curve per glyph, Text and RICH_TEXT (arm64 and x64, x64 profile)

Tasks 1 and 2 of [10_curve-profiling.md](../plans/rich-text/10_curve-profiling.md) (issue #466): the per-glyph cost of `Render Type = Curve` against Distance for the plain `Text` element and for `RICH_TEXT`, measured with the second bench `vlqt-curve-bench` ([README](../../src/VL.Qt.Native/bench/README.md#vlqt-curve-bench)) on arm64 (task 1) and x64 (task 2), and a CPU profile of the Curve render phase on x64 (task 2). No arm64 profile is taken: the x64 profile shows the mechanism, which is Qt code independent of the CPU, and the arm64 cost is in the tables below (decided 2026-11-29). The numbers say how much; the [profile](#profile-of-the-curve-render-phase-x64) says where the time goes, and the [verdict](#verdict-inherent-cost-with-an-avoidable-third) (task 3) says why. The commands are at the end of this section.

**Sources (arm64).** Same machine and build as above (Windows 11 arm64, Snapdragon X Plus, Adreno X1-45, Direct3D 11, Qt 6.12.0, RelWithDebInfo), run 2026-11-29 on the base of package 04 (the `RICH_TEXT` element exists). x64: [its own section](#x64-task-2). Background load: 58-70 % just before the run, 13-33 % measured after it; every case ran twice (`run 1 / run 2` in a cell), the two runs agree within about 15 % except where noted. Raw data: [rich-text-axes-data/arm64-curve-bench.csv](rich-text-axes-data/arm64-curve-bench.csv) (120 rows, columns in the bench README); rerun: `src/VL.Qt.Native/bench/run-curve.ps1 -Repeat 2`.

**What is measured.** `Text` is a `QQuickText` built as `type_text.cpp` builds it; `RICH_TEXT` is the product's `RichTextItem` (`rich_text_item.cpp`, compiled in unchanged; Html is its default format, plain shown too). Wrapped at 1280 px, 22 px Roboto Flex, exactly N non-space glyphs (N = 100, 300, 1,000, 2,000; 01 had 12,932). Per case: the first frame, 60 unchanged frames (the **floor**, about 6 ms of loop), then 240 changing frames: **text** (a new text of N glyphs per frame: `setText`), **axis** (a new `wght` per frame, 100..400 in steps of 5: `QQuickText::setFont` / `RichTextItem::setPinFont`), or none (static). **Warm** = second half of the run (axis: every value seen before, instance cached; text: second cycle), **cold** = first frames (axis: the upward sweep, a font instance per frame). us/glyph = (frame median - floor) / N. Polish+loop, Node and Render are medians of the warm frames: end of the setters to `beforeSynchronizing` (layout; 5-6 ms of it is the loop itself), `updatePaintNode`, `beforeRendering` to `afterRendering`. Growth = private bytes at the end minus before the changing frames (MB).

### Summary, arm64 (warm us/glyph at 2,000 glyphs, run 1 / run 2)

| | Text, Distance | Text, Curve | RICH_TEXT (Html), Distance | RICH_TEXT (Html), Curve |
|---|---|---|---|---|
| Text changes every frame | 1.1 / 1.1 | 32.8 / 31.3 | 5.3 / 3.9 | 35.5 / 37.8 |
| Axis changes every frame | 1.1 / 0.8 | 33.0 / 31.9 | 5.0 / 3.7 | 31.2 / 38.1 |
| Static: memory after the first frame (KB/glyph) | 2.3 / 1.3 | 57.7 / 57.7 | 1.7 / 1.7 | 57.7 / 57.6 |
| Static: first frame (us/glyph) | 17 / 23 | 66 / 94 | 56 / 36 | 96 / 94 |

What the numbers say (observations, not causes):

- **Curve costs 31-38 us per glyph and rebuild in every combination at 1,000 and 2,000 glyphs** (one noisy run 59, see below): Text and RICH_TEXT, text change and axis change, Html and plain. It is the rate 01 found at 12,932 glyphs (26-35 us), so the cost is linear in the glyphs of the node from 1,000 to 13,000. The plain `Text` with changing text pays it too, and `RICH_TEXT` adds nothing to it: whatever costs this sits in Qt's Curve node, not in the rich-text item.
- **It is the render phase.** At 2,000 glyphs Curve spends 55-60 ms of its 68-82 ms frame between `beforeRendering` and `afterRendering` (28-30 us/glyph); polish (layout) adds about 2 ms above the loop floor for Text and about 7 ms for RICH_TEXT, `updatePaintNode` 2-4 ms. Distance spends 0.4-0.5 ms in the render phase at the same size: its frame is the loop floor (5.5 ms) plus layout.
- **Memory follows the same rate**: a static Curve text holds about **57 KB per glyph** after its first frame (two runs, all four glyph counts agree within 3 %), Distance 1-4 KB per glyph above 1,000 glyphs (its atlas fills once; at 100 glyphs the figure is dominated by that fixed part). Changing the Curve text for 240 frames raised the private bytes by about one node's worth (94 / 119 MB at 2,000 glyphs, 40 MB at 1,000), not by one node per frame; whether it plateaus beyond 240 frames is not measured.
- **Curve holds 60 fps (16.7 ms) only up to about 300 glyphs**: 9-14 ms at 300, 36-44 ms at 1,000 (one run 65), 68-82 ms at 2,000. Distance holds it at 2,000 glyphs for `Text` (7.8-8.1 ms) and for `RICH_TEXT` (13.4-16.8 ms, p99 up to 33 ms).
- **RICH_TEXT costs more than Text with Distance**: 4-5 us/glyph against about 1 (2,000 glyphs, text or axis changing), polish+loop 11-13 ms against 5-8 ms: it lays the whole document out again on every change (Html or plain alike). Not a Curve question; relevant for 09.
- **A cold axis step costs a fixed 7-9 ms more than a recurring one at every glyph count** (Distance, Text: cold 12-15 ms from 100 to 2,000 glyphs, warm 6-8 ms): the font instance and its glyph cache. With Curve the difference is a few ms at 100 glyphs and gone at 2,000. Memory of the sweep: 59-64 MB for 60 instances with Curve (about 1 MB per instance), 100-260 MB with Distance (2-4 MB per instance, as in 01).
- Noise: Curve `RICH_TEXT` axis at 1,000 glyphs differs between the runs (64.5 / 43.2 ms, p99 211 / 89 ms), and so does the static `Text` Curve first frame at 1,000 glyphs (231 / 92 ms); both look like load disturbance. The medians of the other rows are stable.

### Tables, arm64 (all rows, `run 1 / run 2`)

#### Changing frames (every frame changes the text or the axis; warm = second half of the run, cold = first frames: new axis values / the first cycle of texts)

| Element | Render | Change | Glyphs | Warm frame median (ms) | Warm p99 (ms) | Floor (ms) | Warm us/glyph | Cold frame median (ms) | Cold us/glyph | Polish+loop (ms) | Node (ms) | Render (ms) | Growth (MB) |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| RICH_TEXT (Html) | Curve | axis | 100 | 8.9 / 7.3 | 13.0 / 8.9 | 6.1 / 5.9 | 27.4 / 13.8 | 19.3 / 13.7 | 131.5 / 78.1 | 6.1 / 5.8 | 0.26 / 0.14 | 1.9 / 0.9 | 59 / 59 |
| RICH_TEXT (Html) | Curve | axis | 300 | 13.8 / 13.5 | 19.3 / 19.0 | 6.2 / 6.1 | 25.6 / 24.5 | 17.2 / 16.9 | 37.0 / 35.9 | 7.2 / 7.1 | 0.60 / 0.53 | 4.6 / 4.2 | 64 / 64 |
| RICH_TEXT (Html) | Curve | axis | 1000 | 64.5 / 43.2 | 210.8 / 88.8 | 5.8 / 6.1 | 58.7 / 37.1 | 94.7 / 48.8 | 88.8 / 42.7 | 9.0 / 10.0 | 2.51 / 2.83 | 41.8 / 28.4 | 118 / 153 |
| RICH_TEXT (Html) | Curve | axis | 2000 | 68.3 / 82.0 | 88.6 / 123.0 | 5.9 / 5.8 | 31.2 / 38.1 | 84.8 / 82.2 | 39.5 / 38.2 | 11.8 / 13.4 | 3.57 / 4.70 | 50.2 / 59.2 | 305 / 128 |
| RICH_TEXT (Html) | Distance | axis | 100 | 7.1 / 6.4 | 10.7 / 8.5 | 6.0 / 5.8 | 11.0 / 5.7 | 13.3 / 12.1 | 72.9 / 63.2 | 6.0 / 5.8 | 0.28 / 0.15 | 0.1 / 0.1 | 187 / 153 |
| RICH_TEXT (Html) | Distance | axis | 300 | 9.5 / 7.3 | 12.1 / 8.8 | 6.2 / 6.1 | 11.1 / 4.3 | 16.5 / 13.3 | 34.5 / 24.3 | 7.6 / 6.3 | 0.77 / 0.36 | 0.2 / 0.1 | 139 / 104 |
| RICH_TEXT (Html) | Distance | axis | 1000 | 14.3 / 9.6 | 19.0 / 11.1 | 6.2 / 5.8 | 8.1 / 3.9 | 16.9 / 15.2 | 10.8 / 9.4 | 11.6 / 8.0 | 1.75 / 1.00 | 0.4 / 0.2 | 162 / 177 |
| RICH_TEXT (Html) | Distance | axis | 2000 | 16.0 / 13.4 | 29.7 / 15.6 | 6.1 / 5.9 | 5.0 / 3.7 | 20.0 / 20.7 | 6.9 / 7.4 | 12.4 / 10.7 | 2.31 / 1.97 | 0.5 / 0.4 | 183 / 259 |
| RICH_TEXT (Html) | Curve | text | 100 | 9.6 / 7.5 | 13.3 / 9.1 | 6.2 / 5.9 | 33.7 / 15.3 | 7.8 / 7.8 | 15.7 / 18.9 | 6.4 / 5.9 | 0.27 / 0.14 | 2.0 / 0.9 | 4 / 4 |
| RICH_TEXT (Html) | Curve | text | 300 | 12.1 / 11.0 | 18.7 / 19.5 | 6.1 / 6.0 | 19.8 / 16.5 | 12.1 / 13.1 | 19.9 / 23.8 | 6.8 / 6.6 | 0.38 / 0.35 | 3.5 / 3.1 | 10 / 6 |
| RICH_TEXT (Html) | Curve | text | 1000 | 40.9 / 43.5 | 94.7 / 70.2 | 5.9 / 6.1 | 34.9 / 37.4 | 45.1 / 46.3 | 39.1 / 40.2 | 10.0 / 10.2 | 2.87 / 2.91 | 26.0 / 27.9 | 40 / 40 |
| RICH_TEXT (Html) | Curve | text | 2000 | 76.8 / 81.5 | 139.5 / 101.7 | 5.9 / 5.9 | 35.5 / 37.8 | 77.1 / 77.4 | 35.6 / 35.8 | 12.6 / 13.2 | 3.74 / 4.58 | 57.8 / 60.3 | 94 / 119 |
| RICH_TEXT (Html) | Distance | text | 100 | 7.3 / 6.5 | 11.9 / 7.5 | 6.1 / 5.9 | 11.8 / 5.6 | 9.0 / 6.5 | 29.3 / 5.9 | 6.1 / 5.9 | 0.30 / 0.13 | 0.1 / 0.1 | -3 / -3 |
| RICH_TEXT (Html) | Distance | text | 300 | 8.7 / 7.0 | 13.0 / 9.9 | 6.0 / 5.8 | 9.0 / 3.8 | 10.5 / 7.0 | 15.2 / 3.9 | 7.1 / 6.2 | 0.59 / 0.24 | 0.2 / 0.1 | -3 / -3 |
| RICH_TEXT (Html) | Distance | text | 1000 | 12.2 / 10.0 | 20.1 / 13.0 | 6.1 / 5.8 | 6.2 / 4.2 | 10.8 / 9.9 | 4.7 / 4.1 | 9.8 / 8.2 | 1.42 / 1.03 | 0.3 / 0.2 | -3 / -3 |
| RICH_TEXT (Html) | Distance | text | 2000 | 16.8 / 13.8 | 33.0 / 16.4 | 6.2 / 6.0 | 5.3 / 3.9 | 14.5 / 14.0 | 4.1 / 4.0 | 13.4 / 11.0 | 2.35 / 1.95 | 0.5 / 0.4 | -2 / -2 |
| RICH_TEXT (plain) | Curve | text | 100 | 8.6 / 7.4 | 13.8 / 9.5 | 6.1 / 5.9 | 24.9 / 15.3 | 11.3 / 8.1 | 51.7 / 22.3 | 6.1 / 5.8 | 0.23 / 0.15 | 1.7 / 0.9 | 4 / 4 |
| RICH_TEXT (plain) | Curve | text | 300 | 11.0 / 12.0 | 17.7 / 21.5 | 6.0 / 6.2 | 16.6 / 19.6 | 16.1 / 17.0 | 33.8 / 36.0 | 6.6 / 6.7 | 0.35 / 0.45 | 3.0 / 3.9 | 9 / 6 |
| RICH_TEXT (plain) | Curve | text | 1000 | 41.2 / 43.2 | 159.5 / 55.0 | 6.0 / 5.9 | 35.2 / 37.3 | 47.0 / 47.0 | 41.0 / 41.0 | 9.6 / 10.5 | 2.66 / 2.92 | 26.7 / 27.9 | 40 / 40 |
| RICH_TEXT (plain) | Curve | text | 2000 | 68.8 / 75.8 | 91.5 / 92.8 | 6.0 / 6.3 | 31.4 / 34.8 | 86.2 / 74.9 | 40.1 / 34.3 | 12.0 / 12.7 | 3.42 / 3.80 | 51.0 / 56.1 | 118 / 89 |
| RICH_TEXT (plain) | Distance | text | 100 | 7.2 / 6.4 | 10.9 / 7.5 | 6.0 / 6.0 | 11.1 / 4.1 | 8.3 / 6.7 | 22.2 / 7.0 | 6.2 / 5.8 | 0.28 / 0.15 | 0.1 / 0.1 | -3 / -3 |
| RICH_TEXT (plain) | Distance | text | 300 | 8.5 / 7.3 | 13.3 / 10.7 | 6.2 / 5.9 | 7.7 / 4.5 | 10.0 / 7.5 | 12.4 / 5.3 | 7.2 / 6.3 | 0.58 / 0.33 | 0.2 / 0.1 | -3 / -3 |
| RICH_TEXT (plain) | Distance | text | 1000 | 11.7 / 9.8 | 18.9 / 11.9 | 5.9 / 5.8 | 5.9 / 4.0 | 9.9 / 9.9 | 4.0 / 4.1 | 9.5 / 8.2 | 1.35 / 1.01 | 0.3 / 0.2 | -3 / -3 |
| RICH_TEXT (plain) | Distance | text | 2000 | 16.8 / 13.5 | 30.2 / 16.0 | 6.1 / 6.0 | 5.4 / 3.8 | 22.7 / 13.6 | 8.3 / 3.8 | 13.2 / 10.7 | 2.31 / 1.95 | 0.5 / 0.4 | -2 / -3 |
| Text | Curve | axis | 100 | 8.2 / 7.1 | 11.8 / 9.2 | 6.0 / 6.0 | 22.3 / 11.2 | 13.2 / 12.2 | 72.8 / 62.2 | 5.1 / 5.4 | 0.07 / 0.06 | 2.0 / 0.9 | 59 / 59 |
| Text | Curve | axis | 300 | 9.6 / 9.3 | 14.8 / 12.1 | 5.9 / 5.8 | 12.2 / 11.7 | 14.7 / 15.5 | 29.3 / 32.3 | 5.2 / 5.5 | 0.09 / 0.07 | 2.9 / 2.7 | 64 / 64 |
| Text | Curve | axis | 1000 | 38.2 / 36.4 | 71.1 / 44.7 | 5.8 / 5.9 | 32.4 / 30.5 | 47.7 / 43.7 | 41.9 / 37.8 | 7.0 / 6.6 | 1.90 / 1.52 | 26.2 / 26.0 | 164 / 164 |
| Text | Curve | axis | 2000 | 72.0 / 69.7 | 126.0 / 224.6 | 6.1 / 5.8 | 33.0 / 31.9 | 81.4 / 76.3 | 37.7 / 35.2 | 7.1 / 7.3 | 2.27 / 2.30 | 57.3 / 55.4 | 282 / 304 |
| Text | Distance | axis | 100 | 6.2 / 6.2 | 10.7 / 7.2 | 5.8 / 6.0 | 4.4 / 2.2 | 14.7 / 11.5 | 89.5 / 55.7 | 5.2 / 5.6 | 0.09 / 0.06 | 0.1 / 0.1 | 147 / 148 |
| Text | Distance | axis | 300 | 6.9 / 6.3 | 12.6 / 7.6 | 5.8 / 5.8 | 3.7 / 1.7 | 15.7 / 12.1 | 33.0 / 21.3 | 5.3 / 5.5 | 0.15 / 0.09 | 0.2 / 0.1 | 117 / 177 |
| Text | Distance | axis | 1000 | 7.0 / 6.9 | 9.2 / 8.5 | 5.7 / 5.8 | 1.3 / 1.1 | 12.0 / 13.0 | 6.3 / 7.2 | 5.2 / 5.4 | 0.20 / 0.18 | 0.2 / 0.2 | 115 / 221 |
| Text | Distance | axis | 2000 | 7.8 / 7.6 | 9.6 / 8.6 | 5.6 / 5.9 | 1.1 / 0.8 | 12.6 / 13.6 | 3.5 / 3.9 | 5.3 / 5.5 | 0.31 / 0.26 | 0.4 / 0.3 | 177 / 166 |
| Text | Curve | text | 100 | 6.8 / 7.0 | 8.5 / 8.4 | 5.6 / 5.6 | 12.1 / 13.6 | 7.0 / 6.9 | 14.7 / 12.7 | 5.3 / 5.3 | 0.05 / 0.05 | 0.9 / 0.9 | 4 / 4 |
| Text | Curve | text | 300 | 9.1 / 9.4 | 10.5 / 12.0 | 5.7 / 5.9 | 11.4 / 11.8 | 9.3 / 9.4 | 12.0 / 11.8 | 5.3 / 5.5 | 0.07 / 0.08 | 2.5 / 2.7 | 9 / 9 |
| Text | Curve | text | 1000 | 38.9 / 36.5 | 64.9 / 51.3 | 5.8 / 5.8 | 33.1 / 30.6 | 43.3 / 41.1 | 37.5 / 35.3 | 6.8 / 6.5 | 1.93 / 1.55 | 27.1 / 25.3 | 40 / 40 |
| Text | Curve | text | 2000 | 71.8 / 68.5 | 123.3 / 90.5 | 6.1 / 5.9 | 32.8 / 31.3 | 83.1 / 70.3 | 38.5 / 32.2 | 7.4 / 7.4 | 2.26 / 2.30 | 57.1 / 54.8 | 114 / 119 |
| Text | Distance | text | 100 | 6.4 / 6.2 | 9.8 / 7.6 | 5.7 / 6.1 | 7.2 / 1.5 | 6.9 / 6.5 | 11.9 / 4.7 | 5.2 / 5.6 | 0.09 / 0.07 | 0.1 / 0.1 | -4 / -3 |
| Text | Distance | text | 300 | 6.6 / 6.4 | 12.3 / 7.5 | 5.7 / 5.9 | 3.1 / 1.6 | 7.3 / 6.6 | 5.3 / 2.3 | 5.2 / 5.5 | 0.15 / 0.10 | 0.2 / 0.1 | -3 / -3 |
| Text | Distance | text | 1000 | 7.1 / 7.0 | 11.6 / 8.5 | 5.8 / 6.0 | 1.2 / 0.9 | 8.9 / 7.7 | 3.1 / 1.7 | 5.2 / 5.5 | 0.21 / 0.17 | 0.2 / 0.2 | -3 / -3 |
| Text | Distance | text | 2000 | 7.8 / 8.1 | 10.8 / 9.4 | 5.7 / 5.9 | 1.1 / 1.1 | 8.2 / 8.0 | 1.3 / 1.0 | 5.2 / 5.5 | 0.29 / 0.29 | 0.4 / 0.3 | -2 / -3 |

#### Static text (nothing changes after the first frame)

| Element | Render | Glyphs | First frame (ms) | First frame us/glyph | Memory after first frame, above the 10-glyph window (KB/glyph) | Floor frame (ms) |
|---|---|---|---|---|---|---|
| RICH_TEXT (Html) | Curve | 100 | 101 / 116 | 951 / 1098 | 59.6 / 57.6 | 5.9 / 5.9 |
| RICH_TEXT (Html) | Curve | 300 | 118 / 109 | 373 / 343 | 56.8 / 55.9 | 6.1 / 5.8 |
| RICH_TEXT (Html) | Curve | 1000 | 157 / 152 | 150 / 146 | 57.4 / 57.3 | 6.2 / 6.1 |
| RICH_TEXT (Html) | Curve | 2000 | 198 / 194 | 96 / 94 | 57.7 / 57.6 | 5.9 / 5.9 |
| RICH_TEXT (Html) | Distance | 100 | 97 / 121 | 910 / 1150 | 26.5 / 18.0 | 6.4 / 5.8 |
| RICH_TEXT (Html) | Distance | 300 | 92 / 93 | 286 / 290 | 10.3 / 13.0 | 6.2 / 5.9 |
| RICH_TEXT (Html) | Distance | 1000 | 103 / 101 | 97 / 95 | 3.5 / 3.8 | 6.1 / 6.0 |
| RICH_TEXT (Html) | Distance | 2000 | 118 / 78 | 56 / 36 | 1.7 / 1.7 | 6.0 / 5.9 |
| Text | Curve | 100 | 43 / 40 | 370 / 344 | 56.1 / 56.5 | 5.7 / 5.8 |
| Text | Curve | 300 | 59 / 47 | 177 / 137 | 56.6 / 56.8 | 5.8 / 5.9 |
| Text | Curve | 1000 | 231 / 92 | 226 / 86 | 56.7 / 57.2 | 5.8 / 5.9 |
| Text | Curve | 2000 | 137 / 195 | 66 / 94 | 57.7 / 57.7 | 6.1 / 5.8 |
| Text | Distance | 100 | 47 / 39 | 413 / 335 | 26.0 / 21.5 | 5.7 / 6.0 |
| Text | Distance | 300 | 39 / 45 | 111 / 129 | 5.4 / 10.3 | 5.8 / 6.0 |
| Text | Distance | 1000 | 49 / 57 | 43 / 51 | 4.3 / 3.8 | 5.8 / 5.8 |
| Text | Distance | 2000 | 39 / 52 | 17 / 23 | 2.3 / 1.3 | 5.6 / 5.9 |


### x64 (task 2)

**Sources (x64).** Windows 11 Pro x64, Intel Core i7-12700KF (20 threads), 32 GB, NVIDIA GeForce RTX 5080 (driver 32.0.16.1088), Qt 6.12.0, Direct3D 11, RelWithDebInfo built with the VS 2026 Build Tools, run 2026-11-29 on this branch at the commit of task 1, with the same matrix and switches as arm64 (`run-curve.ps1 -Repeat 2`, about 5 minutes). Background load was not measured (a workstation without other work); the two runs agree within about 5 % except one row (Html, Curve, text, 2,000 glyphs: 42.6 / 36.2 ms). Raw data: [rich-text-axes-data/x64-curve-bench.csv](rich-text-axes-data/x64-curve-bench.csv) (120 rows).

#### Summary, x64 (warm us/glyph at 2,000 glyphs, run 1 / run 2; arm64 in brackets)

| | Text, Distance | Text, Curve | RICH_TEXT (Html), Distance | RICH_TEXT (Html), Curve |
|---|---|---|---|---|
| Text changes every frame | 0.5 / 0.5 (1.1) | 14.5 / 14.8 (31-33) | 1.7 / 1.8 (3.9-5.3) | 19.2 / 16.1 (36-38) |
| Axis changes every frame | 0.5 / 0.7 (0.8-1.1) | 14.6 / 15.0 (32-33) | 1.8 / 1.8 (3.7-5.0) | 16.2 / 16.0 (31-38) |
| Static: memory after the first frame (KB/glyph) | 1.4 / 1.0 (1.3-2.3) | 70.5 / 70.6 (57.7) | 0.2 / 0.1 (1.7) | 70.0 / 70.3 (57.7) |
| Static: first frame (us/glyph) | 74 / 72 (17-23) | 93 / 91 (66-94) | 89 / 91 (36-56) | 109 / 110 (94-96) |

What the x64 numbers add to arm64:

- **The same pattern at about half the cost.** Curve costs 14.5-16 us per glyph and rebuild at 1,000 and 2,000 glyphs in every combination (Text and RICH_TEXT, text and axis change, Html and plain; one run 19.2), against 31-38 us on arm64. Distance halves too (Text 0.5 against 1.1 us), so **Curve stays about 30 times Distance per changing glyph on both machines** for `Text`: the ratio belongs to the Curve path, not to the CPU.
- **It is the render phase here too**: 24.5-25.3 ms of a 33-36 ms frame at 2,000 glyphs (12.3-12.6 us/glyph; arm64 55-60 ms), `updatePaintNode` 0.8 ms (`Text`) and 1.6 ms (RICH_TEXT), polish 0.6 ms (`Text`) and 3.3-4 ms (RICH_TEXT) above the loop floor of 4.1 ms. Distance spends 0.1 ms in the render phase.
- **Curve holds 60 fps up to about 800 glyphs** (8-9 ms at 300, 18-20 ms at 1,000, 33-36 ms at 2,000; arm64: about 300). Distance holds it at 2,000 glyphs for both elements (`Text` 5.1-5.6 ms, RICH_TEXT 7.6-7.7 ms).
- **Memory: about 70 KB per glyph** for a static Curve text (67-78 KB at 100 and 300 glyphs, 70-71 KB at 1,000 and 2,000; arm64 57 KB), Distance 0-2 KB. 240 changing frames add 182 MB at 2,000 glyphs (text change, both elements; 131 MB at 1,000) and 344-456 MB with the axis sweep (arm64 94-119 and 128-305 MB); Distance adds 0-2 MB (text) and about 20 MB (axis).
- **RICH_TEXT costs more than Text with Distance** here too: 1.7-1.8 against 0.5 us/glyph, polish+loop 6.6-6.7 against 3.9-4.0 ms at 2,000 glyphs.
- **A cold axis step costs about 2.5 ms more than a recurring one** with Distance (`Text`: 6.5-7.8 against 4.2-5.6 ms at every glyph count; arm64 7-9 ms); with Curve about 3 ms at 100 and at 2,000 glyphs, small against the per-glyph cost.
- **The first frame carries a fixed start cost of about 145-190 ms on x64** (`first_pre_ms`, also with 10 glyphs), so its us/glyph is not comparable with arm64. The Curve part of it is the render phase of the first frame: 29-32 ms at 2,000 glyphs (Distance 1.6 ms), the cost of one changing frame.

#### Tables, x64 (all rows, `run 1 / run 2`)

##### Changing frames (every frame changes the text or the axis; warm = second half of the run, cold = first frames: new axis values / the first cycle of texts)

| Element | Render | Change | Glyphs | Warm frame median (ms) | Warm p99 (ms) | Floor (ms) | Warm us/glyph | Cold frame median (ms) | Cold us/glyph | Polish+loop (ms) | Node (ms) | Render (ms) | Growth (MB) |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| RICH_TEXT (Html) | Curve | axis | 100 | 5.4 / 5.4 | 6.4 / 6.2 | 4.1 / 4.1 | 13.6 / 13.2 | 8.4 / 8.4 | 43.5 / 42.4 | 4.2 / 4.2 | 0.11 / 0.11 | 1.0 / 1.0 | 64 / 64 |
| RICH_TEXT (Html) | Curve | axis | 300 | 8.5 / 8.5 | 10.4 / 9.7 | 4.1 / 4.2 | 14.6 / 14.4 | 11.8 / 11.8 | 25.6 / 25.2 | 4.5 / 4.5 | 0.26 / 0.27 | 3.3 / 3.3 | 130 / 133 |
| RICH_TEXT (Html) | Curve | axis | 1000 | 19.8 / 19.5 | 22.7 / 21.3 | 4.1 / 4.1 | 15.7 / 15.3 | 22.8 / 22.9 | 18.6 / 18.8 | 5.7 / 5.7 | 0.81 / 0.81 | 12.2 / 12.0 | 430 / 442 |
| RICH_TEXT (Html) | Curve | axis | 2000 | 36.5 / 36.0 | 46.3 / 47.0 | 4.1 / 4.1 | 16.2 / 16.0 | 39.0 / 39.0 | 17.4 / 17.5 | 7.4 / 7.4 | 1.58 / 1.59 | 25.0 / 24.9 | 344 / 456 |
| RICH_TEXT (Html) | Distance | axis | 100 | 4.6 / 4.5 | 7.7 / 5.6 | 4.1 / 4.1 | 4.9 / 3.8 | 6.6 / 6.6 | 25.3 / 25.0 | 4.3 / 4.3 | 0.12 / 0.10 | 0.0 / 0.0 | 19 / 19 |
| RICH_TEXT (Html) | Distance | axis | 300 | 4.9 / 4.8 | 7.1 / 6.0 | 4.2 / 4.1 | 2.5 / 2.3 | 7.1 / 6.9 | 9.6 / 9.3 | 4.6 / 4.4 | 0.20 / 0.18 | 0.0 / 0.0 | 20 / 20 |
| RICH_TEXT (Html) | Distance | axis | 1000 | 6.0 / 6.0 | 7.0 / 10.4 | 4.1 / 4.1 | 1.9 / 1.9 | 8.2 / 8.3 | 4.1 / 4.2 | 5.4 / 5.4 | 0.45 / 0.45 | 0.1 / 0.1 | 20 / 20 |
| RICH_TEXT (Html) | Distance | axis | 2000 | 7.6 / 7.6 | 9.5 / 8.8 | 4.1 / 4.1 | 1.8 / 1.8 | 9.9 / 10.0 | 2.9 / 3.0 | 6.6 / 6.6 | 0.85 / 0.86 | 0.1 / 0.1 | 21 / 25 |
| RICH_TEXT (Html) | Curve | text | 100 | 5.5 / 5.5 | 7.2 / 6.8 | 4.0 / 4.1 | 15.0 / 13.7 | 5.9 / 6.4 | 18.7 / 22.6 | 4.3 / 4.3 | 0.12 / 0.11 | 1.1 / 1.1 | 12 / 12 |
| RICH_TEXT (Html) | Curve | text | 300 | 8.4 / 8.5 | 9.8 / 9.5 | 4.1 / 4.2 | 14.3 / 14.4 | 8.9 / 9.1 | 16.2 / 16.5 | 4.5 / 4.6 | 0.26 / 0.26 | 3.2 / 3.3 | 49 / 50 |
| RICH_TEXT (Html) | Curve | text | 1000 | 20.0 / 19.9 | 22.2 / 24.3 | 4.1 / 4.0 | 15.9 / 15.8 | 21.4 / 20.8 | 17.3 / 16.8 | 5.8 / 5.9 | 0.82 / 0.81 | 12.5 / 12.2 | 131 / 132 |
| RICH_TEXT (Html) | Curve | text | 2000 | 42.6 / 36.2 | 51.0 / 44.3 | 4.1 / 4.1 | 19.2 / 16.1 | 36.1 / 37.4 | 16.0 / 16.7 | 8.2 / 7.5 | 2.33 / 1.55 | 29.9 / 25.2 | 182 / 182 |
| RICH_TEXT (Html) | Distance | text | 100 | 4.8 / 4.5 | 7.0 / 6.8 | 4.1 / 4.3 | 6.5 / 1.7 | 4.9 / 4.8 | 8.3 / 4.7 | 4.5 / 4.3 | 0.14 / 0.09 | 0.0 / 0.0 | 0 / 0 |
| RICH_TEXT (Html) | Distance | text | 300 | 5.2 / 4.9 | 7.2 / 7.0 | 4.0 / 4.1 | 3.8 / 2.6 | 5.2 / 5.7 | 3.9 / 5.4 | 4.8 / 4.6 | 0.24 / 0.17 | 0.1 / 0.0 | 0 / 0 |
| RICH_TEXT (Html) | Distance | text | 1000 | 5.9 / 6.1 | 7.2 / 7.9 | 4.1 / 4.1 | 1.9 / 1.9 | 6.1 / 6.7 | 2.1 / 2.6 | 5.3 / 5.5 | 0.45 / 0.46 | 0.1 / 0.1 | 0 / 1 |
| RICH_TEXT (Html) | Distance | text | 2000 | 7.7 / 7.7 | 9.0 / 8.8 | 4.2 / 4.1 | 1.7 / 1.8 | 7.9 / 7.8 | 1.8 / 1.9 | 6.7 / 6.6 | 0.86 / 0.85 | 0.1 / 0.1 | 2 / 1 |
| RICH_TEXT (plain) | Curve | text | 100 | 5.6 / 5.5 | 6.7 / 7.2 | 4.1 / 4.1 | 15.5 / 14.1 | 5.8 / 6.2 | 17.2 / 20.6 | 4.3 / 4.3 | 0.12 / 0.11 | 1.1 / 1.1 | 12 / 11 |
| RICH_TEXT (plain) | Curve | text | 300 | 8.4 / 8.4 | 9.4 / 9.7 | 4.1 / 4.2 | 14.3 / 14.2 | 9.3 / 9.1 | 17.4 / 16.6 | 4.5 / 4.5 | 0.26 / 0.26 | 3.3 / 3.2 | 50 / 47 |
| RICH_TEXT (plain) | Curve | text | 1000 | 19.8 / 19.6 | 21.8 / 21.2 | 4.2 / 4.1 | 15.6 / 15.5 | 20.5 / 20.8 | 16.4 / 16.7 | 5.8 / 5.8 | 0.81 / 0.81 | 12.2 / 12.2 | 131 / 131 |
| RICH_TEXT (plain) | Curve | text | 2000 | 35.6 / 35.9 | 40.9 / 43.1 | 4.1 / 4.1 | 15.7 / 15.9 | 37.1 / 37.8 | 16.5 / 16.9 | 7.4 / 7.5 | 1.54 / 1.55 | 24.7 / 25.0 | 182 / 182 |
| RICH_TEXT (plain) | Distance | text | 100 | 4.7 / 4.6 | 7.4 / 6.8 | 4.1 / 4.1 | 6.2 / 4.7 | 4.4 / 4.9 | 3.4 / 7.7 | 4.4 / 4.3 | 0.12 / 0.13 | 0.0 / 0.0 | 0 / 1 |
| RICH_TEXT (plain) | Distance | text | 300 | 5.2 / 5.3 | 6.4 / 7.9 | 4.0 / 4.2 | 3.9 / 3.7 | 5.3 / 5.3 | 4.1 / 3.9 | 4.7 / 4.9 | 0.25 / 0.26 | 0.1 / 0.1 | 0 / 0 |
| RICH_TEXT (plain) | Distance | text | 1000 | 6.0 / 6.0 | 7.2 / 8.4 | 4.2 / 4.1 | 1.8 / 1.8 | 6.4 / 7.2 | 2.1 / 3.1 | 5.4 / 5.4 | 0.44 / 0.45 | 0.1 / 0.1 | 1 / 1 |
| RICH_TEXT (plain) | Distance | text | 2000 | 7.7 / 7.7 | 8.8 / 9.2 | 4.1 / 4.1 | 1.8 / 1.8 | 7.6 / 7.7 | 1.7 / 1.8 | 6.6 / 6.6 | 0.84 / 0.87 | 0.1 / 0.1 | 2 / 2 |
| Text | Curve | axis | 100 | 5.6 / 5.3 | 7.2 / 6.5 | 4.1 / 4.2 | 15.8 / 11.0 | 8.7 / 8.4 | 46.3 / 42.0 | 4.1 / 3.9 | 0.09 / 0.07 | 1.2 / 1.0 | 64 / 63 |
| Text | Curve | axis | 300 | 8.1 / 8.1 | 9.6 / 9.3 | 4.1 / 4.1 | 13.5 / 13.4 | 12.4 / 11.4 | 27.6 / 24.2 | 4.1 / 4.2 | 0.15 / 0.14 | 3.3 / 3.2 | 133 / 130 |
| Text | Curve | axis | 1000 | 18.5 / 18.1 | 20.2 / 20.3 | 4.2 / 4.1 | 14.3 / 14.0 | 21.7 / 21.4 | 17.5 / 17.3 | 4.4 / 4.4 | 0.42 / 0.42 | 12.0 / 11.9 | 432 / 420 |
| Text | Curve | axis | 2000 | 33.3 / 34.0 | 41.8 / 40.0 | 4.2 / 4.1 | 14.6 / 15.0 | 36.0 / 36.6 | 15.9 / 16.3 | 4.7 / 4.7 | 0.81 / 0.81 | 24.5 / 24.9 | 369 / 371 |
| Text | Distance | axis | 100 | 4.2 / 4.4 | 5.2 / 6.1 | 4.1 / 4.2 | 1.0 / 2.5 | 6.5 / 6.6 | 24.7 / 24.2 | 3.9 / 4.0 | 0.04 / 0.05 | 0.0 / 0.0 | 20 / 24 |
| Text | Distance | axis | 300 | 4.3 / 4.6 | 5.3 / 7.2 | 4.1 / 4.1 | 0.8 / 1.8 | 6.7 / 6.8 | 8.8 / 8.9 | 3.9 / 4.0 | 0.06 / 0.10 | 0.0 / 0.1 | 20 / 20 |
| Text | Distance | axis | 1000 | 4.6 / 4.9 | 5.5 / 6.8 | 4.1 / 4.1 | 0.5 / 0.8 | 7.3 / 7.0 | 3.2 / 2.9 | 3.9 / 4.0 | 0.11 / 0.12 | 0.1 / 0.1 | 24 / 20 |
| Text | Distance | axis | 2000 | 5.1 / 5.6 | 6.2 / 6.9 | 4.1 / 4.1 | 0.5 / 0.7 | 7.8 / 7.4 | 1.8 / 1.7 | 3.9 / 4.0 | 0.17 / 0.21 | 0.1 / 0.2 | 21 / 21 |
| Text | Curve | text | 100 | 5.6 / 5.3 | 7.0 / 6.9 | 4.1 / 4.1 | 15.2 / 11.9 | 6.4 / 5.8 | 23.0 / 16.5 | 4.1 / 3.9 | 0.10 / 0.08 | 1.3 / 1.1 | 11 / 12 |
| Text | Curve | text | 300 | 9.0 / 8.2 | 9.9 / 10.0 | 4.1 / 4.3 | 16.3 / 13.0 | 10.0 / 8.6 | 19.7 / 14.2 | 4.2 / 4.1 | 0.22 / 0.15 | 4.0 / 3.3 | 47 / 48 |
| Text | Curve | text | 1000 | 18.5 / 18.5 | 22.2 / 20.0 | 4.1 / 4.1 | 14.4 / 14.4 | 20.1 / 19.9 | 16.0 / 15.8 | 4.4 / 4.4 | 0.43 / 0.42 | 12.4 / 12.3 | 131 / 132 |
| Text | Curve | text | 2000 | 33.0 / 33.7 | 37.2 / 40.6 | 4.1 / 4.1 | 14.5 / 14.8 | 33.2 / 33.8 | 14.6 / 14.9 | 4.8 / 4.8 | 0.82 / 0.82 | 24.8 / 25.3 | 182 / 181 |
| Text | Distance | text | 100 | 4.1 / 4.3 | 5.4 / 5.9 | 4.1 / 4.1 | 0.2 / 2.8 | 4.3 / 4.4 | 2.0 / 3.1 | 3.9 / 4.0 | 0.04 / 0.05 | 0.0 / 0.0 | 1 / 1 |
| Text | Distance | text | 300 | 4.3 / 4.5 | 5.2 / 6.1 | 4.1 / 4.1 | 0.6 / 1.3 | 4.6 / 4.4 | 1.6 / 1.2 | 3.9 / 4.0 | 0.06 / 0.06 | 0.0 / 0.0 | 1 / 1 |
| Text | Distance | text | 1000 | 4.6 / 4.9 | 6.0 / 6.6 | 4.1 / 4.2 | 0.5 / 0.7 | 5.0 / 5.8 | 0.9 / 1.6 | 3.9 / 4.0 | 0.10 / 0.11 | 0.1 / 0.1 | 1 / 1 |
| Text | Distance | text | 2000 | 5.1 / 5.2 | 6.2 / 6.9 | 4.1 / 4.1 | 0.5 / 0.5 | 5.5 / 6.0 | 0.7 / 0.9 | 4.0 / 4.0 | 0.16 / 0.16 | 0.1 / 0.1 | 2 / 1 |

##### Static text (nothing changes after the first frame)

| Element | Render | Glyphs | First frame (ms) | First frame us/glyph | Memory after first frame, above the 10-glyph window (KB/glyph) | Floor frame (ms) |
|---|---|---|---|---|---|---|
| RICH_TEXT (Html) | Curve | 100 | 189 / 189 | 1843 / 1849 | 67.4 / 77.8 | 4.2 / 4.1 |
| RICH_TEXT (Html) | Curve | 300 | 191 / 189 | 623 / 615 | 66.8 / 69.6 | 4.1 / 4.1 |
| RICH_TEXT (Html) | Curve | 1000 | 195 / 201 | 191 / 196 | 71.4 / 69.9 | 4.1 / 4.1 |
| RICH_TEXT (Html) | Curve | 2000 | 222 / 223 | 109 / 110 | 70.0 / 70.3 | 4.2 / 4.2 |
| RICH_TEXT (Html) | Distance | 100 | 185 / 184 | 1807 / 1796 | -13.1 / -4.2 | 4.1 / 4.1 |
| RICH_TEXT (Html) | Distance | 300 | 185 / 186 | 604 / 606 | 2.5 / 0.6 | 4.1 / 4.2 |
| RICH_TEXT (Html) | Distance | 1000 | 186 / 182 | 182 / 178 | 0.2 / -0.2 | 4.2 / 4.3 |
| RICH_TEXT (Html) | Distance | 2000 | 181 / 187 | 89 / 91 | 0.2 / 0.1 | 4.1 / 4.1 |
| Text | Curve | 100 | 157 / 149 | 1530 / 1450 | 71.4 / 76.1 | 4.1 / 4.1 |
| Text | Curve | 300 | 156 / 152 | 507 / 494 | 71.8 / 68.1 | 4.1 / 4.1 |
| Text | Curve | 1000 | 166 / 164 | 162 / 159 | 71.2 / 70.7 | 4.1 / 4.1 |
| Text | Curve | 2000 | 191 / 186 | 93 / 91 | 70.5 / 70.6 | 4.1 / 4.2 |
| Text | Distance | 100 | 150 / 149 | 1462 / 1452 | 12.6 / 2.1 | 4.1 / 4.1 |
| Text | Distance | 300 | 153 / 148 | 496 / 479 | -0.3 / 1.2 | 4.1 / 4.0 |
| Text | Distance | 1000 | 155 / 146 | 151 / 142 | 2.1 / 0.5 | 4.1 / 4.1 |
| Text | Distance | 2000 | 151 / 148 | 74 / 72 | 1.4 / 1.0 | 4.1 / 4.3 |

### Profile of the Curve render phase (x64)

Ultra 4.4.1 (CPU sampling at 8 kHz, ETW) attached to the bench for 25 s, starting 3 s after launch, 2,000 glyphs, six cases: Text and RICH_TEXT (Html) with Curve and text change, the same with axis change, and both elements with Distance and text change as the contrast. Qt's PDBs name the Qt frames; Windows kernel (`ntoskrnl`) and NVIDIA driver frames stay unnamed. The main thread carries 97-98 % of the process CPU in every case (Qt's `basic` render loop). Shares below are inclusive (the function with its callees) in % of the main thread's samples, from the top-down tree.

| Case | `renderSceneGraph` | `QSGCurveGlyphNode::updateGeometry` | `QSGCurveGlyphAtlas::addGlyph` | of it: vertex `emplace` (self) | of it: realloc of the vertex list | `QSGCurveFillNode::cookGeometry` | batch `uploadBatch` | of it: `QByteArray::assign` | `QRhi::endFrame` | RICH_TEXT polish + node |
|---|---|---|---|---|---|---|---|---|---|---|
| Text, Curve, text | 85.1 | 61.0 | 44.7 | 36.6 (12.9) | 20.0 | 13.9 | 19.5 | 13.8 | 5.8 | |
| RICH_TEXT, Curve, text | 78.3 | 56.1 | 41.5 | 34.0 (12.8) | 18.2 | 12.6 | 17.8 | 12.4 | 5.4 | 8.6 + 4.9 |
| Text, Curve, axis | 83.4 | 59.7 | 44.3 | 36.4 (13.4) | 19.8 | 13.3 | 19.1 | 13.1 | 7.9 | |
| RICH_TEXT, Curve, axis | 76.8 | 54.9 | 40.6 | 33.5 (12.4) | 18.2 | 12.2 | 17.6 | 11.9 | 7.3 | 8.3 + 4.9 |

The call tree of the render phase (Text, Curve, text change; inclusive samples and % of the main thread, self samples where given):

```
156727 85.1%            QQuickWindowPrivate::renderSceneGraph
 112409 61.0%            QSGRenderer::preprocess > QSGCurveGlyphNode::updateGeometry
  82394 44.7%  self 2.4%   QSGCurveGlyphAtlas::addGlyph
   67478 36.6% self 12.9%   QPodArrayOps<QSGCurveFillNode::CurveNodeVertex>::emplace
    36774 20.0%              reallocateAndGrow > QArrayData::reallocateUnaligned > _realloc_base > RtlReAllocateHeap
     30744 16.7% self 11.3%   memcpy                          (4.6 % of it in ntoskrnl)
      5722  3.1%              RtlFreeHeap > NtFreeVirtualMemory
   9240  5.0%  self 2.2%    QPodArrayOps<int>::emplace      (the index list, also reallocating)
  25610 13.9%              QSGCurveFillNode::cookGeometry > memcpy   (3.6 % in ntoskrnl)
 44240 24.0%             QSGBatchRenderer::Renderer::render > prepareRenderPass
  35824 19.5%              uploadBatch
   25860 14.0%               unmap > QRhiResourceUpdateBatch::uploadStaticBuffer > staticUpload > QByteArray::assign > memcpy
    9952  5.4%               memcpy (into the batch buffer)
   8191  4.4%              prepareAlphaBatches > Element::computeBounds
10673  5.8%             QRhi::endFrame > QRhiD3D11::executeCommandBuffer > UpdateSubresource (driver)
```

What the profile says:

- **The time is per glyph occurrence, and it is copying, not tessellation.** The outline of a glyph is not processed again in the steady state: `QSGCurveProcessor` and `QPainterPath` have no sample in any of the four Curve profiles, and `QSGCurveGlyphAtlas::populate` has 73 samples (0.04 %), 89 % of them a hash lookup (`QHash<glyph, Glyph>::findNode`). The atlas keeps the geometry per distinct glyph; `addGlyph` then copies that geometry into the node for **every occurrence**, vertex by vertex (`emplace`), and the vertex and index lists grow by reallocation (`RtlReAllocateHeap`, `memcpy`, and `NtFreeVirtualMemory` for the old block).
- **The same vertex data is copied four more times per frame**: into the node's geometry (`cookGeometry`), into the batch renderer's buffer (`uploadBatch`), into the RHI's upload copy (`staticUpload` > `QByteArray::assign`), and by the driver (`UpdateSubresource`). `memcpy` is 35 % of all samples as the innermost function (`memcpy_avx_ermsb_Intel` 22.9 %, `memcpy` 12.4 %).
- **Per glyph and changing frame** (render phase of 12.4 us/glyph times the shares, approximate): `updateGeometry` about 9 us, of which `addGlyph` 6.5 us (the reallocations 2.9 us) and `cookGeometry` 2 us; the batch renderer about 3.5 us, of which the upload copies 2.8 us.
- **Allocation**: besides the reallocations, unnamed kernel frames sit right under each of these copies, about 15 % of the main thread together; that fits page faults on freshly allocated large blocks (an inference: the kernel frames carry no names). It fits the 70 KB per glyph and the growth over the changing frames.
- **Text and RICH_TEXT run the same functions with the same split**; RICH_TEXT adds only its own polish (`RichTextItem::updatePolish` > `QTextDocument::setTextWidth` > layout, 8.3-8.6 %) and node update (`updatePaintNode`, 4.9 %). **Axis change looks like text change**: in the recorded window every `wght` value had been seen (the bench's cold half was over after about 2 s), so the atlas only looks glyphs up there too; the cold cost is the 3 ms of the table above.
- **Distance, the contrast**: the render phase is 11.0 % (`Text`) and 3.7 % (RICH_TEXT) of the main thread, at 4-7 times the frame rate of Curve. The time goes to text layout and shaping instead: `QQuickText::setText` > `QTextEngine::shape` 55.7 % (DirectWrite caches: `HashBlob`, `ClientSideCacheContext::FindElement`), `updatePaintNode` 14.1 %; for RICH_TEXT `updatePolish` 69.3 % (document layout 45.1 %) and `updatePaintNode` 23.5 % (`QQuickTextNodeEngine::addGlyphsForRanges` 19.6 %).

In short (the [verdict](#verdict-inherent-cost-with-an-avoidable-third) follows): the Curve cost is the handling of already built glyph geometry, repeated for every occurrence on every rebuild (a vertex list grown by reallocation, then four copies), not curve tessellation; the reallocation path alone is about a fifth of the main thread. The profiles are not in the repository (1-1.4 MB each, on the x64 workstation under `%LOCALAPPDATA%\VL.Qt\profiling\curve_261129_x64`); the steps below reproduce them.

### Verdict: inherent cost with an avoidable third

Task 3 of [10_curve-profiling.md](../plans/rich-text/10_curve-profiling.md), read against the Qt sources of the version in use (qtdeclarative tag `v6.12.0`, `src/quick/scenegraph/`; line numbers of that tag).

**Verdict: mostly inherent, with a defect on top.** Qt's curve glyph node is built to rebuild the vertices of every glyph occurrence on every change, and the scene graph then copies them through its generic upload path; that part stays as long as Qt renders curve text this way. On top of it, the node grows its vertex lists by reallocation although Qt has a `reserve()` for them, and copies the finished lists once more into the geometry: an avoidable inefficiency of about a third of the per-glyph cost, a performance defect, not a correctness bug.

| Per glyph and changing frame, x64, 2,000 glyphs | Text, Curve | RICH_TEXT (Html), Curve |
|---|---|---|
| Measured (warm, text or axis change) | 14.5-15.0 us | 16.0-19.2 us |
| of it the render phase | 12.4 us | 12.5 us |
| avoidable: reallocation of the vertex list | 2.9 us (20.0 %) | 2.9 us (18.2 %) |
| avoidable: the extra copy in `cookGeometry` | 2.0 us (13.9 %) | 2.0 us (12.6 %) |
| avoidable: the index list | 0.7 us (5.0 %) | about 0.7 us |
| **without the avoidable part (estimate)** | **about 9-10 us** | **about 11-14 us** |
| Distance, for comparison | 0.5 us | 1.7-1.8 us |

The microseconds are the render phase per glyph times the share of `renderSceneGraph` (the method of the profile section); the percentages are of the main thread. The kernel frames under these copies (page faults, an inference) are inside the shares. On arm64 the same proportions would bring 31-38 us to about 20-25 us. Even without the avoidable part Curve stays about 20 times Distance for `Text` (7 times for RICH_TEXT), and the x64 limit for 60 fps would move from about 800 to about 1,200 changing glyphs (estimate), so the Curve warning in [text.md](../text.md) stands as written.

**What the code does on every change.** `setGlyphs` (any new text, size or font instance) marks the node dirty, and `preprocess` calls `QSGCurveGlyphNode::updateGeometry` (`qsgcurveglyphnode.cpp`):

```cpp
// qsgcurveglyphnode.cpp
125    cleanup();                                   // deletes the previous QSGCurveFillNode (lines 37-44)
128    curveGlyphAtlas->populate(m_glyphs.glyphIndexes());   // outlines only for glyphs not yet in the atlas
130    m_glyphNode = new QSGCurveFillNode;          // a new node with empty vertex lists, every rebuild
155    for (qsizetype i = 0; i < indexes.size(); ++i) {
158        curveGlyphAtlas->addGlyph(m_glyphNode, indexes.at(i), m_position + positions.at(i), m_fontSize);
183    m_glyphNode->cookGeometry();
```

`populate` (`qsgcurveglyphatlas.cpp:32-94`) tessellates a glyph only `if (!m_glyphs.contains(glyphIndex))` (line 35) and stores the triangles per distinct glyph in a `QHash<glyph_t, Glyph>` (`qsgcurveglyphatlas_p.h:49-63`): that is why the profile finds no outline work. `addGlyph` then copies the stored triangles into the node for this occurrence, scaled and moved to its position:

```cpp
// qsgcurveglyphatlas.cpp
129    for (qsizetype i = 0; i < glyph.vertices.size() / 3; ++i) {
130        node->appendTriangle(scaleFactor * glyph.vertices.at(i * 3 + 0) + v,
                                ...                                  // three vertices, uvs, normals, duvdx/duvdy
140                             glyph.duvdy.at(i) / scaleFactor);
```

`appendTriangle` (`qsgcurvefillnode_p.h:159-194`) appends one index and one vertex at a time, three times per triangle, to two `QList`s (lines 270-271); a vertex is `CurveNodeVertex`, 11 floats or 44 bytes (lines 258-263):

```cpp
// qsgcurvefillnode_p.h
171        m_uncookedIndexes.append(m_uncookedVertexes.size());
172        m_uncookedVertexes.append( { v1.x(), v1.y(), uv1.x(), uv1.y(), uv1.z(), duvdx.x(), duvdx.y(),
                                        duvdy.x(), duvdy.y(), n1.x(), n1.y() });
```

`cookGeometry` (`qsgcurvefillnode.cpp:25-50`) allocates the geometry with the final counts, copies both lists into it, and frees them:

```cpp
// qsgcurvefillnode.cpp
35        g->allocate(m_uncookedVertexes.size(), m_uncookedIndexes.size());
39    memcpy(g->vertexData(), m_uncookedVertexes.constData(), g->vertexCount() * g->sizeOfVertex());
42    memcpy(g->indexData(), m_uncookedIndexes.constData(), g->indexCount() * g->sizeOfIndex());
46    m_uncookedIndexes.clear();
47    m_uncookedIndexes.squeeze();
```

The answers to the three questions of the task:

- **Is there a `reserve`? Yes, unused.** `QSGCurveFillNode::reserve(qsizetype size)` (`qsgcurvefillnode_p.h:211-215`) reserves both lists, but `updateGeometry` never calls it, and the node is new on every rebuild (line 130) and squeezes its lists after cooking (lines 46-49), so no capacity survives either. Every rebuild grows a list of about 2,000 glyphs times their triangles from zero by reallocation: the 20 % under `reallocateAndGrow`. The number of vertices is known before the loop (the sum of `glyph.vertices.size()` over the run, after `populate`).
- **Is the geometry of an occurrence shared or copied? Copied.** The atlas shares the tessellation per distinct glyph, but each occurrence gets its own transformed copy of every vertex (`scaleFactor * vertex + position`, line 130 of the atlas), because one `QSGCurveFillNode` draws the whole run from one vertex buffer and the material has no per-glyph transform or instancing. Sharing would need instanced drawing, a design change in Qt; this per-occurrence write (the 12.9 % self of `emplace` plus 2.4 % of `addGlyph`) is the inherent part. The index list adds nothing either: each index is the number of vertices before it (line 171), so the indexes are 0, 1, 2, ... and the draw could be non-indexed. (The profile names it `QPodArrayOps<int>`: the list is `QList<quint32>`, and the linker probably folds the identical code of both instantiations.)
- **Why several copies?** One is avoidable, three belong to the scene graph. (1) The vertex lists themselves, plus their reallocation copies. (2) `cookGeometry` copies them into the `QSGGeometry` (13.9 %); with the count known in advance, `appendTriangle` could write into the geometry directly. (3) The batch renderer copies every geometry into its batch buffer (`qsgbatchrenderer.cpp:2254` for unmerged batches, `2006` for merged ones). (4) It creates its buffers `QRhiBuffer::Immutable` (line 1074), so every upload goes through `uploadStaticBuffer` (line 1132), which keeps a copy until the frame is submitted (`QByteArray::assign`). (5) The D3D11 backend copies it into the GPU buffer (`UpdateSubresource`). Copies 3-5 apply to every geometry node of Qt Quick that changes; they are expensive here because a Curve glyph has many 44-byte vertices and all of them change at once.

**Reproducer** (minimal, no VL.Qt): a QML window with one `Text` of about 2,000 glyphs, `renderType: Text.CurveRendering`, whose text alternates every frame; Qt 6.12.0, the `basic` render loop, Direct3D 11. The render phase of each frame (`QSG_RENDER_TIMING=1` prints it) and the profile show the same split as above; `Text.QtRendering` as the contrast. Our bench measures the same thing with the real elements: `vlqt-curve-bench --element text --render curve --change text --glyphs 2000`.

```qml
import QtQuick

Window {
    width: 1280; height: 720; visible: true
    Text {
        id: label
        property bool flip: false
        width: parent.width
        wrapMode: Text.Wrap
        font.pixelSize: 22
        renderType: Text.CurveRendering   // Text.QtRendering for the contrast
        // About 2,000 non-space glyphs; a different text every frame.
        text: (flip ? "LOREM IPSUM DOLOR SIT AMET " : "lorem ipsum dolor sit amet ").repeat(90)
    }
    FrameAnimation { running: true; onTriggered: label.flip = !label.flip }
}
```

#### Draft Qt report (not filed)

Sebastian decided on 2026-11-29 not to file it for now; it stays here as documentation.

Qt's tracker had no report of this defect on 2026-11-29 (search of [bugreports.qt.io](https://bugreports.qt.io) for `QSGCurveGlyphAtlas`, `QSGCurveGlyphNode`, `QSGCurveFillNode` and `CurveRendering` with performance terms). Related reports:

- [QTBUG-117901](https://bugreports.qt.io/browse/QTBUG-117901) "Changing a text element can cause re-upload of entire scene", stutter with the curve renderer; fixed in 6.12.0 Beta2, so the numbers here already include that fix.
- [QTBUG-151145](https://bugreports.qt.io/browse/QTBUG-151145) "Research SLUG algorithm in curve renderer backend" (open, 2026-10): a different GPU text algorithm for the curve renderer, which would replace the vertex path this defect is in.
- [QTBUG-133112](https://bugreports.qt.io/browse/QTBUG-133112) "Add optimized overloads to QSGCurveProcessor" (open): faster line paths for shapes, not the glyph rebuild.

Qt's sources are mirrored read-only on GitHub ([qt/qtdeclarative](https://github.com/qt/qtdeclarative)); bugs go to bugreports.qt.io and patches through Qt's Gerrit ([codereview.qt-project.org](https://codereview.qt-project.org)), not as GitHub issues or pull requests.

> **Title:** QSGCurveGlyphNode: every rebuild grows its vertex lists by reallocation and copies them once more in cookGeometry
>
> **Component:** Quick: SceneGraph · **Version:** 6.12.0 · **Type:** Bug (performance) · **Platform:** Windows 11 x64 and arm64, Direct3D 11
>
> **Description.** A `Text` (or a text document drawn through `QSGTextNode::addTextDocument`) with `CurveRendering` whose text, size or font changes costs about 15 µs per glyph on an i7-12700KF and 31-38 µs on a Snapdragon X Plus, against 0.5 µs with `QtRendering`; 2,000 changing glyphs take 33-36 ms per frame. A CPU profile (attached) shows no tessellation in the steady state (`QSGCurveGlyphAtlas::populate` is 0.04 %). The time goes to `QSGCurveGlyphNode::updateGeometry` (61 % of the main thread), and of that to:
>
> - `QSGCurveGlyphAtlas::addGlyph` > `QSGCurveFillNode::appendTriangle` > `QList<CurveNodeVertex>::emplace` > `reallocateAndGrow` (20 %): the vertex and index lists are appended one element at a time from an empty, new `QSGCurveFillNode` on every rebuild (qsgcurveglyphnode.cpp:130), although `QSGCurveFillNode::reserve()` exists (qsgcurvefillnode_p.h:211) and the total count is known after `populate()`;
> - `QSGCurveFillNode::cookGeometry` (14 %): a second full copy of the same data into the `QSGGeometry` (qsgcurvefillnode.cpp:39-44), after which the lists are squeezed;
> - an index list that is always 0, 1, 2, ... (qsgcurvefillnode_p.h:171), 5 %.
>
> **Reproducer.** The QML above; run it with `QSG_RENDER_LOOP=basic QSG_RENDER_TIMING=1` and compare `renderType: Text.CurveRendering` with `Text.QtRendering`.
>
> **Suggestion.** In `updateGeometry`, sum the vertex counts of the run after `populate()` (an accessor on the atlas) and write the vertices straight into the `QSGGeometry`, allocated once with that count, or at least call `reserve()` with it; draw without the identity index list. By the profile this removes about a third of the cost of a changing frame (about 5 µs of 15 µs per glyph on x64). The per-occurrence vertex write and the scene graph's upload copies remain.
>
> _This report was drafted by [CodeAlta](https://codealta.io)._

### Commands for task 2 (profile on x64, a person starts it)

Goal: the hot function path of the Curve render phase (`beforeRendering` to `afterRendering`, 28-30 us per glyph on arm64) and of polish and node build, for Text and RICH_TEXT, with Distance as the contrast. The bench is a standalone program (no vvvv) that runs long enough to attach to. The same steps work on arm64 (`win-arm64`, `msvc2022_arm64`). Run on x64 on 2026-11-29 (results above); the steps say where it went differently than first written.

1. **Prerequisites (x64 workstation).** Qt 6.12 x64 and its debug symbols (the Curve code is in Qt's QtQuick, so the Qt PDBs are needed to name its functions): `tools/setup-qt.ps1 -Rid win-x64 -DebugSymbols`. On x64 aqt did not find Qt 6.12.0 ("Failed to locate XML data"); the script then downloads the PDB archives directly from the Qt repository, which worked. Visual Studio x64 C++ tools.
2. **Build the bench** in a worktree of this branch (Developer PowerShell for x64, or after `vcvarsall.bat x64`; the VS 2026 Build Tools, `Microsoft Visual Studio\18\BuildTools\VC\Auxiliary\Build\vcvarsall.bat`, work and bring Ninja):

   ```powershell
   cmake -S src/VL.Qt.Native -B build/win-x64-bench -G Ninja -DCMAKE_BUILD_TYPE=RelWithDebInfo `
     -DCMAKE_PREFIX_PATH=C:/Qt/6.12.0/msvc2022_64 -DVLQT_RID=win-x64 -DVLQT_BUILD_BENCH=ON
   cmake --build build/win-x64-bench --target vlqt-curve-bench
   ```
3. **The numbers on x64 first** (the matrix above, 2 runs, about 5 minutes on x64; tables on stdout, CSV in `build/bench/curve-bench-x64.csv`, to be copied to `docs/research/rich-text-axes-data/x64-curve-bench.csv`):

   ```powershell
   src\VL.Qt.Native\bench\run-curve.ps1 -Repeat 2
   ```
4. **Profile each case with Ultra.** As `tools/profile.ps1` does it: the program is started by us and Ultra attaches by pid (not `ultra profile -- <exe>`). One **elevated** pwsh for all cases (one UAC prompt), started in the worktree:

   ```powershell
   $repo = (Get-Location).Path
   $exe  = "$repo\build\win-x64-bench\bench\vlqt-curve-bench.exe"
   $out  = "$env:LOCALAPPDATA\VL.Qt\profiling\curve_$(Get-Date -Format yyMMdd)_x64"
   New-Item -ItemType Directory -Force $out | Out-Null
   $sym  = "C:\Qt\6.12.0\msvc2022_64\bin;$repo\build\win-x64-bench\bench;SRV*$env:LOCALAPPDATA\VL.Qt\symbols*https://msdl.microsoft.com/download/symbols"
   $env:_NT_SYMBOL_PATH = $sym
   # name, element, render, change. 2,000 glyphs; the bench stops itself after 45 s, Ultra records 25 s starting 3 s in.
   $cases = @(
     @('text-curve-text',     'text', 'curve',    'text'),
     @('rich-curve-text',     'rich', 'curve',    'text'),
     @('text-curve-axis',     'text', 'curve',    'axis'),
     @('rich-curve-axis',     'rich', 'curve',    'axis'),
     @('text-distance-text',  'text', 'distance', 'text'),
     @('rich-distance-text',  'rich', 'distance', 'text'))
   foreach ($c in $cases) {
     $p = Start-Process $exe -PassThru -WindowStyle Hidden -ArgumentList '--element', $c[1], '--render', $c[2], '--change', $c[3],
            '--glyphs', 2000, '--frames', 1000000, '--max-seconds', 45, '--floor-frames', 10, '--csv', "$out\bench.csv"
     Start-Sleep 3
     dnx --yes -- ultra profile --pid $p.Id --duration 25 --output "$out\$($c[0])" --result-file "$out\$($c[0]).result.json" --symbol-path $sym
     Wait-Process -Id $p.Id -Timeout 30 -ErrorAction SilentlyContinue
     if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force }
   }
   ```

   The hidden window renders normally (checked before the run). Ultra 4.4.1 writes `<case>.json.gz` for `--output <case>` and lists it under `profiles` in `$out\<case>.result.json`. Then the report per profile, as the report step of `tools/profile.ps1` does: `dnx --yes -- ultra report --top 40 <profile>`, redirected to `$out\<case>.report.txt`. That report lists only the innermost functions (self samples), and so does the `--top 25` report of `tools/profile.ps1`; the call trees of step 6 need two more reports per profile:

   ```powershell
   # top-down tree of the main thread and bottom-up trees (callers) of the 8 functions with the most self samples
   dnx --yes -- ultra report --compact --detailed --top 40 --tree-threads 1 --hotspots 8 --depth 30 --max-rows 80 --min-percent 0.5 <profile> > "$out\<case>.detailed.txt"
   # callers and callees of the functions whose name contains a text, e.g. memcpy, QSGCurveProcessor, QSGCurveGlyphAtlas::populate, QPainterPath
   dnx --yes -- ultra report --compact --focus memcpy --depth 30 --max-rows 60 --min-percent 0.5 <profile> > "$out\<case>.focus-memcpy.txt"
   ```
5. **Alternative without Ultra** (Windows Performance Recorder, elevated): `wpr -start CPU -filemode`, start the bench as in step 4 for 25 s, `wpr -stop "$out\text-curve-text.etl"`, open the `.etl` in Windows Performance Analyzer with the symbol path of step 4 (Trace > Configure Symbol Paths), CPU Usage (Sampled), group by Process > Stack, filter to `vlqt-curve-bench.exe`.
6. **What to read from the profiles** (task 3 needs the function level): in the render-phase call tree, the share of the functions under the Curve glyph node (search the report for `Curve`: `QSGCurveGlyphNode`, `QSGCurveProcessor`, glyph outline and atlas functions) against the rest (RHI command recording, buffer upload, allocation and copying of vertex data); whether the time is **per glyph occurrence** (the same letter's outline processed again each time) or per distinct glyph; the allocation functions (57 KB per glyph is a clue); and whether `text-curve-text` and `rich-curve-text` show the same functions (the numbers above say they do). Answered for x64 in [Profile of the Curve render phase](#profile-of-the-curve-render-phase-x64).
7. **First frame (static case), optional**: it costs about as much as one changed frame. To see it alone, start the bench under Ultra from its start: `dnx --yes -- ultra profile --duration 8 --output "$out\first-curve" -- $exe --element text --render curve --change none --glyphs 2000 --frames 2 --floor-frames 2 --max-seconds 8`. Untested: a window started that way may not be exposed (see `tools/profiling/README.md`); the profile of the changing text contains the same node build anyway.
