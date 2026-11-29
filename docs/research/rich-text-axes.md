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

## Package 10: Curve per glyph, Text and RICH_TEXT (arm64, before profiling)

Task 1 of [10_curve-profiling.md](../plans/rich-text/10_curve-profiling.md) (issue #466): the per-glyph cost of `Render Type = Curve` against Distance for the plain `Text` element and for `RICH_TEXT`, measured with the second bench `vlqt-curve-bench` ([README](../../src/VL.Qt.Native/bench/README.md#vlqt-curve-bench)). **No profile has been taken yet**: the numbers say how much, not why. Task 2 (profile, x64) uses the commands at the end of this section.

**Sources.** Same machine and build as above (Windows 11 arm64, Snapdragon X Plus, Adreno X1-45, Direct3D 11, Qt 6.12.0, RelWithDebInfo), run 2026-11-29 on the base of package 04 (the `RICH_TEXT` element exists). **x64: open.** Background load: 58-70 % just before the run, 13-33 % measured after it; every case ran twice (`run 1 / run 2` in a cell), the two runs agree within about 15 % except where noted. Raw data: [rich-text-axes-data/arm64-curve-bench.csv](rich-text-axes-data/arm64-curve-bench.csv) (120 rows, columns in the bench README); rerun: `src/VL.Qt.Native/bench/run-curve.ps1 -Repeat 2`.

**What is measured.** `Text` is a `QQuickText` built as `type_text.cpp` builds it; `RICH_TEXT` is the product's `RichTextItem` (`rich_text_item.cpp`, compiled in unchanged; Html is its default format, plain shown too). Wrapped at 1280 px, 22 px Roboto Flex, exactly N non-space glyphs (N = 100, 300, 1,000, 2,000; 01 had 12,932). Per case: the first frame, 60 unchanged frames (the **floor**, about 6 ms of loop), then 240 changing frames: **text** (a new text of N glyphs per frame: `setText`), **axis** (a new `wght` per frame, 100..400 in steps of 5: `QQuickText::setFont` / `RichTextItem::setPinFont`), or none (static). **Warm** = second half of the run (axis: every value seen before, instance cached; text: second cycle), **cold** = first frames (axis: the upward sweep, a font instance per frame). us/glyph = (frame median - floor) / N. Polish+loop, Node and Render are medians of the warm frames: end of the setters to `beforeSynchronizing` (layout; 5-6 ms of it is the loop itself), `updatePaintNode`, `beforeRendering` to `afterRendering`. Growth = private bytes at the end minus before the changing frames (MB).

### Summary (warm us/glyph at 2,000 glyphs, run 1 / run 2)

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

### Tables (all rows, `run 1 / run 2`)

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


### Commands for task 2 (profile on x64, a person starts it)

Goal: the hot function path of the Curve render phase (`beforeRendering` to `afterRendering`, 28-30 us per glyph) and of polish and node build, for Text and RICH_TEXT, with Distance as the contrast. The bench is a standalone program (no vvvv) that runs long enough to attach to. The same steps work on arm64 (`win-arm64`, `msvc2022_arm64`).

1. **Prerequisites (x64 workstation).** Qt 6.12 x64 and its debug symbols (the Curve code is in Qt's QtQuick, so the Qt PDBs are needed to name its functions): `tools/setup-qt.ps1 -Rid win-x64 -DebugSymbols`. Visual Studio x64 C++ tools.
2. **Build the bench** in a worktree of this branch (Developer PowerShell for x64, or after `vcvarsall.bat x64`):

   ```powershell
   cmake -S src/VL.Qt.Native -B build/win-x64-bench -G Ninja -DCMAKE_BUILD_TYPE=RelWithDebInfo `
     -DCMAKE_PREFIX_PATH=C:/Qt/6.12.0/msvc2022_64 -DVLQT_RID=win-x64 -DVLQT_BUILD_BENCH=ON
   cmake --build build/win-x64-bench --target vlqt-curve-bench
   ```
3. **The numbers on x64 first** (the matrix above, 2 runs, about 10 minutes; tables on stdout, CSV in `build/bench/curve-bench-x64.csv`, to be copied to `docs/research/rich-text-axes-data/x64-curve-bench.csv`):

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

   Then the report per profile, as the report step of `tools/profile.ps1` does: `dnx --yes -- ultra report --top 40 <profile>` on each profile that `$out\<case>.result.json` lists under `profiles`, redirected to `$out\<case>.report.txt` (the profile file name is what Ultra wrote for `--output`; it was not run here).
5. **Alternative without Ultra** (Windows Performance Recorder, elevated): `wpr -start CPU -filemode`, start the bench as in step 4 for 25 s, `wpr -stop "$out\text-curve-text.etl"`, open the `.etl` in Windows Performance Analyzer with the symbol path of step 4 (Trace > Configure Symbol Paths), CPU Usage (Sampled), group by Process > Stack, filter to `vlqt-curve-bench.exe`.
6. **What to read from the profiles** (task 3 needs the function level): in the render-phase call tree, the share of the functions under the Curve glyph node (search the report for `Curve`: `QSGCurveGlyphNode`, `QSGCurveProcessor`, glyph outline and atlas functions) against the rest (RHI command recording, buffer upload, allocation and copying of vertex data); whether the time is **per glyph occurrence** (the same letter's outline processed again each time) or per distinct glyph; the allocation functions (57 KB per glyph is a clue); and whether `text-curve-text` and `rich-curve-text` show the same functions (the numbers above say they do).
7. **First frame (static case), optional**: it costs about as much as one changed frame. To see it alone, start the bench under Ultra from its start: `dnx --yes -- ultra profile --duration 8 --output "$out\first-curve" -- $exe --element text --render curve --change none --glyphs 2000 --frames 2 --floor-frames 2 --max-seconds 8`. Untested: a window started that way may not be exposed (see `tools/profiling/README.md`); the profile of the changing text contains the same node build anyway.
