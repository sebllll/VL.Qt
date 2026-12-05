# Styles

All widgets (Button, RoundButton, ToolButton, DelayButton, CheckBox, RadioButton, Switch, Slider (Float), RangeSlider, Dial (Float), TextField, TextArea, SpinBox, ComboBox, Tumbler, ProgressBar, BusyIndicator, PageIndicator, TabBar, TabButton, SwipeView, StackView, Drawer, Popup, Dialog, Menu, MenuItem, MenuBar, MenuSeparator, ToolSeparator, ItemDelegate, CheckDelegate, RadioDelegate, SwitchDelegate, SwipeDelegate) and the layout containers (Frame, Pane, GroupBox, Page, ScrollView, SplitView) are drawn in VL.Qt's own base style **VLQt**: flat, neutral, the same on Windows and Linux. Every widget and every `Group [Qt]` has a `Style` pin to change it:

- A style only holds what you set; everything else is inherited. It is resolved top-down: base style → each Group on the way → the widget's own Style pin.
- A Group passes its style to everything inside, also to Row/Column and nested Groups. A Style on a single widget overrides only its set fields.
- Each field has a value per state: Normal, Hovered, Pressed, Disabled, Checked. An unset state falls back to Normal.

<img src="images/styles.png" width="820" alt="The same widgets in the VLQt base style and in a light style">

## Style nodes

The nodes live in `Qt.Style`. Build a style by chaining them, each one adds to the style before it:

| Node | Part | Fields |
|---|---|---|
| `SetColors` | all parts | six colors in one node: Frame, Border, Text, Indicator, Track, Track Fill |
| `SetFrame` | background of the control | Radius, Border Width, Padding X/Y, Min Width/Height |
| `SetText` | label | `Style`: a `TextStyle` (see [Text of a widget](#text-of-a-widget)) |
| `SetIndicator` | slider handle, check mark, switch knob, radio dot, SpinBox −/+ | Size, Radius, Border Width |
| `SetTrack` | slider groove, switch track, check box, radio circle | Thickness, Radius |

Every setter has the pin `States`: the states the values apply to, combinable. `SetColors`, `SetFrame`, `SetText`, `SetIndicator`, `SetTrack` and `Merge` are process nodes: they return the same style while their inputs do not change, so the scene stays untouched.

- **Presets:** `Dark` and `Light` are complete styles to start from.
- **Merge:** combines two styles, set fields of Input 2 win.
- **Single setters** (`SetRadius`, `SetBorderColor`, … in the Advanced aspect) set one field of the frame, indicator or track, for quick overrides. The text has no single setters: set one field with a `TextStyle` that sets only that field.
- **Getters** (`Colors`, `Frame`, `Text`, `Indicator`, `Track`, the single `Radius`, `FontSize`, `Weight`, `Color`, …, and `ResolveState`) return resolved values for one state, also without a connected style (then the base style applies). A setter reads `SetX`, the getter of the same field `X`.

Sizes in a style are DIP (device-independent pixels). Rectangles and Text have no Style pin: they are primitives, their look comes from their own pins.

## Button widgets

The push buttons and the radio button use the same parts as the widgets above, so the same style nodes and presets apply:

| Widget | Frame | Other parts |
|---|---|---|
| `RoundButton` | round: the radius is half the shorter side (a circle at a square size, a pill at a wide one); `Radius` of the Frame is not used | text |
| `ToolButton` | flat: fill and border show only while the pointer hovers or presses the button | text |
| `DelayButton` | background of the button | `Track Fill` is the progress bar inside the frame; it grows while the button is held and runs back after the release; text |
| `RadioButton` | padding area around the circle and the label | `Track` color fills the circle; `Indicator` sets its size and border and colors the dot (half the circle, shown while checked); text |

## Input widgets

`RangeSlider`, `Dial (Float)`, `ComboBox`, `Tumbler` and `TextArea` use the same parts, so the same style nodes and presets apply. The state `Pressed` means: a handle or the dial is pressed, the popup of the ComboBox is open, the Tumbler wheel is moving; for the TextArea it means editing (focus).

| Widget | Frame | Other parts |
|---|---|---|
| `RangeSlider` | background (padding area) | `Track` is the groove, `Track Fill` the part between the handles, `Indicator` colors and sizes both handles |
| `Dial (Float)` | background (padding area) | `Track` is the ring (its `Thickness`; `Radius` is not used), `Track Fill` the part of the ring up to the value, `Indicator` the knob on the ring |
| `ComboBox` | the box; the popup takes the same frame | text: the current entry and the entries of the popup; `Indicator` is the arrow at the right; `Track Fill` is the highlighted entry of the popup |
| `Tumbler` | background (padding area) | text: the rows, fading towards the edges; `Track Fill` is the band behind the current row |
| `TextArea` | the box; the text scrolls inside it | text: the text color and font; `Track Fill` is the selection; the placeholder is the text color at half opacity |

## Indicators

`ProgressBar`, `BusyIndicator` and `PageIndicator` use the same parts, so the same style nodes and presets apply. They have no text. The state `Pressed` means: a dot of an interactive PageIndicator is pressed; the bar and the busy indicator are never pressed.

| Widget | Frame | Other parts |
|---|---|---|
| `ProgressBar` | background (padding area) | `Track` is the groove (its `Thickness` and `Radius`), `Track Fill` the part up to the value; indeterminate: the moving segment |
| `BusyIndicator` | background (padding area) | `Track` is the ring (its `Thickness`; `Radius` is not used), `Track Fill` the turning arc |
| `PageIndicator` | background (padding area) | `Indicator` sets the size, radius and border of each dot and colors the current one; `Track` colors the other dots |

## Navigation

`TabBar`, `TabButton`, `SwipeView`, `StackView` and `Drawer` use the same parts, so the same style nodes and presets apply. TabBar, SwipeView, StackView and Drawer hold other elements: like a Group they pass their resolved style on to them, so a Style on a TabBar also styles its tabs. The state `Checked` means the current tab; `Pressed` a tab that is pressed and a SwipeView while it is swiped (the Drawer has no `Pressed` state: Qt has no drag flag for it).

| Widget | Frame | Other parts |
|---|---|---|
| `TabBar` | background behind the tabs | `Track` is the line under the tabs (its `Thickness`) |
| `TabButton` | background of the tab; `Checked` is the current tab | text; `Indicator` colors the mark under the current tab (only while checked); the mark is as high as `Track` `Thickness`, like the line of the TabBar (`Indicator` `Size` is not used) |
| `SwipeView` | background and border behind the pages (opaque in the base style) | none |
| `StackView` | background and border behind the pages (opaque in the base style) | none |
| `Drawer` | the panel (`Radius` rounds the corners away from the edge) | `Track` colors the dimming of the window while modal; `Border` is the line along the open side |

## Popup

`Popup` and `Dialog` use the same parts. Like a Group they pass their resolved style on to their content; the buttons of a Dialog take it like any Button. `ToolTip` has no Style pin: the tip has the look of the base style.

| Widget | Frame | Other parts |
|---|---|---|
| `Popup` | the panel | `Track` colors the dimming of the window while modal |
| `Dialog` | the panel; the title uses the text style of the widget | `Track` colors the dimming of the window while modal; the buttons of the bar are drawn like `Button` |

## Layout containers

`Frame`, `Pane`, `GroupBox`, `Page`, `ScrollView` and `SplitView` (category `Qt.Elements.Layout`) use the same parts. Like a Group they pass their resolved style on to their children, so a Style on a Pane styles the widgets in it. `PaddingX` and `PaddingY` of `Frame` are their padding unless the node's `Padding` pin is set; a `SplitView` has none (its panes fill it).

| Widget | Frame | Other parts |
|---|---|---|
| `Frame` | background and border | none |
| `Pane` | background (a Pane draws no border, `Border` and `Border Width` have no effect) | none |
| `GroupBox` | background and border below the title; the title uses the text style of the widget | none |
| `Page` | background behind header, content and footer | none |
| `ScrollView` | background and border behind the content (opaque like the others in the base style) | `Track` and `Indicator` are the groove and the handle of the scroll bars or the indicators |
| `SplitView` | background and border behind the panes (opaque in the base style) | `Indicator` is the handle between two panes; `Pressed` while it is dragged |

## Menu and separators

`Menu` and `MenuBar` pass their resolved style on to their items like a Group; a submenu takes the style of its Menu.

| Widget | Frame | Other parts |
|---|---|---|
| `Menu` | the panel | text: the entry of a submenu |
| `MenuItem` | background of the item (its border shows only while the item is highlighted); `Hovered` is the highlighted item | text; `Indicator` is the check mark of a checkable item and the arrow of a submenu entry |
| `MenuBar` | background behind the entries | text: the entries; `Track Fill` is the entry of the open menu |
| `MenuSeparator` | none | `Track` is the line (its `Thickness`) |
| `ToolSeparator` | none | `Track` is the line (its `Thickness`) |

## Delegates

`ItemDelegate`, `CheckDelegate`, `RadioDelegate`, `SwitchDelegate` and `SwipeDelegate` (`Qt.Widgets.Delegate`) are rows with a text, an optional icon and, for the Check, Radio and Switch delegate, an indicator at the right. They use the same parts as the widgets above, so the same style nodes and presets apply. A delegate has no Style of its own besides the pin: inside an item view it takes the style of the view.

| Widget | Frame | Other parts |
|---|---|---|
| `ItemDelegate` | the row; its border and fill follow the state | text; the icon sits left of it |
| `CheckDelegate` | the row | `Track` colors the box (as at `CheckBox`), `Indicator` the check mark and the box's size, radius and border; text |
| `RadioDelegate` | the row | `Track` fills the circle, `Indicator` sets its size and border and colors the dot (shown while checked); text |
| `SwitchDelegate` | the row | `Track` is the lane (`Track Fill` while on), `Indicator` the knob; text |
| `SwipeDelegate` | the row, which slides over the actions | `Track Fill` colors the action behind the row (its corners take the `Radius` of the Frame), `Indicator` its label; text; the icon sits left of the text |

`Highlighted` (the current row of a list) tints the frame with the `Track Fill` color at 40 % opacity inside the border; to change the highlight, set `Track Fill`. The icon is a square 1.5 times the text size.

## System dialogs

`FileDialog`, `FolderDialog`, `ColorDialog`, `FontDialog` and `MessageDialog` (`Qt.Widgets.Dialogs`) have no Style pin: where the system has its own dialog (on Windows the file and folder dialogs), it has the look of the system. Where it has none, Qt's own dialog appears (on Windows in a window of its own) in the base style; a Group's style does not reach it. Its buttons, fields and lists are the VLQt widgets with the base style, its panel, bars and labels take the colors of the base style (Frame color for the panel and the bars, Border color for the lines, Text color for the labels, Track colors for list backgrounds and selections). The ColorDialog opens upright with an about square color field.

## Text of a widget

The text of a widget (label, input text) is described by the same type as the text of the `Text` element: `TextStyle` (category `Qt.Text`, see [Text](text.md#style)). `SetText` takes one `TextStyle` in its `Style` pin and lays its set fields over the style at `Input` for every state in `States`; a field you do not set stays inherited.

- **Fields.** Besides `Font Family`, `Font Size`, `Weight` and `Color`, a widget now also takes `Italic`, `Line Height`, `Letter Spacing`, `Underline`, `Strikeout`, `Variable Axes` and `Features`: a `Button` with an animated `wght` or tabular numbers in a `SpinBox` need no other node.
- **Per state.** Each state has its own `TextStyle`. Fields a state does not set come from Normal, field by field, so a Hovered style with only a `Color` keeps the family and size of Normal. Merged styles (`Merge`, a Group over a widget) follow the same rule as every other field: set fields of the stronger style win.
- **DIP.** `Font Size` and `Letter Spacing` are DIP on a widget, not units of the scene as on `Text`: `12` is 12 DIP.
- **Reading.** `Text` returns the whole `TextStyle` of one state, resolved against the base style; `FontFamily`, `FontSize`, `Weight` and `Color` read one field.
- `SetColors` sets the text color as the `Color` field of the text style of each state.

## Stylable widgets

A patched class that implements `IStylable` behaves like a built-in widget: connect it wherever an element goes (Group, Row, Column, Renderer, Labeled, an effect input), and its `Build` operation is called with the style resolved at that position; the returned element is shown. Build may return another stylable, which is built in turn; one that returns itself or a cycle shows nothing and warns. Inside Build, use the getters to read colors, radius and font for the current state and draw the widget from primitives. Build runs once per frame; element nodes return the same instance while nothing changes, so the scene stays untouched. In a patched class the output pin of Build must be named `Result` (see `IStylable`).

## Adding a style field

A field lives in its part file (`src/VL.Qt/Styles/FrameStyle.cs`, `IndicatorStyle.cs`, `TrackStyle.cs`). The text of a widget is no part file of its own: it is the `TextStyle` of the `Text` element (`src/VL.Qt/Text/TextStyle.cs`, merged per state by `Styles/TextStates.cs`), so a new text field is added to `TextStyle` and its wire (`SET_TEXT_STYLES`, see [protocol.md](contributing/protocol.md#text-styles)) and then shows up on `Text` and on widgets alike. A frame, indicator or track part holds the property, its merge (`Merge`, through `MergeTally.Pick`), its wire mapping (`Visit`) and its text for `Style.ToString` (`Describe`). Editing a new field, in this order:

1. Part file: property, one line each in `Merge` (`Pick`, and the initializer), `Visit` and `Describe`.
2. `BaseStyle.cs`: the default value of the VLQt base style.
3. `StyleNodes.cs`: the single setter `Set<Field>` and the getter `<Field>` (Advanced aspect) and `Apply` of the part node; the bundle node of the part (`Nodes/Style/Set<Part>Node.cs`) takes the new pin and its value in the cache key.
4. `protocol.h` and `Wire/Protocol.cs` (`StyleField` id), mirrored by hand; run the drift tests.
5. QtNative: the entry in the style table.
6. `StyleTests`: add the field to `fieldCases`; the test sets it alone on the upper style and checks that `Merge` keeps it and `ToString` lists it. A field missing from `Merge` fails there.

## Help patches

`HowTo Style a Widget`, `HowTo Style Control Parts`, `HowTo Style Widgets with a Group`, `HowTo Read and Set Style Values`, `HowTo Patch a Stylable Widget`. See [Help patches](help-patches.md).
