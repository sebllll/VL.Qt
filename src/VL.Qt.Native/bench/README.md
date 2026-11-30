# vlqt-axis-bench and vlqt-curve-bench

Two standalone benches of Qt's text for the rich-text plan. **`vlqt-axis-bench`** measures animated variable-font axes (package 01: `docs/plans/rich-text/01_axis-measurement.md`); **`vlqt-curve-bench`** measures the per-glyph cost of `Render Type = Curve` against Distance for the two text elements (package 10, [below](#vlqt-curve-bench)). Neither is part of `vlqt.dll`, deployed to `runtimes/` or packed; the CMake targets exist only with `-DVLQT_BUILD_BENCH=ON` (off by default). `bench_common.h` holds what both share (statistics, process memory, word list, CSV).

The rest of this part is about `vlqt-axis-bench`.

## What it measures

The path the rich-text element (package 06) will use: a `QQuickItem` that owns a `QTextDocument` and draws it with `QSGTextNode::addTextDocument`, Qt's `basic` render loop (set by the program), D3D11 on Windows, a real GPU. The program refuses to run on a software rasterizer (`--allow-software` overrides). The window is a tool window far outside the desktop (`--visible` puts it at 0,0); it still renders and presents.

- Font: Roboto Flex (SIL OFL 1.1, `assets/OFL.txt`; no Reserved Font Name), the variable TTF of `ofl/robotoflex` in `google/fonts`.
- Document: `--words` (2000) words in `--spans` (20) paragraphs, 22 px, 1280 px wide; about 13,000 glyphs.
- Animation: `wght` 100..1000 as a triangle wave, `--sweep-frames` (240) frames per full period, frame based so runs stay comparable at any frame rate. The value is quantized (`--quant`); a font instance is applied to the document **only when the quantized value changes** (change detection as in level 1 of `docs/research/rich-text-axes.md`), through `QTextCharFormat::setFontVariableAxes` on the animated range; the document default font carries `wght=400` via `QFont::setVariableAxis`.
- Mode `whole`: the whole document is animated. Mode `span`: 1 of the 20 paragraphs (`--animated-span`, 7) is animated, the others stay at 400.
- Render type `distance` is `QSGTextNode::QtRendering` (distance field), `curve` is `CurveRendering`.
- Swap interval 0 by default (`--vsync` for 1): the frame time is then the work, not the display refresh.

A start-up check lays out a one-line probe at `wght` 100 and 1000 and aborts if the widths do not differ (axis not applied).

## Columns of a run

| Column | Meaning |
|---|---|
| `layout_ms_*` | Applying the format to the range plus forcing the document layout (`QTextDocument::size()`), per frame whose quantized value changed. |
| `node_ms_*` | `updatePaintNode`: `clear()` + `addTextDocument`, where Qt builds the glyph nodes and fills its glyph cache; same frames as layout. |
| `render_ms_*` | `beforeRendering` to `afterRendering`, per frame (GPU command recording, glyph cache texture upload; not the GPU execution time). |
| `frame_ms_*` | `frameSwapped` to `frameSwapped`, per frame. With swap interval 0 this includes the back pressure of the GPU. `median`, `p99`, `max`. |
| `warm_*` | Same statistics for the frames after the first full sweep (all instances of the sweep seen once). Empty if the run is shorter than a sweep: give `--duration` enough time, the frame rate can be low. |
| `first_node_ms`, `first_frame_ms`, `private_mb_first_frame` | The first frame, before the run starts: node build of the whole document, time from `show()` to the first swap, private bytes after it. |
| `cold_*`, `recur_*` | The statistics over the frames that changed the axis, split by whether the quantized value was new in this run (**cold**: new font instance) or had been used before (**recur**: instance in the cache). A triangle sweep revisits values on its way back. Compare them to see what a cache hit saves. |
| `distinct_instances` | Number of distinct quantized values reached = font instances created. |
| `font_engines_start/end/max` | Font engines in Qt's `QFontCache` (private API `qfont_p.h`) of the GUI/render thread: one per font instance in use. It is evicted by cost, so it plateaus and does not equal `distinct_instances`. |
| `private_mb_start/end` | Private bytes of the process. |
| `glyphs`, `animated_glyphs` | Non-space characters of the document and of the animated range. |
| `gpu`, `backend`, `gpu_type`, `arch`, `qt` | Adapter (`gpu_type` 0 = unknown, 1 = integrated, 2 = discrete, 3 = virtual, 4 = CPU), RHI backend, CPU architecture, Qt version. |

**Glyph cache growth, proxy.** The distance-field glyph cache and the curve glyph atlas are not reachable without private Quick headers that this Qt install does not ship, so growth is shown by the two proxies above: engines in the font cache and private bytes of the process. Private bytes also contain the document, the nodes and driver memory, so read them as an upper bound that grows with the number of instances; on an integrated GPU the texture memory is in them as well.

## Build

Needs Qt 6.12 (as the main build) and the C++ tools of Visual Studio. Configure the top-level project with the option; build only the bench target (it does not need `vlqt`):

```powershell
# in a "Developer PowerShell" / after vcvarsall.bat <arm64|x64>
cmake -S src/VL.Qt.Native -B build/win-arm64-bench -G Ninja -DCMAKE_BUILD_TYPE=RelWithDebInfo `
  -DCMAKE_PREFIX_PATH=C:/Qt/6.12.0/msvc2022_arm64 -DVLQT_RID=win-arm64 -DVLQT_BUILD_BENCH=ON
cmake --build build/win-arm64-bench --target vlqt-axis-bench vlqt-curve-bench
```

The exe lands in `build/<dir>/bench/` with the Qt DLLs and the platform plugin (`windeployqt` as post-build step). With the option off, the plain build (`tools/build-native.ps1`, `tools/build.ps1`) is unchanged. The default font path is the `assets/` folder of the source tree; `--font` overrides it.

## Run

```powershell
build\win-arm64-bench\bench\vlqt-axis-bench.exe --mode span --quant 5 --render distance --duration 30
src\VL.Qt.Native\bench\run-matrix.ps1 -Smoke        # all 12 combinations, 4 s each: proves that every combination runs
src\VL.Qt.Native\bench\run-matrix.ps1               # all 12 combinations, 30 s each, rows in build/bench/axis-bench-<arch>.csv
```

| Switch | Default | |
|---|---|---|
| `--mode whole\|span` | whole | animated range |
| `--quant <units>` | 5 | quantization of `wght`; 1, 5, 25 are planned |
| `--render distance\|curve` | distance | render type |
| `--duration <s>` | 30 | run time |
| `--sweep-frames <n>` | 240 | frames per full sweep |
| `--words`, `--spans`, `--animated-span`, `--font-size`, `--size WxH` | 2000, 20, 7, 22, 1280x720 | document and window |
| `--csv <file>` | | append one row (header if the file is new) |
| `--json <file>` | | write the record |
| `--frames-csv <file>` | | one row per frame |
| `--range <min,max>` | 100,1000 | range of the `wght` sweep (a narrow range makes a sweep short, so values recur sooner) |
| `--static` | | never change the axis: reference run of the static document |
| `--vsync`, `--visible`, `--allow-software` | | see above |

One JSON record is always printed on stdout. Exit codes: 2 = bad option or setup, 3 = software rasterizer, 4 = no frame within 15 s (window not exposed).

On the arm64 notebook (~55 % background CPU load) repeat a run once before a slow number counts: `run-matrix.ps1 -Repeat 2`.

## vlqt-curve-bench

Package 01 found that a Curve text node costs about 26-35 us and 60 KB per glyph on every rebuild. This bench measures that per glyph for the two text elements, built the way QtNative builds them: `--element text` is a `QQuickText` created as `elements/type_text.cpp` does (the TEXT element); `--element rich` is the `RichTextItem` of `elements/rich_text_item.cpp` (the RICH_TEXT element), **compiled into the bench unchanged** (the bench stubs the two functions it takes from `text_style.cpp`). Same window, render loop, font and refusal of a software rasterizer as `vlqt-axis-bench`; the text is wrapped at 1280 px, 22 px Roboto Flex, with exactly `--glyphs` non-space characters.

Cases (`--change`): `text` (every frame a new text of the same glyph count, `setText`), `axis` (every frame a new `wght` value, a font instance per value: `QQuickText::setFont` / `RichTextItem::setPinFont`; the sweep `--range 100,400` in steps of `--quant 5` creates an instance per frame in its first, upward half and reuses them afterwards), `none` (static text). `--format plain|html` selects the format of the RICH_TEXT (Html is its default).

A run measures, in order: the **first frame** (the node of the whole text is built once; time since `show()` and private bytes after it), `--floor-frames` (60) **unchanged frames** (the floor of the loop, about 6 ms here), then `--frames` (240) **changing frames**. Columns of the JSON/CSV record:

| Column | Meaning |
|---|---|
| `first_frame_ms`, `first_pre_ms`, `first_sync_ms`, `first_render_ms`, `private_mb_first_frame` | The first frame: total, polish + loop, node build (`updatePaintNode`), render phase; private bytes after it (`private_mb_start` is before `show()`; the window and driver cost about 45 MB). |
| `floor_*` | The unchanged frames: `frame` (frameSwapped to frameSwapped), `set` (the setters), `pre` (end of the setters to `beforeSynchronizing`: polish/layout and the loop), `sync` (`updatePaintNode`), `render` (`beforeRendering` to `afterRendering`; Curve builds its glyph geometry lazily, so its work shows up here). |
| `*_median`, `*_p99`, `*_max` | The same columns over all changing frames; `warm_*` over their second half (every value and glyph shape seen once), `cold_*` over the first frames (axis: the upward half of the sweep, every value is new; text: the first cycle of texts). |
| `us_per_glyph`, `cold_us_per_glyph` | (warm or cold `frame_ms_median` - `floor_frame_ms_median`) * 1000 / `glyphs`: the cost per glyph of a changing frame above the floor. |
| `first_frame_us_per_glyph`, `kb_per_glyph_first`, `kb_per_glyph_end` | The first frame above the floor, and the private bytes after the first frame / at the end above the start, per glyph. The window and the driver are in them: `run-curve.ps1` subtracts a 10-glyph run. |

```powershell
build\win-arm64-bench\bench\vlqt-curve-bench.exe --element rich --render curve --change text --glyphs 1000 --csv build\bench\x.csv
src\VL.Qt.Native\bench\run-curve.ps1 -Smoke                 # every combination at 100 and 300 glyphs, 30 frames
src\VL.Qt.Native\bench\run-curve.ps1 -Repeat 2              # the matrix (Text and RICH_TEXT x Distance and Curve x text/axis/static x 100/300/1000/2000 glyphs); CSV in build/bench/curve-bench-<arch>.csv, tables on stdout
src\VL.Qt.Native\bench\run-curve.ps1 -TableOnly -Csv <csv>  # the markdown tables only
```

| Switch | Default | |
|---|---|---|
| `--element text\|rich` | text | which element |
| `--render distance\|curve` | curve | render type |
| `--change text\|axis\|none` | text | what changes on every frame |
| `--format html\|plain` | html | RICH_TEXT only |
| `--glyphs <n>` | 1000 | non-space characters |
| `--frames <n>`, `--floor-frames <n>`, `--max-seconds <s>` | 240, 60, 90 | changing frames, unchanged frames, cap of the changing phase |
| `--font-size`, `--size WxH`, `--quant`, `--range`, `--font` | 22, 1280x720, 5, 100,400 | as in `vlqt-axis-bench` |
| `--csv`, `--json`, `--vsync`, `--visible`, `--allow-software` | | as in `vlqt-axis-bench` |

Exit codes as `vlqt-axis-bench` (2 bad option, 3 software rasterizer, 4 no frame within 15 s). For a profile, run it long (`--frames 100000 --max-seconds 40`) and attach to the process: see the package 10 section of `docs/research/rich-text-axes.md`.
