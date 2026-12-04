# Help patches

The help patches in `help/Qt/` show one topic each; open them from the vvvv Help Browser (F1). The Browser groups them in topics, set in [`help/Help.xml`](../help/Help.xml); the patches of the companion packages `VL.Qt.Stride` and `VL.Qt.Audio` (in `VL.Qt.Stride/help/`, `VL.Qt.Audio/help/`) are listed in [`VL.Qt.Stride/help/Help.xml`](../VL.Qt.Stride/help/Help.xml) and [`VL.Qt.Audio/help/Help.xml`](../VL.Qt.Audio/help/Help.xml).

How to write and register a help patch: [Writing help patches](contributing/help-patches.md).

## Basics

- `HowTo Draw a Rectangle` — basic shapes, colors, radius
- `HowTo Draw a Circle` — Circle element
- `HowTo Draw a Line` — Line element: drag both end points in the Renderer; Cap, Trim Start and Trim End
- `HowTo Draw a Polyline` — open or closed point list with draggable corners, caps and joins
- `HowTo Draw a Polygon` — filled point list with draggable corners, fill rule on a self-intersecting polygon
- `HowTo Build a Path` — Qt.Paths builder chain (MoveTo, LineTo, CubicTo, Close, a Relative variant, two ArcTo forms, AddRoundRect) drawn with Path; every position and parameter is an IOBox at its pin
- `HowTo Draw a Path` — Path element: fill and stroke, Trim Start and Trim End, Fill Rule EvenOdd on a path with a hole
- `HowTo Draw a Bezier Curve with Handles` — Bezier (Handles): drag anchors and handle ends; Handle Modes switches between Free, Mirrored and Aligned
- `HowTo Draw Splines` — Spline (CatmullRom) with Alpha 0, 0.5 and 1 and Spline (BSpline) on the same draggable points, the control polygon drawn with Polyline
- `HowTo Group Elements` — grouping, nesting, transforms
- `HowTo Reuse an Element` — one element at several places of the tree, Interaction per place
- `HowTo Choose a Space` — the `Space` pin: origin and unit of Normalized, DIP, DIPTopLeft and PixelTopLeft
- `HowTo Antialias Edges` — `Multisample Count` of the Renderer: None, X2, X4, X8 and what each costs

## Text

- `HowTo Draw Text` — typography, font families, alignment, wrapping
- `HowTo Use custom fonts` — `LoadFont` with a font file shipped next to the patch
- `HowTo Measure Text` — measured size of text
- `HowTo Choose a Text Render Type` — `Render Type` DistanceField, Curve and Native side by side, scaled up with a Zoom pad
- `HowTo Style Text` — `Style` pin with `TextStyle`: cascade over the pins of Text, animated `wght` axis (`FontAxis`) and an OpenType feature (`FontFeature`), in the variable font Roboto Flex (`help/Qt/fonts`, loaded with `LoadFont`)
- `HowTo Show HTML Text` — `Format` = `Html`: bold, italic, heading and list in one `Text`, wrapped, and with `Autofit`
- `HowTo Style HTML Roles` — `Text Style Sheet` pin with `TextStyleSheet`: one `TextStyle` each for Strong, H1, Code and Link of an HTML text in Roboto Flex (loaded with `LoadFont`)
- `HowTo Build Rich Text` — `Rich Text` pin: a chain of `Paragraph` (H1), `Span`, `LineBreak` and a `Span` with a link, one span with an animated `wght` axis, and a `TextStyleSheet` for the link, in Roboto Flex (loaded with `LoadFont`)
- `HowTo React to Links` — `Link` interaction node: `Hovered Link` and `On Link Click` of a `Text` with `Format` = `Html` (a tags) and of a `Rich Text` chain (`Span` with `Link`), with the last address and a click counter

## Layout

- `HowTo Layout with Row and Column` — auto-layout with spacing and padding
- `HowTo Layout a Spread with Row and Column (Spectral)` — Row/Column fed with a spread of elements
- `HowTo Layout with Grid and Flow` — cells with columns and rows, wrapping lines with alignment
- `HowTo Layout a Spread with Grid and Flow (Spectral)` — keypad/gallery and tag cloud from a spread of elements
- `HowTo Label an Element` — label left or above any element, shared Label Width for aligned panels
- `HowTo Frame Content` — Frame, Pane and GroupBox around one content Column: Padding, Title, with and without a border
- `HowTo Build a Page` — Page with Header, content and Footer; a page with only a footer and a Padding
- `HowTo Scroll Content` — ScrollView with a Scroll Position channel, Value and Has Changed; bar policies per axis and the Indicator kind
- `HowTo Split an Area` — SplitView with a Sizes channel and horizontal panes, a vertical one with natural sizes

## Interaction

- `HowTo React to Hover and Click` — interaction channels, pointer position
- `HowTo Track the Pointer` — Point node, hover position vs. pressed position
- `HowTo Drag an Element` — move an element with the pointer
- `HowTo Use the Mouse Wheel` — Wheel node, zoom via the Value channel, reset
- `HowTo Pinch to Zoom and Rotate` — two-finger pinch and rotate
- `HowTo Use Touch Points` — all touch points, pen and finger apart
- `HowTo React to Keys` — Key node: arrow keys that move an element (`Pressed Keys`), a key per cue (`On Key Down`), a shortcut (Control + S), `Focus` and `Is Focused`
- `HowTo Stack Interactive Elements` — the topmost element wins hover and click, elements without an Interaction node let input through

## Widgets and Styles

- `HowTo Use a Button` — click as Bang and channel
- `HowTo Use a CheckBox and a Switch`, `HowTo Use a Slider`, `HowTo Use a TextField`, `HowTo Use a SpinBox` — input widgets with value channels
- `HowTo Choose with RadioButtons` — one choice out of several: the radios of a group share one Channel and each has its own Index
- `HowTo Use a RoundButton, a ToolButton and a DelayButton` — round and flat push buttons, and a button that fires after a hold, with Progress
- `HowTo Set values with Dial and RangeSlider` — a rotary knob and a two-handle range slider: Min, Max, Step, Wrap, Input Mode, Orientation, the range as a Vector2
- `HowTo Choose from a list with ComboBox and Tumbler` — Items as a Spread of strings, the chosen index as Channel and Value, Selected Item as text
- `HowTo Enter several lines with TextArea` — multi-line text with Wrap, Editable and Placeholder; the text counts when the area loses focus
- `HowTo Show progress with ProgressBar and BusyIndicator` — a bar with Value, From and To, the indeterminate busy animation, and a spinner with Running; display only
- `HowTo Show pages with PageIndicator` — dots for Count pages, the index as Channel and Value, Interactive for clicks, Has Changed, Enabled
- `HowTo Navigate Pages with TabBar and SwipeView` — tabs (TabButton) and swipeable pages on one Current Index channel, Interactive, Orientation, Value and Has Changed
- `HowTo Step through Pages with StackView` — pages pushed and popped by the index, driven by Next and Back buttons and a CounterClamp
- `HowTo Open a Drawer` — a side panel on an Open channel shared with a CheckBox, Edge, Modal and Interactive
- `HowTo Show a ToolTip` — a hint on a Button and a Rectangle through the Interaction pin: Text, Delay, Timeout, and Visible as a channel shared with a pad
- `HowTo Show a Long List with ListView` — experimental: 10 000 numbers in a ListView whose region builds one Button per row; Slot Count shows that only the rows in view run, Current Index and Selection channels
- `HowTo Show a Table with TableView` — experimental: a TableView of numbers, one per cell in 4 columns, with a HorizontalHeaderView above and a VerticalHeaderView beside it; Column Widths, a Button per cell, Slot Count shows that only the cells in view run, Current Index and Selection channels, Selection Behavior Row | Column selects a cross
- `HowTo Show Items in a GridView` — experimental: 10 000 numbers as the cells of a GridView, a Button per cell; Cell Size and Flow, Slot Count shows that only the cells in view run, Current Index and Selection channels
- `HowTo Show a Tree with TreeView` — experimental: an outline of 9 items (Items + Depth) in a TreeView, an ItemDelegate per row; the indicator expands and collapses, Expanded and Current Index channels, Selection Mode Extended
- `HowTo Use Delegate Widgets` — the rows of a list as standalone widgets: ItemDelegate with an icon and Highlighted, CheckDelegate and SwitchDelegate on value channels, RadioDelegates of one group on a shared channel, a SwipeDelegate with a left and a right action and its position
- `HowTo Open a Popup` — a panel that opens below a CheckBox on a shared Open channel; Escape or a click outside closes it, a modal popup that only the patch closes, Has Changed
- `HowTo Ask with a Dialog` — Ok and Cancel (and Save, Discard, Cancel) with Title and content; Result, Clicked Button and Has Changed show the answer
- `HowTo Build a Menu Bar` — a MenuBar with two Menus: MenuItems with Text, a checkable one on a Checked channel, a MenuSeparator and a submenu; Bang counted
- `HowTo Open a Menu` — a Menu outside a MenuBar opened by a CheckBox on a shared Open channel, Close Policy None, Has Changed
- `HowTo Separate Tools with a ToolSeparator` — a vertical line in a Row and a horizontal one in a Column of ToolButtons, Orientation
- `HowTo Open and Save Files` — FileDialog (Open, Save, Open Multiple, with Name Filters) and FolderDialog on an Open channel shared with a CheckBox; Path, Paths, Result and Has Changed
- `HowTo Pick a Color and a Font` — ColorDialog (Color, Show Alpha) and FontDialog; the Selected Color fills a Rectangle, the Selected Font shows in an IOBox
- `HowTo Show a Message Box` — MessageDialog with Title, Text, Informative Text, Detailed Text and Standard Buttons; Clicked Button, Result and Has Changed
- `HowTo Style a Widget` — chain style nodes into the Style pin, per state
- `HowTo Style Control Parts` — indicator and track of CheckBox/Switch/Slider, Merge with a preset
- `HowTo Style Widgets with a Group` — one style for everything inside a Group, overrides per widget
- `HowTo Read and Set Style Values` — the single setters and getters of Frame, Indicator, Track and Text (Advanced), and the nodes that read a whole part
- `HowTo Patch a Stylable Widget` — own widget (XY slider) via IStylable that follows the surrounding style

The navigation widgets (`Qt.Widgets.Navigation`: TabBar with TabButton, SwipeView, StackView, Drawer) hold the pages or the content as element inputs, like a Group. Their state is a channel pin: `Current Index` (TabBar, SwipeView, StackView) or `Open` (Drawer). An IOBox on the pin is the start value; the same channel on two widgets keeps them in step, and when the user changes it (a tab click, a swipe, an edge drag, Escape) the channel follows, so the other widgets on it follow too. `Value` is the clamped index (the open state of a Drawer) and `Has Changed` is true for one frame after a change by the user. StackView has no `Has Changed`, because only the patch moves it.

The popup widgets (`Qt.Widgets.Popup`: Popup, Dialog, ToolTip) are drawn over the whole window, above the scene. `Popup` and `Dialog` hold their content as element inputs, like a Group, and have an `Open` channel that works like the Drawer's: an IOBox is the start value, a close by the user (Escape or a click outside as the `Close Policy` says, a button of a Dialog) writes false into it, and `Value` and `Has Changed` report it. A `Popup` stands in the scene like any element and opens at its place (`Transform` and `Anchor` as in a Group), modeless by default. A `Dialog` is centered in the window and modal by default; its `Standard Buttons` are a set (Ok and Cancel by default), the optional channels `Result` (Accepted or Rejected) and `Clicked Button` receive every click, and the outputs of the same names hold the last one. Ok, Save, Yes, Retry and Ignore close it as Accepted; Cancel, Close, No, Abort, Escape and a click outside as Rejected; Apply, Reset, Discard and Help leave it open. `ToolTip` is an interaction node, not an element: it is connected to the `Interaction` pin of any element, shows its `Text` after `Delay` seconds of hover, hides after `Timeout` seconds (0: when the pointer leaves) and has an optional `Visible` channel that shows and hides it from the patch.

The menu widgets (`Qt.Widgets.Menu`: MenuBar, Menu, MenuItem) hold their entries as element inputs, like a Group. A `MenuBar` is an ordinary element in the layout whose `Input` are Menus; a `Menu` in a MenuBar is an entry of the bar and its `Title` the label, a `Menu` inside a `Menu` is a submenu, and a `Menu` anywhere else opens at its place in the tree like a Popup, with the `Open` channel and `Close Policy` of the popups. A `MenuItem` has `Text`, `Enabled`, `Checkable` and the optional `Checked` channel; `Bang` is true for one frame when it is triggered, and a trigger closes the menus. `MenuSeparator` (`Qt.Widgets.Separator`) is a line between the items of a Menu, `ToolSeparator` a line between tools in a Row or Column, turned with `Orientation`.

The system dialogs (`Qt.Widgets.Dialogs`: FileDialog, FolderDialog, ColorDialog, FontDialog, MessageDialog) are elements without size, connected to the Renderer or a Group like any element, so they know their window. They share the `Open` channel of the Dialog: a CheckBox on the same `Channel` node opens one, a close by the user writes false into it. Each shows the dialog of the system where there is one (on Windows the file and folder dialogs), else Qt's own dialog (on Windows in a window of its own); the window keeps rendering meanwhile. The choice comes out when the user accepts (`Path` and `Paths`, `Selected Color`, `Selected Font`, `Clicked Button`), a cancel keeps the last one, and `Result` (Accepted or Rejected) and `Has Changed` report every close.

See [Styles](styles.md).

## Images and Video

- `HowTo Draw an Image` — image loading, fill modes, smooth filtering
- `HowTo Preload Images` — LoadImage (Async) for a spread of files, switching without stutter
- `HowTo Use an IImage` — ToQtImage for images from other libraries (e.g. Skia)
- `HowTo Take a Snapshot` — Snapshot of an element as IImage
- `HowTo Write an Element to a File` — FileWriter (Element) and Snapshot → FileWriter: PNG/JPG files
- `HowTo Play a Video` — playback and controls
- `HowTo Show a VL.Video player in Qt` — VideoSourceToQtImage: a VL.Video source in the Image element

See [Images](images.md).

## Effects

- `HowTo Chain Effects` — Blur, DropShadow, ColorAdjust and a shader (RGBSplit) on the Effect pin: one layer per group of neighbouring merged effects, a shader node splits the group, order matters
- `HowTo Mask an Element` — any element (e.g. Text) as alpha mask, Inverted
- `HowTo Add a Glow` — Glow and InnerShadow
- `HowTo Blur An Element` — DirectionalBlur, ZoomBlur, RadialBlur
- `HowTo Displace an Element` — Displace with a ShaderEffect as map
- `HowTo Blend Elements` — Blend: an element as layer over the base, blend modes
- `HowTo Draw Trails` — `Clear` pin of the Renderer off, the alpha of `Clear Color` sets how fast the previous frame fades

See [Effects and shaders](effects-and-shaders.md).

## Shaders

- `HowTo Set a Sampler` — `Sampler` node: filter, mip filter and wrap of a texture input
- `HowTo Write a ShaderEffect` — fragment shader as GLSL string or `.qsb` file, uniforms of every type (an element as texture uniform), an element as source texture
- `HowTo Create Shader Nodes from Files` — `qtshaders/` folder, one node per `.frag`, pins from uniforms
- `HowTo Blur an Image with a Control Mask` — two chained ShaderEffects (horizontal/vertical blur), a QtImage as mask uniform

## QML

- `HowTo Use a QML file` — `QmlElement` with the sample `QmlElement Example.qml`: properties in by name, changed properties and signals out, hot reload on save
- `HowTo Create QML Nodes from Files` — `qml/` folder next to the patch: one node per `.qml` file (`Gauge`, `TrendCard`, `ProfileCard`), properties as pins, `list<…>` properties as Spread pins, signals as outputs; `ProfileCard` shows aliases, a `url` (Path), a `font` (Font node), a `date` and an enum
- `HowTo Interact with QML` — mouse and keyboard input in a `.qml` file: `Stepper` (`qml/Stepper.qml`) is a bar set by click or drag, with a visible focus, Left and Right keys; `Committed` on Enter (which also releases the focus) or on mouse release; `Value` and `Committed` come back as outputs; the renderer keeps F2, F5 to F7, F11 and Alt+Enter

See [QML files as elements](user-qml.md).

## Window and Diagnostics

- `HowTo Set a Window Icon` — `WindowSettings` node on the `Window` pin of the Renderer: icon, initial bounds, and `Apply Bounds` to move and resize the open window
- `HowTo Read the Window Bounds` — window and client bounds as outputs
- `HowTo Debug Overlay` — layout overlay via the `Debug` pin
- `HowTo Read Performance` — perf numbers as node outputs
- `HowTo Avoid Tearing` — the `VSync` pin of the Renderer: Present waits for the display refresh, a change recreates the window

See [Diagnostics](diagnostics.md).

## Stride

In `VL.Qt.Stride/help/` (package `VL.Qt.Stride`, Windows only), see [Qt in Stride](stride.md):

- `HowTo Draw Qt in a Stride Scene` — `QtRenderer`: Qt elements as a layer over a 3D scene (`RenderEntity`, `AfterScene`), input reaches Button and Slider
- `HowTo Render Qt into a Stride Texture` — `QtTexture`: a Qt scene (text, shapes) rendered offscreen into a Stride `Texture` with a transparent `Clear Color`, composed over a 3D background with `AlphaBlendPremultiplied`
- `HowTo Interact with a QtTexture` — `ToTexturePixels` feeds the window input into the scene of a `QtTexture`
- `HowTo Draw a QtTexture with Transparency` — half-transparent elements over a 3D scene, premultiplied alpha, `Format`, the same scene in a Qt window to compare
- `HowTo Render many QtTextures` — one `QtTexture` per slice of a `ForEach`, created and disposed with the spread

## Audio

In `VL.Qt.Audio/help/` (package `VL.Qt.Audio`, Windows only), see [Video sound through VL.Audio](video-audio.md):

- `HowTo Play a Video with VL.Audio` — `Video (VL.Audio)`: the sound of a video as VL.Audio signals at `Audio`, played by `AudioOut`, a `Meter` for the level, `Sync Error` as output, `Audio Offset` to calibrate

## Export

Minimal patches for exports, see [Export](export.md):

These test patches live in the repository only; the NuGet package contains neither `help/HelloWorld*` nor `help/linux/`. With the package, export one of the `help/Qt/` patches instead (for Linux with a `KeepAppAlive` added, see [Linux](linux.md)).

- `help/HelloWorld.vl` — Windows (repo only)
- `help/HelloWorldLinux.vl` — Linux console export, see [Linux](linux.md) (repo only)
- `help/linux/HelloConsole.vl` — console export without VL.Qt (repo only)
