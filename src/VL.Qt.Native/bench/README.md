# vlqt-axis-bench

Standalone bench of animated variable-font axes with Qt's text (rich-text plan, package 01: `docs/plans/rich-text/01_axis-measurement.md`). It is **not** part of `vlqt.dll`, is never deployed to `runtimes/` and never packed; the CMake target exists only with `-DVLQT_BUILD_BENCH=ON` (off by default).

## What it measures

The path the rich-text element (package 06) will use: a `QQuickItem` that owns a `QTextDocument` and draws it with `QSGTextNode::addTextDocument`, Qt's `basic` render loop (set by the program), D3D11 on Windows, a real GPU. The program refuses to run on a software rasterizer (`--allow-software` overrides). The window is a tool window far outside the desktop (`--visible` puts it at 0,0); it still renders and presents.

- Font: Roboto Flex (SIL OFL 1.1, `assets/OFL.txt`; no Reserved Font Name), the variable TTF of `ofl/robotoflex` in `google/fonts`.
- Document: `--words` (2000) words in `--spans` (20) paragraphs, 22 px, 1280 px wide; about 13,000 glyphs.
- Animation: `wght` 100..1000 as a triangle wave, `--sweep-frames` (240) frames per full period, frame based so runs stay comparable at any frame rate. The value is quantized (`--quant`); a font instance is applied to the document **only when the quantized value changes** (change detection as in level 1 of `docs/topics/rich-text.md`), through `QTextCharFormat::setFontVariableAxes` on the animated range; the document default font carries `wght=400` via `QFont::setVariableAxis`.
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
cmake --build build/win-arm64-bench --target vlqt-axis-bench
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
