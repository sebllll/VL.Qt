# VL.Qt

[![License](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
[![NuGet](https://badgen.net/nuget/v/VL.Qt?label=NuGet&color=blue)](https://www.nuget.org/packages/VL.Qt/)
[![Build](https://github.com/sebllll/VL.Qt/actions/workflows/build.yml/badge.svg?branch=develop)](https://github.com/sebllll/VL.Qt/actions/workflows/build.yml)
![Windows](https://img.shields.io/badge/Windows-x64%20%7C%20ARM64-blue)
![Linux](https://img.shields.io/badge/Linux-x64%20%7C%20ARM64-blue)

Qt Quick for [vvvv gamma](https://visualprogramming.net), the visual live-programming environment for .NET. You patch a tree of elements (shapes, text, images, video, widgets), VL.Qt hands it to Qt Quick and shows it in a Qt window. Made for 2D motion graphics, typography, layout and interactive UI.

**Contents:** [Features](#features) · [Install](#install) · [A short tour](#a-short-tour) · [Platforms](#platforms) · [How it works](#how-it-works) · [Compared to Qt Bridge](#compared-to-qt-bridge-for-c) · [Contributing](#contributing) · [License](#license)

## Features

| | |
|---|---|
| [**Elements**](docs/help-patches.md#basics) | Rectangle, Circle, Text, Image, Video, Group, Row, Column, Grid, Flow, ShaderEffect, QmlElement, Labeled; the same element can be placed several times in the tree |
| [**Paths**](docs/shapes.md) | Line, Polyline, Polygon and Path elements with fill and stroke, Bezier and spline generators, a `Qt.Paths` builder chain |
| [**Text**](docs/text.md) | one `TextStyle` for `Text` and widgets with variable font axes and OpenType features; HTML with a style sheet per role (bold, headings, code, links); rich text chained from `Span` and `Paragraph`; clickable links; three render types |
| [**Layout**](docs/coordinates.md#layout) | automatic sizing and spacing with Row/Column, Grid and Flow (wrapping), also fed with a spread of elements; containers Frame, Pane, GroupBox, Page, ScrollView and SplitView (experimental) |
| [**Widgets**](docs/help-patches.md#widgets-and-styles) | Button, RoundButton, ToolButton, DelayButton, CheckBox, RadioButton, Switch, Slider (Float), RangeSlider, Dial (Float), TextField, TextArea, SpinBox, ComboBox, Tumbler, ProgressBar, BusyIndicator, PageIndicator, TabBar, SwipeView, StackView, Drawer, Popup, Dialog, ToolTip, Menu, MenuItem, MenuBar, MenuSeparator, ToolSeparator, ItemDelegate, CheckDelegate, RadioDelegate, SwitchDelegate, SwipeDelegate, FileDialog, FolderDialog, ColorDialog, FontDialog, MessageDialog, with value channels |
| [**Item views**](docs/item-views.md) | ListView, GridView, TableView and TreeView with header views and FlattenTree: only the rows in view are built, the patch inside the region describes one row, current index, selection and expanded rows come back as pins (experimental) |
| [**Styles**](docs/styles.md) | own base style VLQt, `Style` pin on widgets and Group, Dark/Light presets, `IStylable` for self-patched widgets |
| [**Interaction**](docs/help-patches.md#interaction) | hover, press, click and pointer position as channels on every element; drag, mouse wheel, multitouch, keys, links in text |
| [**Images**](docs/images.md) | LoadImage (Async), ToQtImage from other libraries, VideoSourceToQtImage, Snapshot of any element as `IImage`, FileWriter (Element) saves any element as PNG/JPG |
| [**Video**](docs/help-patches.md#images-and-video) | play/pause, loop, rate, volume; the sound as VL.Audio signals with [`VL.Qt.Audio`](docs/video-audio.md) |
| [**Effects**](docs/effects-and-shaders.md#effects) | `Effect` pin on every element: Blur, DropShadow, ColorAdjust, Colorize, Mask, Glow and more, plus your own filter shaders as chain nodes |
| [**Shaders**](docs/effects-and-shaders.md#shaders) | ShaderEffect with GLSL in a string pin; every `.frag` file in a `qtshaders/` folder becomes a node with one pin per uniform |
| [**Stride**](docs/stride.md) | `QtTexture` renders an element tree into a Stride `Texture` on the GPU, `QtRenderer` draws it as a layer (package `VL.Qt.Stride`, Windows only, experimental) |
| [**QML**](docs/user-qml.md) | QmlElement loads your own `.qml` file; every `.qml` file in a `qml/` folder becomes a node (experimental) |
| [**Animation**](docs/contributing/architecture.md#timing-and-animation) | driven by vvvv's `IFrameClock`, so scrubbing and pausing are deterministic |
| [**Window**](docs/help-patches.md#window-and-diagnostics) | WindowSettings node (Icon, Bounds), Title, Borderless, Fullscreen, Save Bounds, VSync on by default |
| [**Export**](docs/export.md) | standalone apps with the vvvv exporter or `tools/vvvvc.ps1`; [Linux](docs/linux.md) as a console export with its own Qt window |
| [**Tooltips**](docs/tooltips.md) | hovering a link with `Element` or `QtImage` in the vvvv editor shows a preview image |
| [**Diagnostics**](docs/diagnostics.md) | `F2` perfmeter, `F5` stats panel, `Debug` pin for a layout overlay; Qt errors show up at the node and in the vvvv Log window |

## Install

VL.Qt needs vvvv gamma 8.x (preview) on .NET 10 and is on [nuget.org](https://www.nuget.org/packages/VL.Qt/). In vvvv, open the **References** of your document, switch to **Browse Packs**, search for `VL.Qt` and click **Add**. Then open the help patches from the Help Browser (F1); each shows one topic, the list is in [Help patches](docs/help-patches.md).

<img src="docs/images/install-browse-packs.png" width="820" alt="vvvv References window, Browse Packs: the package VL.Qt with the Add button">

- `VL.Qt.Stride` (Windows only, depends on `VL.Qt`, same version): the nodes `QtTexture` and `QtRenderer` for Stride, see [Qt in Stride](docs/stride.md).
- `VL.Qt.Audio` (Windows only, depends on `VL.Qt` of the same version and on `VL.Audio`): the node `Video (VL.Audio)`, see [Video sound through VL.Audio](docs/video-audio.md). `Video` of VL.Qt is unchanged and plays through Qt's own audio output.
- The packages are also attached to the [GitHub releases](https://github.com/sebllll/VL.Qt/releases). To build them yourself, see [Development](docs/contributing/development.md).

## A short tour

<details>
<summary><b>Text and typography</b></summary>

`Text` shows plain text, HTML or a rich text that you chain together in the patch:

- **One style.** `TextStyle` sets font, size, weight, color, spacing, underline, variable font axes (`FontAxis`, for example `wght` 650) and OpenType features (`FontFeature`, for example `ss01`). The same `TextStyle` styles the text of widgets. Animating one axis is cheap.
- **HTML.** With `Format` = `Html`, `<b>`, headings, lists and links work inside one text; `TextStyleSheet` gives each role (`Strong`, `H1`, `Code`, `Link` …) a look of its own.
- **Rich text without HTML.** `Paragraph`, `Span` and `LineBreak` build a text where every span has its own style, role or link.
- **Links.** The `Link` node at `Interaction` reports the link under the mouse and every click; the patch decides what happens.
- **Render type.** `DistanceField` for animated text, `Curve` for sharp outlines of very large text, `Native` for small, still labels.

Start with `HowTo Style Text`, `HowTo Show HTML Text` and `HowTo Build Rich Text`. More: [Text](docs/text.md).

</details>

<details>
<summary><b>Layout</b></summary>

`Row` and `Column` stack elements, `Grid` puts them into cells and `Flow` wraps them into lines (category `Qt.Elements.Layout`); each has a Spectral variant that takes a spread of elements. Sizes come from the content, alignment and spacing are pins. The containers `Frame`, `Pane`, `GroupBox`, `Page`, `ScrollView` and `SplitView` (experimental) frame, scroll or split their content in the look of the widgets.

<img src="docs/images/grid-flow.png" width="820" alt="Grid (Spectral) with twelve tiles in four columns, Flow (Spectral) with tags of different widths wrapped into centered lines; Debug on shows the spacing">

Start with `HowTo Layout with Row and Column` and `HowTo Layout a Spread with Grid and Flow (Spectral)`. More: [Coordinates and layout](docs/coordinates.md#layout).

</details>

<details>
<summary><b>Shapes and paths</b></summary>

`Line`, `Polyline` and `Polygon` draw point lists; `Path` draws anything you build with the `Qt.Paths` chain, with fill, stroke, trim and a fill rule. Bezier and spline nodes turn a few points into a smooth curve.

<img src="docs/images/paths-path.png" width="820" alt="Path elements: a filled and stroked triangle, an open curve, and two rounded squares with a circular hole, one filled with the even-odd rule">

Start with `HowTo Draw a Path` and `HowTo Draw Splines`. More: [Shapes and paths](docs/shapes.md).

</details>

<details>
<summary><b>Widgets and styles</b></summary>

All widgets are drawn in VL.Qt's own base style VLQt, the same on Windows and Linux. A `Style` pin on every widget and every Group changes it; a Group passes its style to everything inside.

<img src="docs/images/styles.png" width="820" alt="The same widgets in the VLQt base style and in a light style">

Start with `HowTo Style a Widget`. More: [Styles](docs/styles.md).

</details>

<details>
<summary><b>Images and video</b></summary>

A loaded image is uploaded to the GPU once and can be shown by any number of `Image` elements. `ToQtImage` takes an `IImage` from other libraries, `Snapshot` and `FileWriter (Element)` go the other way.

<img src="docs/images/images.png" width="820" alt="One image drawn in the four fill modes Stretch, Fit, Crop and Tile">

Start with `HowTo Draw an Image` and `HowTo Play a Video`. More: [Images](docs/images.md).

</details>

<details>
<summary><b>Effects</b></summary>

Every element has an `Effect` pin. Chain the nodes of `Qt.Effects` to it; they run in data flow order, like TextureFX in Stride.

<img src="docs/images/effects-basic.png" width="820" alt="Blur, DropShadow, ColorAdjust, Colorize and Mask on the same element">

Start with `HowTo Chain Effects`. More: [Effects](docs/effects-and-shaders.md#effects).

</details>

<details>
<summary><b>Own shaders and QML</b></summary>

Every `.frag` file in a `qtshaders/` folder next to the patch becomes a node with one pin per uniform, and every `.qml` file in a `qml/` folder becomes a node with one pin per property. Save the file and the node updates while vvvv runs.

<table>
<tr>
<td align="center"><img src="docs/images/shader-nodes-from-files.png" width="400" alt="Help patch 'HowTo Create Shader Nodes from Files': two shader nodes generated from .frag files, the Qt window and the shader source"><br>Shader nodes from <code>.frag</code> files</td>
<td align="center"><img src="docs/images/qml-node-factory.png" width="400" alt="Help patch 'HowTo Create QML Nodes from Files': the node Gauge generated from Gauge.qml, the Qt window and the QML source"><br>QML nodes from <code>.qml</code> files</td>
</tr>
</table>

More: [Shaders](docs/effects-and-shaders.md#shaders), [QML files as elements](docs/user-qml.md).

</details>

<details>
<summary><b>Qt in Stride</b></summary>

`QtRenderer` draws an element tree as a layer into a Stride scene, with mouse, touch and keyboard input; `QtTexture` renders it into a Stride texture for TextureFX or a mesh. Windows only, experimental.

<img src="docs/images/qtrenderer-vs-qt-window.png" width="820" alt="QtRenderer in a Stride window (top) and the same elements in a Qt window (bottom right)">

Start with `HowTo Draw Qt in a Stride Scene`. More: [Qt in Stride](docs/stride.md).

</details>

<details>
<summary><b>Diagnostics</b></summary>

Press `F2` or `F5` in a Qt window for the perfmeter and the stats panel; the `Debug` pin of every element draws a layout overlay.

<table>
<tr>
<td valign="top"><b>F2</b> perfmeter<br><img src="docs/images/perf-f2-meter.png" width="300" alt="F2 meter"></td>
<td valign="top"><b>F5</b> stats panel<br><img src="docs/images/perf-f5-summary.png" width="300" alt="F5 Summary page"></td>
<td valign="top"><b>Debug</b> pin<br><img src="docs/images/debug-overlay.png" width="300" alt="Debug overlay: frames, padding, spacing, text baseline"></td>
</tr>
</table>

More: [Diagnostics](docs/diagnostics.md).

</details>

## Platforms

| Platform | Status | Notes |
|---|---|---|
| Windows x64 | ✅ | CI-built |
| Windows ARM64 | ✅ | CI-built on a native arm64 runner |
| Linux x64 | ✅ | console export with a Qt-owned window (kiosk-style); tested under WSL2 with WSLg |
| Linux ARM64 | ✅ | same as x64; tested under WSL2 with WSLg |

vvvv exports only console apps on Linux, without Stride/Skia, so VL.Qt opens its own Qt window there. A native X11 or Wayland desktop and a Raspberry Pi are not tested yet. Export, WSL setup, fonts and known problems: [Linux](docs/linux.md).

## How it works

Your patch builds an element tree each frame; a reconciler compares it with what Qt already has and sends only the changes to QtNative, the C++ layer that owns Qt Quick. Input comes back to the patch as channels.

```mermaid
flowchart LR
    patch[Patch] --> tree[Element tree] --> rec[Reconciler<br>diff] --> native[QtNative<br>C++] --> qt[Qt Quick<br>window or texture]
    qt -. events .-> patch
```

vvvv's `IFrameClock` is the single time source, so scrubbing and pausing are deterministic. More: [Architecture](docs/contributing/architecture.md).

## Compared to Qt Bridge for C#

[Qt Bridge for C#](https://www.qt.io/development/qt-framework/qt-bridges/csharp-gui) (beta, by The Qt Company) and VL.Qt both bring Qt Quick to .NET, but from opposite sides:

| | Qt Bridge for C# | VL.Qt |
|---|---|---|
| UI written in | QML files | the vvvv patch (element tree) |
| C# is | the backend (view models, data models) | what builds the element tree |
| Main loop and time | owned by Qt | owned by vvvv (`IFrameClock`, deterministic) |
| Glue between C# and Qt | generated at build time, needs a C++ toolchain | prebuilt QtNative, no toolchain needed |
| Made for | desktop apps with a QML front end | live-patched 2D motion graphics, typography and interactive UI |

The two do not mix in one process: Qt allows one application object per process, and each of them runs it in its own loop. Details: [design note](docs/design/qt-bridge.md).

## Contributing

Contributions are welcome: see [CONTRIBUTING.md](CONTRIBUTING.md) for the workflow and the Contributor License Agreement, and [CONTRIBUTORS.md](CONTRIBUTORS.md) for the people who contributed.
To build from source, run the tests or add an element, start at [Development](docs/contributing/development.md) and the [documentation index](docs/README.md); coding agents also read [AGENTS.md](AGENTS.md).

## License

VL.Qt is licensed under the [MIT License](LICENSE) and free to use.

**In short:** You may use, change and sell VL.Qt and what you build with it, also in closed-source commercial projects. You must keep the copyright notice from [LICENSE](LICENSE) and ship the Qt/FFmpeg license texts with your app; you may not modify the Qt/FFmpeg libraries or stop users from replacing them. There is no warranty.

**vvvv:** The MIT license covers VL.Qt only. vvvv gamma has its own license: free for evaluation, non-commercial use and open-source projects; any commercial use needs a per-developer license. See [vvvv licensing](https://vvvv.org/licensing/).

The package ships Qt (LGPL-3.0) and FFmpeg (LGPL-2.1-or-later) as unmodified libraries. If you export an application, ship their license texts from [LICENSES/](LICENSES/) and keep the DLLs unmodified and replaceable. Details and component list: [LICENSES.md](LICENSES.md). Codec patents (H.264/HEVC) and LGPL duties for locked-down devices are your responsibility, see the [notes for users](LICENSES.md#notes-for-users).

Qt® is a registered trademark of The Qt Company Ltd. and its subsidiaries. VL.Qt is an independent project and not affiliated with The Qt Company.
