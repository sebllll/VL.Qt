# Command protocol: semantics

What the commands, events and values of the command buffer mean. The protocol itself (header, field order, sizes, alignment, constants) is in [`protocol.h`](../../src/VL.Qt.Native/protocol.h), mirrored by hand in [`Protocol.cs`](../../src/VL.Qt/Wire/Protocol.cs); the drift tests compare constants and layouts, never prose. This page is for contributors who change QtNative or the reconciler. For why the layers are cut this way see [architecture.md](architecture.md) and [design/reconciler.md](../design/reconciler.md); for the elements see [design/element-model.md](../design/element-model.md).

Error codes (`-2` bad length, `-4` unknown object, `-6` unknown property, `-7` bad value, `-8` invalid) are `VLQT_ERR_*` of `vlqt.h`. A command that fails stops the apply; commands before it stay applied, and the C# side resyncs with `RESET`.

## Buffer and header

- A command is a header (`u16 op`, `u16 flags`, `u32 payloadLen`) and its payload, 4-byte aligned. `flags` is reserved: any other value than 0 is `-7`. A `payloadLen` above `VLQT_MAX_COMMAND_PAYLOAD` is `-2`, and nothing of that command is applied.
- Ids are `u32`, assigned by the C# reconciler; `0` is the window root.
- `RESET` destroys every object of the window, like one `DESTROY` per top-level object, so the ids are free again. The window root, clear color, `SET_CLEAR` and `SET_SPACE` stay.
- `DESTROY` is recursive: child ids are released too.
- `REPARENT` takes `parent 0` for the window root.

## Window state

- `SET_CLEAR`: `1` clears every frame to the clear color (the default), `0` keeps the previous frame and draws the new one over it (a previous-frame layer in the scene, in windows and offscreen scenes alike). The first frame after switching to `0` and after a resize starts from the clear color. See [design/clear-and-msaa.md](../design/clear-and-msaa.md).
- `SET_SPACE`: the `vlqt_space` of the scene, in the enum order of `VL.Qt.Space`; the default is `DIP_TOP_LEFT`, an unknown value is `-7`. QtNative only moves the origin: the window root sits at the top left of the scene (`DIP_TOP_LEFT`, `PIXEL_TOP_LEFT`) or at its centre (`NORMALIZED`, `DIP`; it follows resizes). The scale (units to logical pixels) is C#'s: every length arrives in logical pixels. Values that leave QtNative are in the root's coordinates (`EVENT_SCENE_BOUNDS` is mapped from the scene into the root). Size and dpr of the scene come from `vlqt_scene_get_metrics` (`vlqt.h`). Qt takes a live resize inside the pump, after the commands of the frame went out, so a window in `NORMALIZED` or `PIXEL_TOP_LEFT` renders no pump in which its height or dpr changed since the last call; the render comes in the next pump, with lengths scaled for the new size.

## Geometry

There is no position property: position comes from `TRANSFORM`. Lengths are logical pixels.

- `SIZE` (vec2): the item's width and height. Rectangle, Text, Image and the like always take it (0 = not drawn, not clickable). Containers, the buttons, value inputs and a ShaderEffect with an Input take it only with `AUTO_SIZE` off; otherwise the size is implicit.
- `ANCHOR` (`i32` `Qt::Alignment`, one of left/right/hcenter and one of top/bottom/vcenter; default `AlignLeft | AlignTop` = `0x21`): the point of the item that lies at the origin of its parent. It is resolved against the item's actual width and height, so it follows every size change.
- `TRANSFORM` (mat4) is applied around the anchor point: a point `v` in item coordinates lands at `(v - anchor) * M` in parent coordinates (row vectors, like Skia and Stride). Identity with `AlignLeft | AlignTop` puts the top left corner at the parent origin; `AlignCenter` puts the item's centre there.
- Children of a Row or Column: the layout owns x and y; `ANCHOR` is only the pivot of `TRANSFORM` (`v -> layoutPos + anchor + (v - anchor) * M`), so the item stays in its cell.
- The drag offset of a Drag handler comes last, in parent space.
- `VISIBLE` (the `Enabled` pin, default true): false takes the item out of the scene (not drawn, no input, no space in Row or Column). QtNative hides children of a ShaderEffect, parked masks and chain textures itself; for those the value is only remembered.
- `DEBUG`: draws the element in the window's debug overlay, not recursive.

### Group frame

A Group (C# default anchor TopLeft) is a pure transform container like the Skia group. Its frame is what the other elements call their size:

- With `AUTO_SIZE` on, the frame is the bounding box of the group origin and of all visible children with a non-empty size, each mapped with its x/y and `TRANSFORM` (not Qt's `childrenRect`). Children left of or above the origin make the frame start in negative group coordinates. A child counts by its own visibility, also inside a hidden Group (for example the Input of a ShaderEffect).
- With `AUTO_SIZE` off, the frame is `SIZE` placed by `ANCHOR` around the group origin: `(-fx * w, -fy * h, w, h)`. The origin, and so the children, does not move; `TRANSFORM` pivots around the origin.
- Per axis, `ANCHOR` Left/Top means the group origin (never shifted by the content); HCenter/VCenter/Right/Bottom mean that point of the frame. Content at non-negative coordinates gives the frame `(0, 0, right, bottom)`, the plain `f * size` of every other element.
- The frame is the group's size (`EVENT_MEASURED`), hit area (the free area for handlers of the group), clip rect, scene bounds and debug overlay frame. It is recomputed once per frame (polish) after a child changed position, size, visibility or `TRANSFORM`.
- Children get input wherever they are drawn, also left of or above the group origin and whatever contains the Group. Exception: with `CLIP` on, Qt cuts the input at `(0, 0, w, h)` instead of at the frame, so the two differ for a frame that does not start at the origin.
- A snapshot (`vlqt_snapshot_start`) of a Group covers the frame, also the part in negative coordinates. An effect layer on a Group covers the whole frame (that part is added to the left and top padding of the MultiEffect), and so does a Group as ShaderEffect Input or texture uniform.

## Property blocks

Property ids `1..255` are common to all items; the type-specific blocks start at 256. QtNative looks ids up per type, so one id can serve several types (`COLOR`: Rectangle fill and Text; `SOURCE`: Video string, ShaderEffect ref). A property an element type does not have is `-6`.

| Block | Used by |
|---|---|
| 256 | Rectangle |
| 512 | Text, Rich Text (`TEXT_FORMAT` 525 only on Rich Text) |
| 544 | Image (`SOURCE` and `FILL_MODE` are shared with Video; Image itself has no `SOURCE`, it takes an image resource, so `SOURCE` on it is `-6`) |
| 576 | Row, Column, Grid, Flow (`COLUMNS`, `ROWS` only on Grid, `FLOW_DIRECTION` on Grid and Flow); `PADDING` also on the layout containers ([Layout containers](#layout-containers)) |
| 608, 800 | reserved (removed elements), keep unused |
| 640 | `AUTO_SIZE` of containers (Item/Group, Row, Column, Grid, Flow) and ShaderEffect; others `-6` |
| 672 | Video |
| 704 | Controls: the buttons (`TEXT` and `AUTO_SIZE` are shared; `AUTO_SIZE` on, the default, takes the implicit size from the text); from 706 the value inputs (`VALUE` also on RadioButton), `DELAY` 713 on DelayButton, 714..717 on the input widgets ([Input widgets](#input-widgets)), 718..721 on the indicators ([Indicators](#indicators)), `INTERACTIVE` 721, `EDGE` 722 and `MODAL` 723 on the navigation widgets ([Navigation](#navigation)), `MODAL` 723, `CLOSE_POLICY` 724, `TITLE` 725 and `STANDARD_BUTTONS` 726 on the popup widgets ([Popup](#popup)), `TITLE` 725 and 727..732 on the layout containers ([Layout containers](#layout-containers)), `CHECKABLE` 736 on the menu widgets (737..745 reserved for them; [Menu](#menu)), 746..752 (753..755 reserved) on the system dialogs ([System dialogs](#system-dialogs)), 757..760 (756, 761..767 reserved) on the item views ([Item views](#item-views)), `HIGHLIGHTED` 780 and 781..784 (785..789 reserved) on the delegate widgets ([Delegates](#delegates)) |
| 768 | input handlers, only on handler objects (others `-6`); 768 itself is reserved: positions come from the Point handler only. The ToolTip handler also takes `TEXT`, `DELAY` and `VALUE` ([Popup](#popup)) |
| 832 | keys of `MULTI` links, not settable by `SET` (`-6`) |
| 896 | ShaderEffect (it also takes `SOURCE` and `AUTO_SIZE`) |
| 928 | QmlElement |
| 960 | Shape: lengths in logical pixels, dash and offset in stroke-width units |

Element type ids `2`, `8` and `16` are removed; keep them unused.

`GRID` (17) and `FLOW` (18) are Qt positioners like `ROW` and `COLUMN` (`SPACING`, `PADDING`, `AUTO_SIZE`); the meaning of the pins is in [Coordinates, Grid and Flow](../coordinates.md#grid-and-flow).

- `COLUMNS`, `ROWS` (`i32`, Grid): `<= 0` = not set, the count follows from the other one and the number of children; both not set = one row. Defaults 3 and 0.
- `FLOW_DIRECTION` (`i32`): `0` left to right (default), `1` top to bottom; another value is `-7`.
- `SPACING` is `vec2` on Grid (column gap, row gap) and `f32` on Flow.
- `HORIZONTAL_ALIGNMENT` and `VERTICAL_ALIGNMENT` (517, 518; `i32` Qt::AlignmentFlag, only the three flags of the axis, else `-7`): Grid the alignment of a child in its cell, Flow the alignment of the lines.
- `AUTO_SIZE` on a Flow: the side it wraps at follows `SIZE` (left to right the width, top to bottom the height), the other one the content.

`RICH_TEXT` (27) owns a `QTextDocument` and draws it with Qt's text node; it takes the properties of Text with the same values and checks:

- `TEXT_FORMAT` (`i32`): `0` plain text, `1` Html (the default; Qt's HTML subset). Another value is `-7`.
- `ELIDE` is checked and ignored: rich text is not elided. `FONT_SIZE_MODE` does Autofit: one scale factor for the default font and the explicit font sizes of the document, found by bisection (at most 8 layouts), at most 1.
- Font pins and slot 0 of `SET_TEXT_STYLES` make the default font of the document, `COLOR` (or the style color) its default text color; formats in the text (`<b>`, `<h1>`, `style=""`) win over them. `LINE_HEIGHT` is set on every block without a line height of its own (from a role style or `style=""`); 1 is single line height.
- Slots 1..12 of `SET_TEXT_STYLES` are the role styles, slot = `vlqt_text_role` (`STRONG` 1 for `<b>`/`<strong>`, `EMPHASIS` 2 for `<i>`/`<em>`, `H1` 3 .. `H6` 8, `CODE` 9 for `<code>`/`<pre>`/`<tt>`, `LINK` 10 for `<a href>`, `QUOTE` 11 for `<blockquote>`, `LIST_ITEM` 12 for `<li>`); higher slots are kept for spans. Cascade per field: properties < slot 0 < role style < `style=""` in the text; a field the role leaves unset keeps Qt's look of the tag. QtNative turns the role styles into the document's default style sheet (`b, strong { … }`), so Qt's importer applies them between the tag defaults and `style=""`; axes and features, which Qt's CSS lacks, are laid over the role's ranges after the parse. A role style that sets `UNDERLINE` or `STRIKEOUT` decides both (one CSS property; the unset one is the tag's: a link stays underlined). Html only; a changed role parses the text again, a change of only axes or features does not. With runs ([Rich text runs](#rich-text-runs)) a role restyles the ranges of its runs instead.
- `SET_RICH_TEXT` replaces the text by runs until the next `TEXT` or `TEXT_FORMAT`; slots from 13 of `SET_TEXT_STYLES` are the styles of the runs.
- `EVENT_MEASURED` as for Text: width = the natural (unwrapped) width of the document, height = its height at the element's width.

Defaults that QtNative sets, where they differ from Qt's: `MINIMUM` of a SpinBox is `INT32_MIN` (Qt: 0), `MAXIMUM` is `INT32_MAX` (Qt: 99); Slider `MINIMUM` 0, `MAXIMUM` 1, `STEP` 0 (continuous; above 0 it also snaps the drag).

`FILL_MODE` values are the order of `VL.Qt.Elements.FillMode`. Image takes all four, centered like QML Image. Video takes `STRETCH`, `FIT` and `CROP`; `TILE` is `-7`, so the Video node sends `STRETCH` for a Tile pin value and warns.

`IMAGE` is a `u64` image resource id, 0 = none; a new id keeps the old image until it is Ready ([design/resources.md](../design/resources.md)).

## Values

- A value is encoded like `SET` in every command that carries one. A value type the property does not take is `-7`.
- `COLOR` has straight alpha on the wire. For shader uniforms QtNative premultiplies it, like QML; `VEC4` is not premultiplied.
- `MAT4` is row-major like Stride; QtNative transposes it for uniforms.
- A path is valid only when `pointCount` equals the points its verbs take. Verbs: `Move` 1 point, `Line` 1, `Quad` 2 (control, end), `Cubic` 3 (control 1, control 2, end), `Close` 0. See [design/paths.md](../design/paths.md).
- `U64` is a resource id (`IMAGE`, shader ids, audio tap) or, in a uniform, an image resource.
- `LIST` goes into `SET` only for `ITEMS` and `NAME_FILTERS` (`STRING` elements) and `SLOT_ROWS` and `SELECTION` (`I32` elements); another element type is `-7`.

## Input handlers

Input handlers are objects of their own in the same id space (types from 32). The events they produce are listed under [Events](#events); the design is in [design/events-and-interaction.md](../design/events-and-interaction.md).

- `CREATE` reserves the id and remembers type and properties; the QML handler is created by the `REPARENT`.
- `REPARENT` (handler, parent, index) attaches the handler to the element item `parent`; the root `0` and another handler are not valid parents, and `index` is ignored. A second `REPARENT` of an attached handler is `-8`; the host re-attaches by `DESTROY` and `CREATE`.
- `SET` takes the handler properties of block 768 (set before the `REPARENT` = applied on creation). Element properties on a handler and handler properties on an element are `-6`.
- `BIND` sends the handler's events to the `feedbackId`. A new id forgets the sent state and the current state is sent again; the old id gets `HOVER`/`PRESS`/`ACTIVE` 0 if 1 was sent, `LINK_HOVERED` empty if a link was sent and `WHEEL (0, 0)` after motion. A running press of a Tap handler is cancelled for the new id.
- `DESTROY` of a handler removes only the handler. `DESTROY` or `RESET` of an element removes its handlers too.
- A Text item with at least one handler hit-tests against its painted text.
- A ToolTip handler (type 51, after the popup widgets) is an input handler like 32..40; see [Popup](#popup).
- A Link handler (type 39) belongs to a `RICH_TEXT` element: the `REPARENT` to any other element is `-8`. It is a Tap handler (`ReleaseWithinBounds`) with an internal hover handler for the mouse and the touchpad, and asks `anchorAt` of the rich text item for the link at a point. It has no properties (`SET` is `-6`).
- A Drag handler moves the item by its drag offset. `SET TRANSFORM` resets the offset to 0: the pin wins, so every `TRANSFORM`, also a resync, puts the item back where the pin says. `SIZE` and `ANCHOR` keep the offset.

## Binding and feedback

`BIND` (`id`, `feedbackId`): `feedbackId 0` unbinds. Every poll record carries the `feedbackId` of the `BIND`, and goes to the slot bound to it. `EVENT_WINDOW_GEOMETRY` has `feedbackId 0`: it is about the window, not an element.

## Events

Records of the poll buffer, per record 4-byte aligned. Positions are item-local logical pixels unless said otherwise.

| Event | Meaning |
|---|---|
| `MEASURED` | size `(w, h)` of the element, logical pixels |
| `SCENE_BOUNDS` | `(x, y, w, h)` in root coordinates, logical pixels |
| `HOVER`, `PRESS` | `u8` 0/1 on change |
| `CLICK` | `u32`: Tap handler: taps since the last poll; Button, RoundButton, ToolButton, RadioButton: clicked signals; DelayButton: activations; MenuItem: triggers |
| `POINTER` | `(x, y)` while a Point handler is active |
| `MEDIA` | `(position, duration)` in seconds, Video only, 0 until loaded |
| `WINDOW_GEOMETRY` | 28 bytes: `f32 x, y` (outer top left; the client position in fullscreen), `f32 w, h` (window size), `u32` flags (`vlqt_window_state`), `f32` client x, y (top left of the client area). `WindowPlacement` also reads the 20-byte form, with client = outer position |
| `ERROR` | UTF-8 error text of the element, empty = cleared |
| `TAP_COUNT` | `u32` tap count of the last tap, on change (never 0; 2 = double click) |
| `LONG_PRESS` | `u32` long presses since the last poll |
| `ACTIVE` | `u8` on change |
| `WHEEL` | `(x, y)` notches (`angleDelta / 120`) since the last poll; only when not 0, once `(0, 0)` after motion |
| `DRAG` | translation of the running drag since the press, parent space after axis and limits, on change |
| `TOUCH_POINTS` | `u32 count`, then per point `u32 id`, `f32 x, y, pressure, w, h`; on change; count 0 once when the last point goes; at most 64 points |
| `PINCH` | scale, rotation (degrees, clockwise), translation x, y, pivot x, y (parent space), while active; the last one comes before `ACTIVE 0` (never the 1/0/0 Qt resets to) |
| `LINK_HOVERED` | UTF-8 address of the link under the mouse (no terminator), empty = no link; on change; asked at every poll while the mouse is over the item |
| `LINK_CLICKED` | UTF-8 address of the clicked link (no terminator), one record per click: press and release on the same link |
| `KEY` | `i32` key (`Qt::Key`), `u32` modifiers (`Qt::KeyboardModifiers`), `u32` flags (`vlqt_key_record`: release, auto-repeat); one record per key event since the last poll, in order |
| `FOCUS` | `u8` 0/1 on change: the item or an item inside it has the keyboard focus, and its window or scene has the focus |
| `VALUE` | `u16 valueType`, `u16 0`, value like `SET` |
| `DIALOG` | `u32` button (Qt's `StandardButton`, 0 = none), `u32` result (`vlqt_dialog_result`: 0 none, 1 accepted, 2 rejected); Dialog: one record per button click and per close by Qt, in order ([Popup](#popup)); system dialogs: one record per close ([System dialogs](#system-dialogs)) |
| `DIALOG_SELECTION` | `u16` value type, `u16` 0, value as in `SET_QML_PROPERTIES`; system dialogs: what the user picked, once per accepting close, before its `DIALOG` record ([System dialogs](#system-dialogs)) |
| `VIEW_SLOT` | `i32` slot, `i32` row (-1 = pooled, -2 = the slot's delegate is gone); ListView, GridView, TableView and TreeView: a delegate slot shows another row, one record per slot that changed since the last poll ([Item views](#item-views)) |
| `VIEW_SELECTION` | count x `i32`, the selected rows in ascending order (count = payload length / 4, 0 = none); ListView, GridView, TableView and TreeView: after a user change of the selection, one record per poll with the latest selection ([Item views](#item-views)) |
| `VIEW_ACTIVATED` | `i32` row; ListView, GridView, TableView and TreeView: a tap without Ctrl or Shift, or Enter, on a row; one record per activation ([Item views](#item-views)) |
| `VIEW_EXPANDED` | count x `i32`, the expanded rows in ascending order; TreeView: after a user change (indicator, Right, Left), one record per poll with the latest state ([Item views](#item-views)) |
| `LEFT_ACTION`, `RIGHT_ACTION` | `u32` count; SwipeDelegate: the swipe to the left or right action completed, one record per poll with the number since the last poll ([Delegates](#delegates)) |
| `QML_PROPERTY`, `QML_SIGNAL` | see [QmlElement](#qmlelement) |

Per handler:

- Hover: `HOVER` on change.
- Tap: `PRESS`, `CLICK`, `TAP_COUNT` on change, `LONG_PRESS`.
- Point: `ACTIVE` on change and `POINTER` while active. With `ACCEPTED_BUTTONS` 0 the mouse is active while hovering; touch and pen while down.
- Wheel: `WHEEL`.
- Drag: `ACTIVE` on change and `DRAG` on change.
- Touch Points: `TOUCH_POINTS` on change.
- Pinch: `ACTIVE` on change and `PINCH` while active.
- Link: `LINK_HOVERED` on change and `LINK_CLICKED` per click.
- Key: `KEY` per key event, then `FOCUS` on change.
- ToolTip: `VALUE` (`bool`) when the tip shows or hides.

### Value inputs

SpinBox, ComboBox, Tumbler, PageIndicator, TabBar and SwipeView (`i32`), CheckBox, Switch, Drawer, Popup, Dialog, Menu and MenuItem (`bool`), Slider and Dial (`f32`), RangeSlider and ScrollView (`vec2`), SplitView (`f32` array), TextField and TextArea (`string`) send `EVENT_VALUE` for every bound value input, independent of input handlers, and only after a user change:

- SpinBox: `valueModified` (plus/minus, arrow keys, wheel at once; typed text on Enter or focus loss).
- CheckBox, Switch: `toggled` (click, Space).
- Slider: `moved` (press, drag at every step, arrow keys, wheel).
- TextField: Enter or focus loss, only if the text differs from the last set or committed one.
- TextArea: focus loss (Enter starts a new line), only if the text differs from the last set or committed one.
- Dial: `moved`. RangeSlider: `moved` of either handle, the payload is both values `(first, second)`. Dragging the part between the handles moves the whole range (distance kept, stops at `MINIMUM`/`MAXIMUM`, shift snapped to `STEP`); Qt's `moved` does not fire for it, so the element sends the same event itself (`RangeSliderElement.qml`).
- PageIndicator: a click on a dot (Qt's `interactive`), only while `INTERACTIVE` is on.
- TabBar, SwipeView, Drawer: see [Navigation](#navigation). Popup, Dialog: see [Popup](#popup). ScrollView, SplitView: see [Layout containers](#layout-containers). Menu, MenuItem: see [Menu](#menu).
- ComboBox: `activated` (a choice from the popup, also of the current entry). Tumbler: a change of `currentIndex` while the user moves the wheel (drag, flick, wheel, keys).

`SET VALUE`, `MINIMUM` and `MAXIMUM` never echo, also not when Qt clamps the value. The payload is the value the user produced, captured when the signal fires, so a `SET VALUE` applied between the user change and the poll does not hide it. Several user changes between two polls give one `EVENT_VALUE` with the last one. A new `feedbackId` drops a change that was not polled.

### Buttons

Button (10), RoundButton (20) and ToolButton (21) take `TEXT`, `ENABLED`, `AUTO_REPEAT` and `AUTO_SIZE` and send `EVENT_CLICK` for Qt's `clicked`.

- RadioButton (19) is not `autoExclusive`, and a click does not toggle it: it sends `EVENT_CLICK`, and the checked state comes only from `SET VALUE` (`bool`). The group is a channel in the patch, so radios of one group can sit under different parents. It takes `TEXT`, `ENABLED`, `VALUE` and `AUTO_SIZE`.
- DelayButton (22) is not `checkable`: it activates once per hold and sends `EVENT_CLICK` on `activated`, and `EVENT_VALUE` (`f32`, 0..1) when `progress` changes (several changes between two polls give the last one). `DELAY` (`f32`, seconds, default 0.3; negative is `-7`) is Qt's `delay` in milliseconds. It takes `TEXT`, `ENABLED`, `DELAY` and `AUTO_SIZE`.

### Input widgets

TextArea (23), ComboBox (28), Dial (29), RangeSlider (30) and Tumbler (31) take `ENABLED` and `AUTO_SIZE` and send `EVENT_VALUE` as above.

- TextArea: `VALUE` and `PLACEHOLDER` (`string`), `EDITABLE`, `WRAP` (`bool`, default true: `TextEdit.Wrap`, false: `NoWrap`). QtNative puts it in a ScrollView of its own: with `AUTO_SIZE` off the text scrolls inside `SIZE`.
- ComboBox: `ITEMS` (`LIST` of `STRING`, the model, default empty) and `VALUE` (`i32` `currentIndex`, default -1 = nothing). Not editable. C# sends `VALUE` after every `ITEMS`, because Qt resets the index when the model changes; an index outside the items is -1.
- Tumbler: `ITEMS` and `VALUE` like ComboBox (C# clamps the index to the items, -1 only without items), `VISIBLE_ITEM_COUNT` (`i32`, default 5; below 1 is `-7`), `WRAP` (`bool`, default true, set explicitly so Qt's count-dependent default does not apply).
- Dial: `VALUE`, `MINIMUM`, `MAXIMUM`, `STEP` (`f32`, defaults 0, 0, 1, 0 like Slider), `WRAP` (`bool`, default false), `INPUT_MODE` (`i32` `Dial.InputMode`: 0 circular, default; 1 horizontal; 2 vertical; else `-7`).
- RangeSlider: `VALUE` (`vec2`: first, second; default (0, 1)), set with Qt's `setValues`, so the order of the two handles does not matter; `MINIMUM`, `MAXIMUM`, `STEP` (`f32`) and `ORIENTATION` like Slider. C# keeps first <= second inside the bounds.

`ITEMS` is the only `SET` with a `LIST` value: `u16 elemType` = `STRING`, `u16 0`, `u32 count`, then per item `u32 len`, UTF-8, padding to 4; another element type is `-7`.

### Indicators

ProgressBar (41), BusyIndicator (42) and PageIndicator (43) take `ENABLED` and `AUTO_SIZE`. They are elements again after the handler block 32..40.

- ProgressBar: display only, no events. `VALUE` (`f32`, default 0), `MINIMUM` and `MAXIMUM` as Qt's `from` and `to` (`f32`, defaults 0 and 1; C# sends the bounds before `VALUE` and `VALUE` again after a bound change), `INDETERMINATE` (`bool`, default false).
- BusyIndicator: display only, no events. `RUNNING` (`bool`, default true; off hides it, the item keeps its size).
- PageIndicator: `COUNT` (`i32`, default 0; negative is `-7`), `VALUE` (`i32` `currentIndex`, default 0; C# sends it after every `COUNT` and clamps it to the dots, -1 only without dots), `INTERACTIVE` (`bool`, default false like Qt). While interactive, a click on a dot sends `EVENT_VALUE` (`i32`) as above; `SET VALUE` is never echoed.

### Navigation

TabBar (44), SwipeView (46), StackView (47) and Drawer (48) are widgets with element children; TabButton (45) is a tab of a TabBar. All five take `ENABLED` and `AUTO_SIZE` and `SET_STYLE`; the four hosts pass their resolved style on to their children in C# like a Group.

**Children.** C# sends the children as for a Group: `CREATE`, `SET`s, `REPARENT (child, host, index)` with the index among the element children, `DESTROY`. QtNative does not put them into `childItems` of the host as `Scene::reparent` does today, but hands them to the host type:

- Native hook for the type file: `TypeDef::attachChild(Elements&, ElementEntry& host, ElementEntry& child, quint32 index)` and `TypeDef::detachChild(Elements&, ElementEntry& host, ElementEntry& child)`. `Scene::reparent` calls `attachChild` of the parent's type, when it has one, in place of `setParentItem` and the sibling stacking, with the index counted as today (elements only, clamped); `detachChild` runs before a child leaves the host (`REPARENT` elsewhere, `DESTROY` of the child or of the host, `RESET`). A `REPARENT` within the same host with another index moves the child (`moveItem`).
- The pages of SwipeView and StackView and the content of the Drawer are not `inLayout`: each is placed in its slot like in a Group (`x/y = -anchor`, then Transform); `VISIBLE` (Enabled pin) and `OPACITY` stay the child's. The tabs of a TabBar are `inLayout`: Qt places them.
- TabBar: the child item itself is the tab, `insertItem(index, item)` / `removeItem` of Qt's `Container`. Any element is accepted (Qt counts every item of a TabBar as a tab); TabButton is the one meant for it.
- SwipeView: QtNative wraps each child in a plain page slot `Item` and inserts the slot (`insertItem`); Qt sizes the slot to the view, the element sits in it at its own size. The view clips its pages (neighbours do not show).
- StackView: the same page slots, kept by QtNative in child order. Only slots 0..`VALUE` are on Qt's stack; the others are parked hidden under the view. The view does not clip its pages itself: the `CLIP` pin does. A child added, removed or moved at or below the top re-sets the stack to slots 0..`VALUE` without transition (`StackView.Immediate`).
- Drawer: the element's item is an empty host item at its place in the tree (no size, not counted in a Group frame or auto size, no hit area); it owns a QML `Drawer` whose parent is the window's content item, so it covers the whole window above the scene (Qt's `Overlay`, like the ComboBox popup). The children go into the drawer's `contentItem` like into a Group. `DESTROY` of the host closes and deletes the drawer.

**Index and open state.** `VALUE` is the current index of TabBar, SwipeView and StackView (`i32`) and the open state of the Drawer (`bool`). C# sends `VALUE` of the three index types after the `REPARENT`s and `DESTROY`s of their children in the same apply, and again whenever the number of children changed, clamped to 0..children-1 (-1 only without children); QtNative clamps again (a placeholder child is no item) and applies it after its own attach and detach. QtNative keeps the last `SET VALUE` and uses it again when Qt moves `currentIndex` itself on an insert or remove.

- TabBar: `VALUE` sets `currentIndex`. `EVENT_VALUE` (`i32`) when the user makes another tab current (click, keys): `currentIndexChanged` not caused by `SET VALUE` nor by an attach or detach.
- SwipeView: `VALUE` sets `currentIndex` (animated like Qt's `setCurrentIndex`). `EVENT_VALUE` (`i32`) when a swipe ends on another page, under the same guard. `INTERACTIVE` (`bool`, default true) is Qt's `interactive`; `ORIENTATION` (`i32` `Qt::Orientation`, 1 horizontal default, 2 vertical, else `-7`). `AUTO_SIZE` on: the implicit size is the largest page frame.
- StackView: no events. `VALUE` = depth - 1: higher than the current top pushes the slots up to it in one `push` (one push transition, to the new top); lower pops to that slot (`pop(item)`, one pop transition); -1 clears the stack. A `VALUE` that comes while a transition runs waits for its end and only the last one is kept, so a running slide is never cut; a change of the children at or below that waiting top re-sets the stack at once. `AUTO_SIZE` on: the implicit size is the top page frame.
- Drawer: `VALUE` true opens (`open()`), false closes (`close()`), both animated. `EVENT_VALUE` (`bool`) when the user opens or closes it (edge drag, Escape, a press outside): `aboutToShow` / `aboutToHide` not caused by `SET VALUE`; a drag that snaps back sends nothing and leaves the drawer closed (or open, for a drag to close), also for a `SET VALUE` right after it: a `true` during the closing animation opens the drawer once it has closed. `EDGE` (`i32` `Qt::Edge`: 1 top, 2 left = default, 4 right, 8 bottom; else `-7`). `MODAL` (`bool`, default true; the dimming follows it, Qt's `dim` default). `INTERACTIVE` (`bool`, default true): Qt's `interactive` and `closePolicy` `CloseOnEscape | CloseOnPressOutside`; off: `NoAutoClose`. `SIZE`: the width counts for left and right, the height for top and bottom, the other side is the window's; `AUTO_SIZE` on: the content's frame across the edge. `OPACITY` applies to the drawer, and input handlers attached to the host (`REPARENT` of a handler) go to the drawer's panel; Transform, Anchor, Clip and Effect do not apply (C# sends the defaults). The geometry report of the element is the drawer's size.
- TabButton: `TEXT`, `ENABLED`, `AUTO_SIZE` like a Button; no events of its own (no `AUTO_REPEAT`, it is `-6`). With the TabBar's `AUTO_SIZE` off, Qt shares the bar's width among the tabs.

### Popup

Popup (49) and Dialog (50) are hosts like the Drawer: widgets with element children, drawn in the window's overlay above the scene. Both take `ENABLED`, `AUTO_SIZE`, `OPACITY` and `SET_STYLE`, and pass their resolved style on to their children in C# like a Group. The ToolTip handler (51) is an input handler. Defaults are Qt's, except where said.

**Children.** As for the Drawer: `attachChild` / `detachChild` of the type put each child into the `contentItem` of the QML popup like into a Group (not `inLayout`, `x/y = -anchor`, then Transform; `VISIBLE` and `OPACITY` stay the child's). `DESTROY` of the host closes and deletes the popup without an event; so does `RESET`.

**Open state.** `VALUE` (`bool`, default false) opens (`open()`) and closes (`close()`) both types. `SET VALUE` never echoes. QtNative sends `EVENT_VALUE` (`bool` false) when Qt closes the popup itself (Escape, a press outside, a button of a Dialog that closes it): `aboutToHide` not caused by `SET VALUE`. Neither type opens itself, so `EVENT_VALUE` true is never sent. A `SET VALUE` true during the closing animation opens it again once it has closed, like the Drawer.

**Shared properties.**

- `MODAL` (`bool`): Popup default **false**, Dialog default **true** (Drawer: true). `dim` follows it: a modal popup dims the window, a modeless one never does.
- `CLOSE_POLICY` (`i32`): Qt's `closePolicy` bits as they are: `0x10` `CloseOnEscape`, `0x01` `CloseOnPressOutside`, default `0x11` (both); `0` is `NoAutoClose` (only `VALUE` closes). Any other bit is `-7`. C# maps its `ClosePolicy` flags (`Escape` 1, `ClickOutside` 2) to these bits. A press outside a modal popup closes it (on the dimmed area); outside a modeless one the press also goes on to the item below (Qt's behavior).
- `ENABLED` (`bool`, default true): Qt's `enabled` of the popup (content and buttons greyed out, no input).
- `OPACITY` applies to the popup; input handlers attached to the host (`REPARENT` of a handler) go to the popup's own item (background, padding and content), like the Drawer's panel. Clip, Debug and Effect do not apply (C# sends the defaults).
- `SIZE`: with `AUTO_SIZE` off the width and height of the whole popup (background, padding, header and footer included); `AUTO_SIZE` on (default): Qt's implicit size, i.e. the content's frame plus padding (plus header and footer of a Dialog). The padding comes from the style. `EVENT_MEASURED` is the popup's size; the host item reports it too.

**Popup (49).** The element's item is an empty host item at its place in the tree, like the Drawer's: no size, so it takes no space in a Row, Column, Grid or Flow and is not counted in a Group frame or auto size (opening the popup moves no sibling), and no hit area. `TRANSFORM` and the parent's layout place the host's origin: Qt's Row and Column skip a child of size 0, so `PositionerAlign` puts it at its slot (where the next child starts); in a Grid or Flow it stays at the origin of the container. It owns a QML `Popup` whose `parent` is the window's content item (Qt follows the geometry of a parent, not its `TRANSFORM`), placed so that its anchor point (`ANCHOR`, resolved against the popup's size) lies at the host's origin in the window. Qt draws the popup in `Overlay.overlay` and keeps it inside the window (`margins` 0); only the position follows the host, rotation and scale of `TRANSFORM` do not apply to the popup. While the popup is visible it follows the host when the host or an ancestor moves (checked once per frame). A Popup inside a hidden Group (`VISIBLE` false on an ancestor) stays as `VALUE` says; QtNative does not close it.

**Dialog (50).** The element's item is an empty host item like the Drawer's (no size, not counted in a Group frame or auto size, no hit area). It owns a QML `Dialog` whose `parent` is the window's content item (the overlay has the same size), centered in it (`anchors.centerIn`); `TRANSFORM` and `ANCHOR` do not apply (C# sends the defaults). Qt keeps it inside the window.

- `TITLE` (`string`, default empty): Qt's `title`; empty hides the header.
- `STANDARD_BUTTONS` (`i32`): Qt's `standardButtons` (`QPlatformDialogHelper::StandardButton` values, mirrored by the public `DialogButton` enum): `Ok` 0x400, `Save` 0x800, `Yes` 0x4000, `No` 0x10000, `Abort` 0x40000, `Retry` 0x80000, `Ignore` 0x100000, `Close` 0x200000, `Cancel` 0x400000, `Discard` 0x800000, `Help` 0x1000000, `Apply` 0x2000000, `Reset` 0x4000000. Default **`Ok | Cancel`** (0x400400, QtNative sets it on create; Qt's own default is none). `0` = no footer. Another bit is `-7`. The footer is Qt's `DialogButtonBox`; its buttons take the dialog's style like a Button.
- A click on a standard button sends one `EVENT_DIALOG` record: the button (from the box's `clicked(button)` and `standardButton`) and the result of its role, as Qt's Dialog acts on it: `AcceptRole` and `YesRole` (Ok, Save, Yes, Retry, Ignore) close the dialog by `accept()`, result 1 accepted; `RejectRole` and `NoRole` (Cancel, Close, No, Abort) by `reject()`, result 2 rejected; the other roles (Apply, Reset, Discard, Help) leave it open, result 0. A click that closes the dialog is followed by `EVENT_VALUE` false.
- A close by `CLOSE_POLICY` (Escape, a press outside; Qt's `reject()`) sends `EVENT_DIALOG` with button 0 and result 2, then `EVENT_VALUE` false.
- `SET VALUE` false closes without `accept()` or `reject()` and without events.
- Every click is a record of its own, also the same button twice between two polls, in the order of the clicks. C# keeps the last result until the next open and writes each record into the optional channels (`Result`, `Clicked Button`), so the same button twice fires twice.

**ToolTip handler (51).** An input handler object (rules of [Input handlers](#input-handlers)); `REPARENT` attaches it to any element item. QtNative creates a QML `ToolTip` (the VLQt base style's, else Basic) with the item as `parent`, and an own passive hover handler on the item that takes no presses (hover goes to all items under the pointer, like the Hover handler).

- Properties: `TEXT` (`string`, default empty; empty never shows), `DELAY` (`f32` seconds of hover until the tip shows, default **0.5**; negative is `-7`), `TIMEOUT` 779 (`f32` seconds until the tip hides again, default 0 = Qt's `timeout -1`, it stays while the hover lasts; negative is `-7`), `VALUE` (`bool`, default false). Seconds go to Qt in milliseconds. Other element properties are `-6`.
- Position: Qt's default for a ToolTip, centered above the item (`x = (item.width - width) / 2`, `y = -height - 3`), and Qt keeps it inside the window. It is drawn in the overlay, so it is not clipped by the item or its parents.
- Showing: the hover starts → after `DELAY` the tip opens; the hover ends → it closes; `TIMEOUT` > 0 closes it after that time. `SET VALUE` true opens it at once (no delay, also without hover), false closes it; the hover rules go on as before. A `TEXT` change of an open tip updates the text.
- `EVENT_VALUE` (`bool`) when the tip shows or hides, not caused by `SET VALUE`; several changes between two polls give the last state. A new `feedbackId` sends the current state again, as for `HOVER`.
- No `SET_STYLE` (no Style pin yet): the tip has the look of the base style.

### Layout containers

Frame (52), Pane (53), GroupBox (54), Page (55), ScrollView (56) and SplitView (57) are Controls with element children that do not arrange them: the children lie free in them like in a Group (a Row or Column inside arranges). All six take `ENABLED` (Qt's `enabled`, content greyed out), `AUTO_SIZE` and `SET_STYLE`, and pass their resolved style on to their children in C# like a Group. Defaults are Qt's, except where said.

**Children.** C# sends them as for a Group (`REPARENT (child, host, index)`, index among the element children); `attachChild` / `detachChild` of the type put them into the host, rules of [Navigation](#navigation) (not `inLayout`, `x/y = -anchor`, then Transform; `VISIBLE` and `OPACITY` stay the child's):

- Frame, Pane, GroupBox, Page, ScrollView: into the control's content, a Group frame item (Qt's `contentItem`; ScrollView: the content of its Flickable), so the content's implicit size is the children's Group frame.
- Page: the children at the `HEADER` and `FOOTER` indices become Qt's `header` and `footer` instead (see below).
- SplitView: each child in a pane slot `Item` of QtNative, inserted at the index (`insertItem`, `moveItem`, `removeItem`); Qt sizes the slot, the element sits in it at its own size. The slot's implicit size is the child's frame. The pane order is the drawing order: QtNative sets the `z` of each slot to its index after every insert, move and removal, so pane *i* + 1 is drawn over pane *i* (an element wider than its slot reaches over a neighbour only where that one has nothing).

**Size.** With `AUTO_SIZE` off `SIZE` is the whole control (padding, title, header and footer included). `AUTO_SIZE` on: Qt's implicit size, i.e. the content's frame plus padding (plus the title of a GroupBox, the header and footer of a Page); ScrollView: the content's frame, so nothing scrolls; SplitView: the panes' implicit sizes in a line along `ORIENTATION`. C# sends `AUTO_SIZE` false by default for all six.

**Padding.** `PADDING` 577 (`f32`, logical pixels) on Frame, Pane, GroupBox, Page and ScrollView: `>= 0` sets Qt's `padding` (all four sides, over the style's `PaddingX`/`PaddingY`), `< 0` resets it to the style's (default -1).

- GroupBox: `TITLE` 725 (`string`, default empty) is Qt's `title` above the frame; empty: no label.
- Page: `TITLE` 725 is Qt's `title` (the Page itself does not show it). `HEADER` 727 and `FOOTER` 728 (`i32`, default -1) are indices among the element children: that child becomes Qt's `header` (above the content) or `footer` (below it), as wide as the page and as high as its frame; -1 or an index past the children is none; the same index for both makes it the header. C# puts header and footer after the content children and sends both after the `REPARENT`s and `DESTROY`s of the children in the same apply, whenever they changed; QtNative assigns the roles again after every attach, detach and move and on every `SET HEADER` / `SET FOOTER`.
- ScrollView: the content size is the extent of the children's Group frame from (0, 0) (`contentWidth`/`contentHeight`; a child at a negative position is cut off). `VALUE` (`vec2`, logical pixels, default 0, 0) is the scroll offset (`contentX`, `contentY`), clamped by QtNative to the content; C# sends it after the children, `SET VALUE` never echoes. `EVENT_VALUE` (`vec2`) when the user scrolls (wheel, touch drag or flick, a scroll bar; a mouse drag on the content does not scroll, as in Qt's ScrollView on the desktop): the offset at most once per frame while it moves and when it stops, not caused by `SET VALUE`. `HORIZONTAL_SCROLL_BAR` 729 and `VERTICAL_SCROLL_BAR` 730 (`i32` `Qt::ScrollBarPolicy`: 0 as needed = default, 1 always off, 2 always on; else `-7`) are the `policy` of the bar of that axis. `SCROLL_BAR_KIND` 731 (`i32`: 0 Qt's `ScrollBar` = default, 1 `ScrollIndicator`; else `-7`): QtNative puts the kind on both axes; an indicator takes no input, `always off` hides it, `always on` keeps it shown, `as needed` shows it while the content moves.
- SplitView: `ORIENTATION` 711 (`i32` `Qt::Orientation`, 1 horizontal = default, 2 vertical; else `-7`). `SIZES` 732 (`f32` array, logical pixels, default empty): entry *i* is `SplitView.preferredWidth` (horizontal) or `preferredHeight` of pane *i*; an entry `<= 0`, a missing one and an empty array reset it (the pane's implicit size); extra entries are ignored. Qt's `fillItem` (the last pane) takes the rest. C# sends `SIZES` after the children, when they changed and again when the number of children changed. `EVENT_VALUE` (`f32` array) when the user drags a handle: the size of every pane along `ORIENTATION` in child order, at most once per frame while dragging and at the end, not caused by `SET SIZES`.

The scroll offset and the pane sizes are lengths: C# converts the `VALUE` and `SIZES` it sends from units and the `EVENT_VALUE` of these two types to units with the unit scale of the window (`ElementFeedback.TakeValue` with `lengths`).

### Menu

Menu (58), MenuItem (59), MenuBar (60), MenuSeparator (61) and ToolSeparator (62) take `AUTO_SIZE` and `SET_STYLE`; Menu and MenuBar are hosts with element children and pass their resolved style on to them in C# like a Group. Defaults are Qt's, except where said. A right-click context menu is not part of it: a patch opens a Menu through `VALUE`.

**Menu (58).** Where it is decides what it is; QtNative looks at the parent of the `REPARENT`:

- Anywhere else (a Group, Row, Column, the root): a popup like the Popup (49), with the same host rules: an empty host item at its place in the tree (no size, no slot in a Row or Column, not counted in a Group frame or auto size, no hit area), the QML `Menu` placed with its anchor point (`ANCHOR`) at the host's origin, drawn in `Overlay.overlay`, kept inside the window, following the host while visible. `TRANSFORM` places the host; rotation and scale do not apply.
- Child of a Menu: a submenu, Qt's `insertMenu(index, menu)` of the parent; `TITLE` is its entry, which opens it (hover, click, arrow key). `TRANSFORM` and `ANCHOR` do not apply.
- Child of a MenuBar: one of its menus, Qt's `insertMenu(index, menu)` of the bar; `TITLE` is the entry of the bar, and Qt opens the menu below it. `TRANSFORM` and `ANCHOR` do not apply.

Properties:

- `VALUE` (`bool`, default false): `open()` / `close()` (`popup()` at the host for a menu of its own). `SET VALUE` never echoes. QtNative sends `EVENT_VALUE` (`bool`) when Qt opens or closes the menu itself: `aboutToShow` / `aboutToHide` not caused by `SET VALUE` (a MenuBar entry, a submenu on hover, a triggered item, Escape, a press outside). A trigger closes the whole cascade, so every open menu of it sends `EVENT_VALUE` false.
- `TITLE` (`string`, default empty): Qt's `title`. The Menu node sends "Menu" by default, because a submenu or a menu of a bar without a title has an empty entry.
- `CLOSE_POLICY` (`i32`): as for the Popup ([Popup](#popup)), default `0x11`.
- `ENABLED` (`bool`, default true): Qt's `enabled`; as a submenu or a menu of a bar its entry is greyed out too.
- `OPACITY` applies to the menu; input handlers attached to the host go to the menu's own item, like the Popup's. Clip, Debug and Effect do not apply (C# sends the defaults). `SIZE` / `AUTO_SIZE` and `EVENT_MEASURED` as for the Popup.

**Children.** `attachChild` / `detachChild` of the Menu type put the children into Qt's menu: a MenuItem or MenuSeparator by `insertItem(index, item)`, a Menu by `insertMenu(index, menu)`, with the index among the element children; `removeItem` / `removeMenu` on detach. Any other element is accepted as an item (`insertItem`), as Qt does. The MenuBar does the same with `insertMenu` / `removeMenu`; a child that is not a Menu is `-8`.

**MenuItem (59).** `TEXT`, `ENABLED`, `AUTO_SIZE` like a Button (Qt's menu sets the width), `CHECKABLE` 736 (`bool`, default false), `VALUE` (`bool` `checked`, default false; `SET VALUE` never echoes). Qt's `triggered` sends `EVENT_CLICK` (count since the last poll) and closes the menu; a trigger of a checkable item also toggles `checked` and sends `EVENT_VALUE` (`bool`, as for the CheckBox: `toggled` not caused by `SET VALUE`).

**MenuBar (60).** An ordinary item in the layout (a Row or Column gives it a slot), `ENABLED` and `AUTO_SIZE` (on: the entries side by side; off: `SIZE` counts). No events of its own; the open state is the Menu's.

**MenuSeparator (61).** Display only, a line in a Menu; Qt's menu sets the width. No properties besides `AUTO_SIZE`.

**ToolSeparator (62).** Display only, an ordinary item in the layout. `ORIENTATION` (`i32` `Qt::Orientation`: 1 horizontal, 2 vertical = default, Qt's; else `-7`).

### System dialogs

FileDialog (63), FolderDialog (64), ColorDialog (65), FontDialog (66) and MessageDialog (67) are the dialogs of Qt Quick Dialogs (`QtQuick.Dialogs`, module `Qt6::QuickDialogs2`). Qt shows the platform's own dialog where its platform theme has one (`QPlatformTheme::usePlatformNativeDialog`): on Windows FileDialog and FolderDialog (checked: a Win32 dialog window), on macOS all five, on Linux only with a platform theme plugin (not deployed). Otherwise, Windows MessageDialog, ColorDialog and FontDialog included, Qt shows its own Qt Quick implementation, drawn in the VLQt style; on Windows it is a window of its own (a transient top-level window of the app, checked), not a part of the scene; Linux is not checked yet. C# sends the base style once (`SET_STYLE` and `SET_TEXT_STYLES`, `StylableElements.TakesBaseStyle`, no Style pin, not inherited): a native dialog keeps the system's look; Qt's own dialog is made of VLQt controls that no `SET_STYLE` reaches, so QtNative makes the items under it follow the element's style (a style scope, `style/vl_style.h`) and `SystemDialogBase.qml` sets its palette from that style and its start size (ColorDialog).

**Host.** The element's item is an empty host item like the Dialog's (no size, not counted in a Group frame or auto size, no hit area, no children: C# never sends a `REPARENT` into it, QtNative does not reject one). It owns the QML dialog, whose `parentWindow` is the window of the host, so a native dialog is modal to it (Qt's default modality `Qt::WindowModal`) and the fallback is drawn in it. In a scene without a window (`QtTexture`) the native dialog has no owner; the fallback is drawn into the scene. `TRANSFORM`, `ANCHOR`, `SIZE`, `OPACITY`, `CLIP`, `DEBUG` and the effect do not apply (C# sends the defaults); no `EVENT_MEASURED` other than 0×0. `DESTROY` and `RESET` close an open dialog (`close()`) without events.

**Threading.** QtNative calls only `open()` and `close()`, never `exec()`: the QML dialog stays non-blocking for the Qt thread. On Windows Qt runs a native modal dialog in a thread of its own (`QWindowsDialogThread`), so the render loop goes on while it is open (SmokeTest `system-dialogs-native`: a pump takes at most a few ms with a native dialog open, at most some tens of ms with Qt's own dialog).

**Open state.** As for the Dialog: `VALUE` (`bool`, default false) opens and closes it; `SET VALUE` never echoes. When the user closes the dialog (`accepted` or `rejected`), QtNative sends, in this order: `EVENT_DIALOG_SELECTION` (accepted only, not for MessageDialog), one `EVENT_DIALOG` record, `EVENT_VALUE` false (SmokeTest `system-dialogs`: accepting and rejecting closes of all five). `SET VALUE` false closes it without events. On Windows a FileDialog or FolderDialog closed before its dialog window is visible (`SET VALUE` false in the apply that opens it or right after) closes once a poll finds the window visible: Qt starts the dialog's thread from a zero timer after `open()`, a `close()` before that ended the process, and Qt's `close()` reaches only a visible window. A `DESTROY` or `RESET` after the thread started and before the window is visible closes the window once it is visible. The element's window is the one on the thread Qt started for its dialog, so other dialogs of the process (another element's, vvvv's, a library's) are never taken for it (SmokeTest `system-dialogs`). `DESTROY` of an open native dialog can block the Qt thread up to about 500 ms, after which Qt leaves the dialog's thread running (a limit of Qt's Windows dialogs). A `SET` while the dialog is open applies to the next open where the platform cannot change an open dialog.

- `TITLE` 725 (`string`, default empty): Qt's `title`; empty leaves the platform's title.
- `EVENT_DIALOG`: button 0 except at the MessageDialog; result 1 accepted (`accepted()`), 2 rejected (`rejected()`: Cancel, Escape, closing the window of the dialog).
- `EVENT_DIALOG_SELECTION` 26: `u16` value type, `u16` 0, the value encoded as in `SET_QML_PROPERTIES` ([Values](#values)); one record per accepting close, before its `EVENT_DIALOG`.

**FileDialog (63).** `FILE_MODE` 746 (`i32` Qt's `fileMode`: 0 `OpenFile` default, 1 `OpenFiles`, 2 `SaveFile`; another value is `-7`), `NAME_FILTERS` 747 (`LIST` of `STRING`, Qt's `nameFilters`, default empty = all files; the first is the selected filter), `CURRENT_FOLDER` 748 (`string` local path, Qt's `currentFolder` as a file URL, empty = Qt's default), `SELECTED_FILE` 749 (`string` local path or bare file name, Qt's `selectedFile`; in `SaveFile` a bare name is the suggested name in `CURRENT_FOLDER`; empty = none). Selection: `LIST` of `STRING`, the local paths of `selectedFiles` (one entry except in `OpenFiles`).

**FolderDialog (64).** `CURRENT_FOLDER` 748 as above. Selection: `LIST` of `STRING` with one entry, the local path of `selectedFolder`.

**ColorDialog (65).** `COLOR` 256 (`color`, Qt's `selectedColor` at the next open, default opaque white), `SHOW_ALPHA` 750 (`bool`, the option `ColorDialog.ShowAlphaChannel`, default false). Qt's own ColorDialog is not modal (`Qt.NonModal`), so the app's window stays usable while it is open: its eye dropper takes the mouse through the app's window, whose events a modal dialog in a window of its own blocks (the eye dropper picked nothing). The eye dropper picks from the windows of the process only: Qt takes the mouse with a grab of its own windows, and a click on the desktop or another app goes to that app. Selection: `COLOR` (straight RGBA, as in QML values), Qt's `selectedColor`.

**FontDialog (66).** The start font as at Text: `FONT_FAMILY` 513 (empty = the app's default family), `FONT_SIZE` 514 (`f32` pixel size; C# sends it on create and on a rescale), `FONT_WEIGHT` 515, `FONT_ITALIC` 516; QtNative sets them into Qt's `selectedFont` before an open. Selection: `FONT` value (pixel size, weight, italic, family) of Qt's `selectedFont`; a font that has only a point size is converted with the window's logical DPI. C# turns the pixel size into units as for QML values.

**MessageDialog (67).** `TEXT` 512 (`string`), `INFORMATIVE_TEXT` 751 (`string`), `DETAILED_TEXT` 752 (`string`, empty = no details button), `STANDARD_BUTTONS` 726 (`i32` Qt's `buttons`, the values of the Dialog above, default **`Ok`** 0x400, QtNative sets it on create; `0` is `-7`). A click sends `EVENT_DIALOG` with the button (`buttonClicked(button, role)`) and the result of its role as at the Dialog (`AcceptRole`, `YesRole` 1; `RejectRole`, `NoRole` 2); a close without a button (Escape, the window's close button) sends button 0, result 2. Every close sends `EVENT_VALUE` false. No selection.

### Item views

Types 68..73 are the item views ([design note](../design/item-views.md)). ListView (68) is a QtQuick ListView with reused delegates; GridView (69) is a QtQuick GridView and TreeView (70) a QtQuick TreeView on the same path (one `ItemViewModel` in QtNative, `TreeViewModel` a subclass of it, one `ItemViewRegion` and one reconciler diff in C#); TableView (71) is a QtQuick TableView on it again, with columns and two header views (72, 73), see [Tables](#tables). Their element children are the contents of the delegate slots, child i in slot i, and their rows or cells hold no data. Everything below holds for all of them unless it names one; a cell of a grid is a row of the model, and a row of a TreeView is an item of its outline.

- **Row model.** `SET_MODEL` (op 21): `u32 id`, `u32 editCount`, then per edit `u32 kind` (`vlqt_model_edit`), `i32 a`, `i32 b`, `i32 c` (unused fields 0). The edits apply in order, each to the rows the edits before it left: `RESET` 1 (a = row count; Qt drops every delegate and the scroll position), `INSERT` 2 (a = at, b = count), `REMOVE` 3 (a = at, b = count), `MOVE` 4 (a = from, b = the index of the first moved row after the move, c = count). Insert, remove and move keep the scroll position and the delegates of the other rows. An edit that does not fit the rows (or an unknown kind) stops the command there with `-7`, the edits before it stay; a payload of another length than `editCount` edits is `-2`; another element type is `-6`. C# writes the edits from a bounded diff of the items (`ListModelDiff`): common head and tail, Myers between them up to an edit distance of 64, a changed item at the same place is no edit, one removed and one inserted run of the same items is a move; above the distance a reset, or nothing if the count stayed. TreeView only: after the edits `u32 depthCount` and `depthCount` x `i32`, the depths of the rows that `RESET` and `INSERT` bring, in the order of the edits (too few depths for an edit is `-7`; depths for another view too); without it the command ends after the edits.
- **Slots.** `SLOT_ROWS` 757 (`LIST` of `I32`): per slot the row its child was built for, -1 = none; a slot shows its child only while it shows that row. C# sends it after the children of the frame. A slot that shows another row sends `EVENT_VIEW_SLOT` 27, at most one record per slot and poll.
- **Row height (ListView, TreeView).** `ROW_HEIGHT` 758 (`f32` >= 0, logical pixels, default 40). 0: each slot reaches down to the bottom of its content's bounds (the content's translation is a margin above it), at least 1 px; a slot whose content is not built for its row takes the last measured height. QtNative measures after `SLOT_ROWS` and at every poll.
- **Geometry.** Scrolling moves the Flickable's content item, not the slot contents: QtNative marks the view for the geometry poll on every `contentX`/`contentY` change and every move of a delegate, so the `SCENE_BOUNDS` of the rows follow.
- **Current row.** `VALUE` 706 (`i32`, -1 = none, default -1; a row outside the model is -1): set without an event; a new current row scrolls into view. A user change sends `EVENT_VALUE` `i32` (through `vlqtUserCount`/`vlqtUserValue` like the value inputs). Current row and selection live in a `QItemSelectionModel` on the row model, so `SET_MODEL` insert, remove and move take them along with their rows (a removed row drops out); a reset keeps the rows below the new count. C# moves its copies through the same edits and sends them after `SET_MODEL`; a value equal to QtNative's sends nothing.
- **Selection.** `SELECTION_MODE` 759 (`i32` `vlqt_selection_mode`, default `SINGLE` 1; another value is `-7`): `NONE` 0 taps and keys select nothing, `SINGLE` 1 a tap or a key move selects the current row (Ctrl+tap on the selected row clears it), `MULTI` 2 a tap or Space toggles a row, `EXTENDED` 3 a tap selects one row, Ctrl+tap toggles, Shift+tap and Shift+key select the range from the anchor (the last row tapped without Shift), Ctrl+Shift adds the range. `SELECTION` 760 (`LIST` of `I32`, any order, rows outside the model ignored): set without an event. A user change sends `EVENT_VIEW_SELECTION` 28.
- **Input.** Each delegate has a `TapHandler` (drag threshold, passive grab: a widget in the row still gets its click, a drag scrolls); a tap makes the row current, selects per mode, gives the view the keyboard focus and, without Ctrl or Shift, sends `EVENT_VIEW_ACTIVATED` 29. Keys of the focused view: Up, Down, Home, End move the current row (Ctrl: without selecting), Space selects or toggles the current row, Enter or Return activates it. ListView's own key navigation and `currentIndex` are not used.
- **Cells (GridView).** `CELL_SIZE` 761 (`vec2`, both > 0 else `-7`, logical pixels, default 100 x 100): the size of every cell, also the basis of the cells per line for the arrow keys. `FLOW` 762 (`i32`, 0 = `LeftToRight` fills a row and then the next one below, scrolls down (default); 1 = `TopToBottom` fills a column and then the next one to the right, scrolls sideways; another value is `-7`). `ROW_HEIGHT` is `-6` on a GridView, `CELL_SIZE` and `FLOW` are on a ListView. A cell has no height from its content.
- **Arrow keys (GridView).** All four move the current cell, and nothing wraps. A line has as many cells as fit into the view across the flow (`width / cellWidth` columns for `LeftToRight`, `height / cellHeight` rows for `TopToBottom`, at least 1). The two keys along a line move by one inside it and stop at its ends; the two across move by the cells of a line and stop at the first and the last line. The key is used at an edge, so it does not scroll the view. Home, End, Space and Enter are as in a ListView.
- **Tree (TreeView).** The model is an outline: one depth per row in depth-first order, normalized by QtNative (the first row 0, each next at most one deeper than the one before it); a row one deeper than the row before it is its child. `TreeViewModel` builds the parent/child indexes of a `QAbstractItemModel` from it (an index carries its row of the outline as `internalId`), and Qt's TreeView shows the expanded part. All rows of the protocol (`SLOT_ROWS`, `EVENT_VIEW_SLOT`, `VALUE`, `SELECTION`, `EXPANDED`, the events) are rows of the outline, also of hidden rows. A `SET_MODEL` command applies its edits to the outline and to current row, selection and expanded rows by row, then rebuilds the tree in one model reset (an edit can give kept rows other parents) and gives Qt the state again; the scroll position stays. C# sends the item edits with the depths of the rows they bring, or a reset with all depths when a kept row changed its depth.
- **Expanded (TreeView).** `EXPANDED` 756 (`LIST` of `I32`, any order, rows outside the outline ignored, default none): set without an event. A row under a collapsed one keeps its state and expands when it shows; a row without children is kept and expands once it has some. A user change (a press on the indicator, Right or Left) sends `EVENT_VIEW_EXPANDED` 32: count x `i32`, the expanded rows in ascending order, one record per poll with the latest state. `INDENTATION` 764 (`f32` >= 0, logical pixels, default 20, else `-7`): how far each level moves a row to the right. The TreeView is a Controls type for `SET_STYLE`: the `TreeViewDelegate` of style VLQt draws the indicator in the Indicator color and size of the view's style.
- **Keys (TreeView).** Up and Down move through the rows shown, Home and End go to the first and last row shown, Right expands the current row (or goes to its first child when it is expanded), Left collapses it (or goes to its parent); Shift+tap selects the rows shown between anchor and row. TableView's own pointer and key navigation are off.
- 763 and 765 are reserved for the item views (763 for GridView, 765 for TreeView).

#### Tables

TableView (71), HorizontalHeaderView (72) and VerticalHeaderView (73). The rows of the model are the cells of the table (decision 9 of [item-views.md](../design/item-views.md)): they fill rows of `COLUMN_COUNT` cells row-major, cell i in row i / columns and column i % columns, and the last row may be partly empty. The model holds no data, so the same `ItemViewModel` carries cells, edits, current cell, selection, taps and keys, all with cell indices. Qt's TableView shows it through `TableModelAdapter` (`type_table_view.cpp`), a table model of ceil(cells / columns) rows and `COLUMN_COUNT` columns: an edit of the cells changes only its number of rows, at the end (the cells behind the edit shift through the rows, and C# builds their contents anew), and a new column count resets it. A slot is a cell: the delegate reports its cell index (row * columns + column) as the row of a list slot, `SLOT_ROWS` 757 carries cell indices, and a delegate past the last cell shows nothing (C# builds no content for it, and a tap on it is ignored).

- **Columns.** `COLUMN_COUNT` 767 (`i32` >= 0, default 0; 0 = no cells shown). `COLUMN_WIDTHS` 790 (`f32` array, logical pixels, each > 0 else `-7`): the width of each column; C# sends one entry per column and fills the missing ones with the default width of 1.5 units, QtNative uses 100 px for a column without an entry. Qt reads the widths through `columnWidthProvider`, so QtNative calls `forceLayout` after the property. `ROW_HEIGHT` 758 (`f32` > 0 else `-7`, logical pixels, default 40) is the height of every row through `rowHeightProvider`; a row has no height from its content.
- **Current cell and keys.** `VALUE` and `EVENT_VALUE` carry the current cell. Left and Right move inside the row, Up and Down by a row (`COLUMN_COUNT` cells); they stop at the edges and past the last cell and are used there. A new current cell scrolls into view through the function `vlqtPositionCell` of the table's QML (a ListView and a GridView have `positionViewAtIndex`).
- **Selection behavior.** `SELECTION_BEHAVIOR` 792 (`i32` flags `vlqt_selection_behavior`, default `CELL` 1; outside 0..7 is `-7`, 0 counts as `CELL`): the cells one tap selects, `CELL` 1 the cell, `ROW` 2 all cells of its row, `COLUMN` 4 all cells of its column; `ROW | COLUMN` is a cross. `SELECTION_MODE` combines that set with the selection as it combines one row in a list: `SINGLE` replaces the selection with it, `MULTI` and Ctrl+tap in `EXTENDED` select it if the tapped cell is not selected and deselect it if it is, Shift in `EXTENDED` selects the range from the anchor (per flag: the cells from the anchor to the cell row by row, the rows between theirs, the columns between theirs). `SELECTION` and `EVENT_VIEW_SELECTION` carry cell indices.
- **Header views.** A header view is an element of its own (no children), placed by the patcher anywhere in the tree, usually in a Column above or a Row beside the table. `VIEW_LINK` 766 (`i32`, 0 = none) is the key it follows: a TableView carries the same property with the key it is found under. QtNative keeps the tables by key and sets the `syncView` of every header with that key to the table, also when the table comes later; a table that goes away leaves the header without a view. The keys are unique per process (C# counts them in the TableView element; the header node reads the key from the element on its `Table` pin), so a table and its headers may sit in different places of the tree. A header takes its scroll position, and the column widths (horizontal) or row heights (vertical), from the table. `COLUMN_COUNT` 767 is the number of sections (columns or rows, C# takes it from the table element) and `HEADER_TITLES` 791 (`LIST` of `STRING`) their titles; a section without an entry has an empty title. The header model is a table model that answers `headerData`; the horizontal header is as high as the element and the vertical header as wide. They draw with Qt's Basic style and take no style of their own.

### Delegates

ItemDelegate (74), CheckDelegate (75), RadioDelegate (76), SwitchDelegate (77) and SwipeDelegate (78) are QtQuick.Controls delegates that work alone and, later, inside the slots of an item view. Controls types: they take `SET_STYLE` and `SET_TEXT_STYLES`. They take `TEXT` 512, `ENABLED`, `AUTO_SIZE`, `IMAGE` 547 (the icon: `u64` image resource id, 0 = none, as at Image) and `HIGHLIGHTED` 780 (`bool`, default false); CheckDelegate, RadioDelegate and SwitchDelegate also `VALUE` (`bool`, the checked state). The events are those of their siblings, SwipeDelegate has its own:

- **ItemDelegate:** `EVENT_CLICK` for every bound element (release over it; disabled: none), like Button.
- **CheckDelegate, SwitchDelegate:** `toggled` (click, Space) is `EVENT_VALUE` `bool` after a user change only; `SET VALUE` never echoes, like CheckBox and Switch.
- **RadioDelegate:** not auto-exclusive and not checkable by the user. A click is `EVENT_CLICK` only; C# decides the group and sends the state as `VALUE`, like RadioButton.
- **SwipeDelegate:** the row follows a drag sideways and shows an action behind it. `LEFT_ACTION` 781 and `RIGHT_ACTION` 782 (`string`, default empty) are the labels of the actions behind the row; the left one shows when the row is swiped to the right. An empty label has no action, so that side cannot be swiped. `SWIPE_BEHAVIOR` 783 (`i32`, `vlqt_swipe_behavior`: 0 `STAY_OPEN` default, 1 `CLOSE_AFTER_ACTION`) says what the row does when a swipe completes. `CLOSE` 784 (`i32` counter): a new value slides the row back to position 0, with the animation of a swipe; the value itself is not kept, so C# counts every pulse. A swipe is completed when the row is fully open (Qt's `swipe.opened`, after a drag released far enough): `EVENT_LEFT_ACTION` 30 or `EVENT_RIGHT_ACTION` 31 (`u32` count since the last poll), once per swipe and not for a `CLOSE`; `CLOSE_AFTER_ACTION` closes the row right after. The position of the row, -1 (the right action fully shown) .. 1 (the left action fully shown), goes as `EVENT_VALUE` `f32` on every change (the last one of a poll counts), also while the row slides back after a `CLOSE` or an action. The click of the ItemDelegate it derives from is not reported.

**Icon.** The first `IMAGE` makes an image item inside the style's icon host (`DelegateContent.qml`); the icon is a square, 1.5 times the text size (at least 16 logical pixels), fitted, left of the text; `IMAGE` 0 hides it, an unknown resource id is `-7` and keeps the icon. The reference rules of an Image apply (the new image shows when it is Ready). **Highlighted.** The style tints the frame inside its border with the `TrackFill` color (40 % opacity); it is no style state and sends no event. The indicator of Check, Radio and Switch sits at the right edge, the text left of it.

## SET_STYLE

The resolved style of a widget, on Controls types (10..15, 19..23, 28..31, 41..50, 52..57) only; other types are `-6`. QtNative keeps a table of field by state per element and exposes it to the VL.Qt base style through the attached object `VlStyle`. There is no inheritance to children: C# resolves ([styles.md](../styles.md)).

- Without `STYLE_SET_CLEAR` the entries are laid over the table (diff); with it the table is emptied first (full send).
- An unset (field, state) falls back to (field, `NORMAL`), then to 0 or transparent. The base style values live only in C#.
- The values are color or f32. The text of a widget is not a `SET_STYLE` field: it goes as `SET_TEXT_STYLES`, one slot per state ([Text styles](#text-styles)).
- An unknown field or state is `-6`, a value type other than the field's is `-7`.
- When several states apply, the base style picks one by rank: `DISABLED` > `PRESSED` > `HOVERED` > `CHECKED` > `NORMAL`.
- Fields are grouped by part: colors 1.., Frame 32.., Indicator 96.., Track 128... (3 and 64..66 are retired: the old text fields). Lengths are logical pixels. Frame is the background of the control (Button face, TextField and SpinBox box, the padding area of CheckBox, Switch and Slider); Indicator is the Slider handle, CheckBox check mark, Switch knob and SpinBox buttons; Track is the Slider groove, Switch track and CheckBox box, and `TRACK_FILL` the filled part (Slider value, Switch on) and the TextField selection.

## ShaderEffect

An own `QQuickItem` with a `QSGMaterialShader` (not the QML ShaderEffect). Uniforms are mapped by name through the reflection of the shaders: the members of the uniform block (std140 offsets) and the `sampler2D` bindings. See [effects-and-shaders.md](../effects-and-shaders.md) for the nodes.

### Shaders

- Shaders are resources (`VLQT_RESOURCE_KIND_SHADER`, `vlqt_shader_load`): window independent, loaded in a worker (never in the frame), ids with generation like images, element references through acquire and release ([design/resources.md](../design/resources.md)).
- Path `builtin:<name>` is a shader shipped with VL.Qt: `<QtNative dir>/shaders/<name>.frag.qsb` (stage FRAGMENT) or `<name>.vert.qsb` (stage VERTEX); in the package `qt/<rid>/shaders/`, in an app `runtimes/<rid>/native/shaders/` next to `qml/`. The sources are in `src/VL.Qt.Native/shaders/`; the build bakes them with `qsb` (build time only, `qsb` is not shipped) to GLSL 100 es, 120 and 150, HLSL 50 and MSL 12. On OpenGL with a compatibility profile (Linux, e.g. NVIDIA) Qt uses the GLSL 120 variant, which has no integer `clamp`, `min`, `max` or `abs`: the sources use the float forms and convert afterwards. Any other path is a file.
- Failed with `RESOURCE_EVENT_ERROR`: not a `.qsb`, the stage of the `.qsb` is not the requested one, no variant for the backend of the process device, or a missing file. `RESOURCE_EVENT_INFO` of a shader is all 0 (no upload; each item builds its pipeline itself).
- `vlqt_shader_load_source` takes full Qt GLSL (Vulkan-style GLSL 440 as `qsb` takes it, no preamble added), copied at the call and baked by `QShaderBaker` in the worker, only for the shader language of the process backend (plus the reflection). Bakes are cached per (stage, backend, hash of the source) in the process, so going back to an earlier text is Ready without a bake. The same checks as for a `.qsb` follow the bake. A bake error ends in Failed with the compiler message (glslang, with line numbers of the source), one line per problem.

### Properties

- `FRAGMENT_SHADER` (`u64`, 0 = none: the element draws nothing) and `VERTEX_SHADER` (`u64`, 0 = Qt's default vertex shader: `qt_Vertex` location 0, `qt_MultiTexCoord0` location 1 to `qt_TexCoord0`).
- A new id keeps the old shader until it is Ready (like `IMAGE`). If the new id fails, the last Ready shader of that slot keeps drawing (live editing never goes black); a Failed shader without an earlier Ready one draws nothing.
- `BLENDING` (bool, default true, premultiplied: One, OneMinusSrcAlpha). `MESH_RESOLUTION` (ivec2, grid subdivisions x, y >= 1, default 1, 1; below 1 is `-7`).
- `SOURCE` (ref) is the Input: the element bound to the `sampler2D` named `source`, 0 = none (generative). `AUTO_SIZE` (default on): implicit size is the size of the Input; without an Input the `SIZE` counts anyway.
- Input and the elements of texture uniforms are children of the ShaderEffect (C#: Input at index 0, then the texture elements in uniform order, each once). QtNative hides them on `REPARENT` and renders them as layers (texture providers). A Group is sampled as its whole frame (also the part left of and above its origin, see [Group frame](#group-frame)) through one hidden `ShaderEffectSource` per Group, shared by Input and texture uniforms; with Input = Group the implicit size is the frame size and follows it live.

### Uniform block

As in Qt's ShaderEffect: std140, identical in the vertex and the fragment shader, starting with `mat4 qt_Matrix` (offset 0) and `float qt_Opacity` (offset 64), both set by QtNative; the shader's own members follow.

### SET_UNIFORMS

- Only on ShaderEffect elements, else `-6`. Entries without `UNIFORM_SET_CLEAR` are laid over the element's table by name (diff); with it the table is emptied first (full send). Values stay by name across shader changes.
- A member without a value is 0, a sampler without a texture samples transparent.
- Value types match exactly, no conversion: `float` F32, `int` I32, `bool` BOOL, `vec2` VEC2, `vec3` VEC3, `vec4` VEC4 or COLOR (premultiplied), `ivec2` IVEC2, `mat4` MAT4, `sampler2D` REF (an element id, a child; 0 = no texture) or U64 (image resource id). `STRING` is not a uniform type (`-7`).
- A uniform array takes a `LIST` value (header as for QML lists) with element type `F32`, `I32`, `BOOL`, `VEC2`, `VEC3`, `VEC4`, `COLOR` or `MAT4`; `MAT4` is a list element only here. The element type matches the element GLSL type by the rules above. Element `i` goes to `offset + i * arrayStride` of the reflection (std140); elements past the array length are ignored, missing ones are 0. A list for a member that is no array, a single value for an array, arrays of arrays and sampler arrays are content problems.
- Apply errors only for malformed entries: bad lengths `-2`, unknown value type or `nameLen` 0 or above `VLQT_UNIFORM_NAME_MAX` `-7`, unknown ref id `-4`. The whole command is validated before the table is touched.
- Content problems never fail the apply: unknown name, wrong type, list versus single value, arrays of arrays, the reserved names `qt_Matrix`, `qt_Opacity` and `source`, and differing uniform blocks of the two shaders go as `EVENT_ERROR` text of the element (one line per problem, empty = cleared). The C# node shows it as warning and at its `Error` output. The shader errors themselves come by `RESOURCE_EVENT_ERROR`.

### Sampler

How a `sampler2D` reads its texture. An entry of `SET_UNIFORMS` or of a SHADER link's uniform table, value type `SAMPLER` (20), name = the `sampler2D` it belongs to (`source`, the Input of a ShaderEffect, is allowed here, unlike for a texture). The 8-byte value: byte 0 filter (0 Linear, 1 Nearest; min and mag), byte 1 mip filter (0 None, 1 Nearest, 2 Linear), byte 2 address U, byte 3 address V (0 Clamp = ClampToEdge, 1 Repeat, 2 Mirror = MirroredRepeat), bytes 4..7 reserved = 0. Any other value is `-7`.

- No anisotropy (`QSGTexture` does not support it) and no layer format (a float layer stays empty under the 4x MSAA of the windows).
- The entry lives in its own table next to the uniforms; the rule is that it has the same name as the texture entry. No entry = the texture as it is (the Qt default of its source). Removing the entry needs `UNIFORM_SET_CLEAR`, like removing a uniform.
- QtNative wraps the sampled `QSGTexture` in a view with this state; the texture itself, which other items may share, is never changed.
- A mip filter other than None also acts on the element the sampler reads (`layer.mipmap`; a Group through its frame proxy): its layer is rendered with mipmaps. With several samplers on one element it has mipmaps if any asks, and none when nobody does. An image (`U64`) keeps what its load made (`VLQT_IMAGE_LOAD_MIPMAPS`): the mip filter needs mipmaps there. Without the entry nothing changes at the element.

## Effect chain

The `Effect` pin of an element is a chain of links. `SET_EFFECT_CHAIN` sends the whole chain (always a full send, no diff) in application order: the first link applies first to the element (the start of the chain in vvvv, `Previous == null`), the last one (the link at the `Effect` pin) last, like Stride TextureFX. See [effects-and-shaders.md](../effects-and-shaders.md).

- `linkCount 0` = no chain: the layer is removed. Otherwise QtNative sets `layer.enabled` and one `layer.effect` on the element's own item; the links are an item tree inside that effect item (intermediate stages hidden, each its own layer = texture provider, the last draws). Size, `TRANSFORM`, implicit size, Row and Column layout and hit test stay those of the item.
- Root `0` and input handlers are `-6`, an unknown id `-4`, an unknown link kind `-7`, lengths that do not add up `-2`. `SET` of an `EFFECT_*` key (block 832) is `-6`: the ids are only keys of `MULTI` entries.
- A rejected `SET_EFFECT_CHAIN` changes nothing: layout, ids and masks are checked before a mask or texture is parked.
- Content problems never fail the apply (unknown uniform name, wrong type, shader not ready, reserved names, negative padding or strength, a margin cut by the limit below). They are `EVENT_ERROR` text of the element, one line per problem prefixed with the link index (`link 2: ...`), empty = cleared.
- The Qt Quick software backend (`QT_QUICK_BACKEND=software`) does not draw ShaderEffects, so an element with a chain is not drawn there at all (layout and hit test unchanged).

### MULTI link

One MultiEffect run: consecutive built-in links, folded in C# per run. Entries are `u16 key` (`vlqt_multi_effect_key`, 833..855, else `-6`; 832 is unused), `u16 valueType` (the property's type, else `-7`), value like `SET`, padding to 4.

- Unset keys have Qt's defaults (all parts off, `BLUR_MAX` 32, `SHADOW_BLUR` 1, `SHADOW_SCALE` 1, `COLORIZATION_COLOR` red, `AUTO_PADDING` on, `MASK_THRESHOLD_MAX` 1). A run is applied whole: a value missing in the next send is back at its default.
- The effect area of the run is its input (the element or the previous link) plus the run's padding.

### SHADER link

One shader effect link driven by QtNative's pass driver. Body: `u16 template`, `u16 shaderCount`, `u64 shaderIds[shaderCount]`, padding (4 x f32: left, top, right, bottom in DIP, >= 0), `f32 strength`, then the uniform entries like `SET_UNIFORMS` (`STRING` is `-7`).

- Shader ids are FRAGMENT resources. Roles per template: `SINGLE` and `TWO_PASS` take one (the fragment shader), `PYRAMID` two (prefilter, composite); another count is `-7`. `pyramid_down` and `pyramid_up` are loaded by QtNative as `builtin:`.
- `strength`: unused (0) for `SINGLE` and `TWO_PASS`; the radius in DIP for `PYRAMID` (weights from radius and dpr). The step count follows the pixel size of the effect area only, so a radius change writes weights and a size or dpr change rebuilds the steps.
- `PYRAMID` gets the uniform entries in prefilter and composite alike; each takes the names it declares, and a name neither declares is an `EVENT_ERROR` line. The composite's second input is `glow` or `shadow`, whichever it declares.
- `passIndex`: `SINGLE` and `TWO_PASS` write a `float passIndex` into the shader's uniform block if it declares one: 0 in `SINGLE` and pass 1, 1 in pass 2. A shader that needs a different value per pass derives it (the motion blurs divide their length by their sample cap 64 in pass 2).
- Set by QtNative and reserved for C# (an entry of that name is an `EVENT_ERROR` line): `qt_Matrix`, `qt_Opacity`, `source`, `texelSize` (1 / pixel size of the sampled texture), `dpr`, `weight`, `elementRect`, `passIndex`, and for `PYRAMID` `base`, `glow`, `shadow`. `elementRect` (`SINGLE` and `TWO_PASS`) is a vec4 `(x, y, w, h)` of the element's own rectangle in UV of the pass area, 0 = not set; a texture element that must sit on the element and not on the area grown by earlier links (Blend layer, Displace map) maps itself with it.
- Texture uniforms: `REF` is an element object of its own that the host never reparents (like a mask); QtNative parks it hidden and renders it as a layer. An unknown id is `-4`. `REPARENT` of it while a chain samples it is `-8`; once no chain samples it, a `REPARENT` shows it again as a plain element (its layer goes off one frame later). `U64` is an image resource id.
- Shader id 0 or not Ready yet: the link passes its input through unchanged. A Failed id keeps the last Ready shader of that link (like ShaderEffect). Padding grows from link to link: each link's effect area is its input's plus its padding. The margins of all links together (padding, `PADDING_RECT`, the MULTI auto padding `BLUR_MAX` x (1 + `BLUR_MULTIPLIER`)) are cut per side to the larger side of the window, at least 1024 DIP.

### Mask

A mask applies to the neighbouring merged effects of one `MULTI` link. The mask element is an element object of its own (`CREATE`, its `SET`s and its children) that the host does not reparent. A `MULTI` entry `MASK_SOURCE` with `ref <maskId>` attaches it to those merged effects (effect area = theirs); `ref 0` detaches it.

- QtNative puts the mask item into a hidden frame item under the window root that serves as texture source (`visible` false, `layer.enabled` true), so it never counts for the element's layout, auto size, `childrenRect`, hit test or `REPARENT` indices.
- Position: the mask lies in the coordinates of the element's parent, like a sibling (its `SIZE`, `ANCHOR` and `TRANSFORM` as for an element in that parent, unstretched): a mask covers exactly the pixels it would cover as a sibling. Moving the element (`TRANSFORM`, `ANCHOR`, a size change with an anchor other than top left, a drag offset, a Row or Column layout position) leaves the mask window in place.
- Inside the frame, the mask sits in an item whose matrix is the inverse of the element's parent mapping (x/y, anchor placement, `TRANSFORM` around the anchor, drag offset), updated on change. The frame's `layer.sourceRect` is bound to the effect area (element plus padding: `AUTO_PADDING` grows it for blur and shadow, `PADDING_RECT` otherwise), so the texture covers exactly the effect area. A rotated or scaled element therefore samples the mask exactly as well; the texture is rendered in the element's own units, so a scaled-up element gets a correspondingly coarser mask.
- Outside the mask's content alpha is 0 (the element is invisible there, `MASK_INVERTED` flips it). Content of the mask's children outside its item rectangle counts.
- `ref 0` detaches the mask; it stays parked and hidden until a `REPARENT`, which shows it again, or its `DESTROY`. `DESTROY` of an attached mask detaches it first; `DESTROY` or `RESET` of the element destroys its attached mask too. A used mask item is deleted one frame later.
- `REPARENT` of an attached mask, and attaching the element itself, an ancestor, an element that has a parent or one attached elsewhere, is `-8`.

## QmlElement

`VLQT_ELEMENT_TYPE_QML` loads a user `.qml` file into the element tree; see [user-qml.md](../user-qml.md) and [design/user-qml.md](../design/user-qml.md). The element is an item that holds the instance of the file's root, which must be a `QQuickItem` (else `EVENT_ERROR`).

- `QML_SOURCE`: absolute file path, empty = nothing loaded. It is compiled from a `file:` URL, so relative imports resolve.
- `QML_RELOAD`: `i32` counter, initially 0. A new value clears the engine's component cache for the URL and builds a new instance, re-applying every property set so far. A version that brings no instance (missing, does not compile or create, root is not an `Item`) leaves the running one of the same source in place, with an `EVENT_ERROR`, and sends `EVENT_QML_PROPERTY` again for the properties it has reported. The C# side bumps it when the file or its neighbours change.
- Size: `AUTO_SIZE` on takes the root's `implicitWidth` and `implicitHeight`; off, `SIZE` sets width and height of the root.
- Compile, load and type errors arrive as `EVENT_ERROR` (file:line), empty = cleared.
- Patch to QML: `SET_QML_PROPERTIES` sets properties of the root by name. Only on QML elements, else `-6`. Entries are encoded like `SET_UNIFORMS` entries, and `STRING` is allowed (`u32` byte length plus UTF-8, padded to 4, as in `SET`). Allowed types: F32, I32, BOOL, STRING, COLOR, VEC2, VEC3, VEC4, RECTF, LIST (a `list<T>` property or a `Spread`; the layout is in `protocol.h`, the rules in [List values](../design/user-qml.md#list-values)), DATE_TIME (milliseconds since 1970 UTC, `INT64_MIN` = no date) and FONT (pixel size, weight, italic, family; C# converts the size from units with the mapping of the scene, as for `Text`). DATE_TIME and FONT go nowhere else: `SET` refuses them, `SET_UNIFORMS` too. An unknown name, an unsupported type or a failed `QVariant` conversion does not fail the apply: it is an `EVENT_ERROR` line of the element and the value is ignored.
- QML to patch: of the properties and signals declared in the root of the user file (not those inherited from Item):
  - `EVENT_QML_PROPERTY`: one per property per poll, with its last value. Not sent when the change came from `SET_QML_PROPERTIES` (no echo, like `EVENT_VALUE`).
  - `EVENT_QML_SIGNAL`: every emitted signal is kept, in order (cap 256 per poll, then one `EVENT_ERROR` line "signals dropped"). A list property or argument is sent as `LIST` when its elements have one wire type, a list of mixed elements as its JSON string (`VALUE_TYPE_STRING`); arguments of other unsupported types are sent as their string form.

## Text styles

`SET_TEXT_STYLES` (op 19) sends the style table of an element (`Text` or a widget): `u32 id`, `u16 count`, `u16 flags`, then `count` entries. It is a field list like `SET_STYLE`: only set fields are sent, so "unset = inherited" costs nothing. The layout and the field enum (`vlqt_text_style_field`) are in `protocol.h`; C# writes it with `TextStyleWriter`.

- An entry is `u16 slot`, `u16 field`, `u8 valueType`, 3 bytes 0, then the value. A slot is created by its first entry. The slot meaning depends on the element: on `Text` and `Rich Text`, slot 0 is the `Style` pin; `Rich Text` uses slots 1..12 for the role styles (slot = `vlqt_text_role`, [`RICH_TEXT`](#property-blocks)) and slots from `TEXT_STYLE_FIRST_SPAN_SLOT` (13) on for the styles of runs ([Rich text runs](#rich-text-runs)), `Text` ignores slots above 0; on a widget, the slot is the style state (`NORMAL` 0 .. `CHECKED` 4).
- `valueType` is the one type of the field. `UNSET` (no value follows) makes the field unset again, so the value below it (the pin of the element) shows. A field not named keeps its value.
- `VARIABLE_AXES` is `TAG_F32_LIST` (`u32 count`, count × (`u32 tag`, `f32 value`)), `FEATURES` is `TAG_U32_LIST` (tag, `u32 value`). Tags are packed big-endian (`'w'<<24 | 'g'<<16 | 'h'<<8 | 't'`), a later duplicate wins, an empty list is a set value ("none"), unlike `UNSET`.
- Flag `CLEAR` empties every slot first (full send, for example after the element is rebuilt); the slots in use must then be written in full.
- `Text` and `Rich Text`: the apply lays the set fields of slot 0 over the properties of the element (cascade: properties < `Style`); on `Rich Text` the result is the default font and text color of the document. Lengths are logical pixels; C# converts them from units with the mapping of the scene.
- Widget: `VlStyle` builds one `QFont` and text color per state from its slot (the same code as `Text`, `elements/text_style.cpp`); the base style binds `VlStyle.text.font` and `VlStyle.text.color` of the current state. Each slot is the complete text style of its state: C# lays the fields of `Normal` under the other states before sending (`StyleWriter.WriteText`, `TextStates.Resolve`), QtNative does no fallback between slots. An unset field keeps the Qt default. Font size and letter spacing are DIP, with no unit conversion (as the rest of the widget style).
- Only `Text`, `Rich Text` and the widgets (Controls types) accept it; on another element type the command is rejected (`-6`).
- C# sends a field-level diff against what QtNative holds: a changed axis value sends the one field `VARIABLE_AXES` (on a widget once per state whose resolved value changed); with nothing changed no command is written. The writer takes the element id and the slot only, so any element type can use it.

## Resources

Resources are window independent and have their own status queue (`vlqt_res_poll`). Ids are `u64`, assigned by QtNative: index (low 32 bits) and generation (high 32 bits). See [design/resources.md](../design/resources.md).

- States: Pending, Decoding, Uploading, Ready or Failed, then Released; Released is never sent, because the host released the id before. No record comes after `vlqt_res_release`.
- `RESOURCE_EVENT_ERROR` (Failed) is sent before its `STATE`. `RESOURCE_EVENT_INFO` (width, height, format, uploaded bytes) is sent before `STATE Ready` and after each replacement. `RESOURCE_EVENT_WARNING`: at most one per resource.
- Replacement: new content on a Ready id keeps it Ready (the old texture is visible) until the new upload is complete.

### Pixel formats

`vlqt_image_set_pixels` takes VL `PixelFormat` numbers (VL.Core `PixelFormat.cs`, append-only):

- Direct: `R8G8B8A8` 7, `B8G8R8A8` 9, `R8G8B8X8` 6, `B8G8R8X8` 8 (X: alpha forced to 255).
- Converted to RGBA8: `R8G8B8` 4, `B8G8R8` 5, `R8` 1 (grey).
- Reduced to 8 bit, with one `RESOURCE_EVENT_WARNING` per resource: `R16` 2 (grey), `R32F` 3 (grey, [0,1]), `R32G32F` 11 (R, G, 0), `R32G32B32A32F` 10, `R16G16B16A16F` 12.
- Anything else (Unknown 0, newer numbers): Failed with `RESOURCE_EVENT_ERROR`.

Input that is not premultiplied is premultiplied in the worker; `row_bytes > width * bpp` (padding) is copied row by row. The texture is RGBA8 or BGRA8, 8 bit premultiplied (`RESOURCE_EVENT_INFO` format 7 or 9).

### Snapshots

`vlqt_snapshot_start` grabs an element with `QQuickItem::grabToImage`: asynchronous, done after the next render of its window, never `grabWindow`. States: Pending, Decoding (grab in flight), Ready or Failed; a new snapshot on a Ready id keeps it Ready (the previous pixels stay readable) until the new one is done. `RESOURCE_EVENT_INFO`: width, height, format 9 (B8G8R8A8, premultiplied), bytes of the CPU copy (`width * height * 4`). Failed with `RESOURCE_EVENT_ERROR` when the element is unknown in the window, the window is not exposed (an offscreen scene: not bound), the element or window is destroyed during the grab, or the grab is refused.

### Audio tap

`VLQT_RESOURCE_KIND_AUDIO_TAP` (`resources/audio_tap.h`) delivers the sound of a Video element as interleaved float samples for VL.Audio ([video-audio.md](../video-audio.md)). The contract between QtNative and C#:

- **Lifetime.** C# creates the resource (`vlqt_res_create`) and fixes its format once with `vlqt_audio_tap_init` (channels 1..`VLQT_AUDIO_TAP_MAX_CHANNELS`, sample rate `MIN` to `MAX`, always float). It goes Pending, Decoding, Ready at once (external content: no worker, no upload); `RESOURCE_EVENT_INFO` has width = channels, height = sample rate, format 0, bytes = ring size. The format never changes: a new VL.Audio sample rate means a new tap; C# sets the new id on the Video and releases the old one. A tap is freed like any resource (host release and no element reference); a read of a freed id returns `VLQT_ERR_UNKNOWN_ID` (`-9`) and never touches freed memory. At most 64 taps live at once; init refuses more (`VLQT_ERR_BAD_ARGUMENT`).
- **`VLQT_PROPERTY_AUDIO_TAP` (Video).** A tap id other than 0 attaches a `QAudioBufferOutput` in the tap's format to the element's `QMediaPlayer` and sets the player's `audioOutput` to null: Qt's own sound is off and the player runs on the system clock (with an output, even at volume 0, Qt syncs the picture to the audio device with about 200 ms start offset and seconds of slewing). There is no separate flag: a tap always means Qt is silent, and 0 restores the `AudioOutput`. C# swaps from one tap to the next without a 0 in between, so Qt never plays a burst. The tap hangs on the player of the item, never on the `QQuickWindow` (the window is replaced on an MSAA change; items move with it). The element holds an element reference on the tap.
- **One player per tap.** A second element with a tap id another element writes into is muted (no Qt output, no tap) and the property is refused (`ApplyBadValue`); it stays muted until its property changes. Bad ids (unknown, wrong kind, not Ready) are `ApplyBadValue`, and Qt's output stays as it was.
- **Clock.** All times are ns of one monotonic clock, `vlqt_audio_tap_now_ns()`: `std::chrono::steady_clock`. On Windows that is the QueryPerformanceCounter, so it equals `Stopwatch.GetTimestamp()` converted to ns (`ticks / f * 1e9 + ticks % f * 1e9 / f`, `f = Stopwatch.Frequency`); on Linux `CLOCK_MONOTONIC`, also Stopwatch's clock. C# may use either.
- **Producer (QtNative).** `audioBufferReceived` runs on a worker thread of the player (`Qt::DirectConnection`; the thread changes with the source, still one producer per tap). It copies the samples into a lock-free SPSC ring (about 500 ms) and stores per buffer: emit time (`vlqt_audio_tap_now_ns` at the signal), media start time (us), playback rate and frame count. No QObjects, no locks, no allocation on that thread. Sample `k` of a buffer is due (leaves the speaker, before any output latency) at `emitTime + k * 1e9 / (sampleRate * rate)` ns: Qt emits a buffer when its start is "now" on the player clock, in step with the matching video frame (within about 1.5 ms in the spike). Its media time is `startTime + k * 1e6 / sampleRate` us (the samples are media content, not rescaled by the rate).
- **Discontinuity.** The producer raises the discontinuity counter and starts a new segment; frames of the old segment still in the ring are dropped by the reader before it delivers new ones (flush). Raised on: source change (media start time jumps back), rate change, the first buffer after a pause (gap in wall time; once per resume, also when Qt delivers that buffer before it reports Playing), ring overrun (the buffer that did not fit is dropped, `overrun_frames` grows by its frames) and attach of the tap. Not on a loop wrap: Qt's audio start time keeps counting across passes without a gap.
- **Reader (C#, audio thread).** `vlqt_audio_tap_read` (`vlqt.h`) takes no lock, allocates nothing, never frees a tap and never blocks on the main thread; any thread, one reader per tap at a time (the ring has one reader). One call delivers frames of one segment only (it stops at a segment boundary). `dst != NULL` copies and consumes up to `maxFrames` frames; `dst == NULL` consumes (drops) up to `maxFrames` frames without copying, which is how C# drops samples to catch up; `maxFrames == 0` reads the state only. The state describes the first frame the call delivered or dropped (or the next one in the ring when it moved none). Resampling, inserting silence or samples, the sync loop and Volume are C#'s job; QtNative delivers raw frames.

## Pointer and key input of offscreen scenes

`vlqt_offscreen_send_pointer` and `vlqt_offscreen_send_key` (`vlqt.h`) are not part of the command buffer; their constants (`vlqt_pointer`, `vlqt_pointer_device`, `vlqt_key_event`) sit in `protocol.h` for the mirror. `POINTER_LEAVE` ends hover and ignores x and y; `POINTER_CANCEL` is for touch and pen when the system cancelled the point (`TouchCancel`). A pen is delivered as a stylus, as in a window on Windows. See [design/offscreen-input.md](../design/offscreen-input.md).

## Rich text runs

`SET_RICH_TEXT` (op 20) sends the whole run list of a `Rich Text` element: `u32 id`, `u32 runCount`, then per run `u16 kind` (`vlqt_rich_text_run`), `u16 slot`, `u16 role`, `u16 0`, `u32 textLen`, UTF-8 text, padding to 4, `u32 linkLen`, UTF-8 link, padding to 4. C# writes it with `RichTextWriter` from a `RichText` chain.

- Kinds: `SPAN` 1 is text with its style slot, role and link; `PARAGRAPH` 2 starts a new block with its slot and role (a paragraph before any text styles the first block instead of adding an empty one); `LINE_BREAK` 3 is U+2028 in the block. Text and link of a paragraph or a line break are ignored; a new line in a span (`\n`, `\r\n`, U+2029) becomes U+2028, so blocks come only from paragraphs.
- `slot` is 0 (no style of its own) or a slot of `SET_TEXT_STYLES` from 13 on; `role` is 0 or `vlqt_text_role`. Another kind, a role above 12, a slot 1..12, a truncated run or bytes after the last run reject the command (`-7` or `-2`) and change nothing. Only `Rich Text` accepts it (`-6`).
- Slots: C# gives one slot to each distinct `TextStyle` instance of the chain, numbered from 13 in the order of first use (`RichText.RunSlots`). Spans fed by one style share its slot, and a style that changes its values keeps its slot, so animating the weight of one span sends one `VARIABLE_AXES` field of one slot and no runs. Runs are sent again only when kind, text, slot, role or link of a run differ from the list QtNative holds; a slot no longer used is unset field by field.
- Cascade of a span, field by field over the default font of the document (properties < slot 0): paragraph role < paragraph style < span role < span style; a link sets the anchor and its href (`anchorAt`). A role is Qt's look of its tag with the role style laid over it, taken from a parse of the tag alone with the role style sheet (`<b>x</b>`, `<h1>x</h1>`; Code takes `<pre>` for a block), so a role looks the same as in Html. On a paragraph, H1..H6, Quote, ListItem and Code also give the block format (heading level, margins, list, `<pre>`); consecutive ListItem paragraphs form one list. Axes and features are laid per tag over those of the default font, in the order of the layers. The line height of a style applies to the block of a paragraph only; the `LINE_HEIGHT` property goes to the blocks without one of their own.
- QtNative builds the document with cursor inserts and keeps, per slot and per role, the ranges whose format reads it. A changed slot or role sets the merged format of these ranges again (no rebuild; Qt lays out the changed blocks). The explicit font sizes of runs follow Autofit. `vlqt_test_text_font` counts builds and re-applied slots and ranges.

## Change the protocol

1. Edit `protocol.h`: constants one per line, explicit values, no expressions; bump `VLQT_ABI_VERSION` on every change to a constant, a struct layout or an exported signature.
2. Mirror it by hand in `Protocol.cs` (naming rule in the head comment of `protocol.h`).
3. Run the drift tests (`dotnet test src/VL.Qt.Tests --filter "FullyQualifiedName~DriftTests|FullyQualifiedName~NativeLayoutTests"`).
4. Add the decoder in `scene/commands.cpp`, the writer in `CommandWriter`, and a test; describe the meaning here, not in the header.
