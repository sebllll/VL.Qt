# Item views

An **item view** shows a long list, a grid, a table or a tree of items and builds only the rows that are on screen. A list of 100 000 items costs about thirty rows, not 100 000: when a row scrolls out, its slot is handed to the row that scrolls in. `ListView`, `GridView`, `TableView` and `TreeView` (category `Qt.Widgets.View`) are the item views; the widgets you put into a row are the [delegate widgets](#delegate-widgets) (`Qt.Widgets.Delegate`).

Use an item view for more than a few dozen rows. For fewer, a `Column` with a spread of elements is simpler and every element exists in the patch. Why the views are built this way: [design/item-views.md](design/item-views.md).

## The region

A view is a **region**, like `ForEach`: the patch inside it describes one row (one cell in a `GridView` or `TableView`). Qt decides how often it is needed. The region runs once per **slot**, a row that Qt keeps alive: the rows in view plus a few above and below. `Slot Count` shows how many there are; it does not grow with `Items`.

Inside the region you get the inputs of the row and give back the element of the row:

| Inside the region | Type | In | Meaning |
|---|---|---|---|
| `Item` | the type of `Items` | all | the item of the row |
| `Index` | int | all | the index of the item in `Items`; in a `TableView` the index of the cell |
| `Is Current` | bool | all | the row (cell) is the current one |
| `Is Selected` | bool | all | the row (cell) is in `Selection` |
| `Depth` | int | `TreeView` | the level of the row, 0 = top level |
| `Is Expanded` | bool | `TreeView` | the row shows its children |
| `Has Children` | bool | `TreeView` | the item after the row is deeper |
| `Row`, `Column` | int | `TableView` | the row and the column of the cell: `Index` / `Column Count` and `Index` % `Column Count` |
| `Element` | element | all | **output:** what the row shows; connect a [delegate widget](#delegate-widgets) or a `Row` of widgets |
| `Item` | the type of `Items` | all | **output** (optional): the item as the widgets in the row changed it, see [Editing items](#editing-items) |
| `Remove` | bool | all | **output** (optional): true removes the row (in a `TableView` the whole row of the cell), see [Removing rows](#removing-rows) |

Border control points carry values into the region from outside (a style, a color), as with any region. The region has no `Items` splicer: the item arrives as a value, so the items can be of any type, records included.

### The row is a slot

**State belongs to the slot, not to the row.** A `CheckBox` or a `TextField` inside the region has its own channel per slot. When Qt hands the slot to another row, that channel goes with it. So:

- Everything that is a property of the row has to come from the items (`Item`, `Index`) and go back into the items (the `Item` output into `Items Channel`).
- A widget channel inside the region (a `CheckBox` value, a text typed into a `TextField`) is not remembered for the row. Scroll away and back and the slot shows another row's state.
- Nodes in the region keep their usual state per slot (an animation, a counter): every visible row has its own. Every slot runs every frame, so rows can animate.

**One frame of latency for new rows.** Qt makes or reuses a slot while it lays out; the patch learns which row it shows and fills it in the next frame. A row that scrolls into view can be empty for one frame; it is never wrong. Qt's cache margin hides this when you scroll normally; a very fast flick can show it.

## Items and the model

`Items` is a plain spread of any type. The view compares it with the spread of the last frame:

- The same spread, or a new one with the same content, costs a comparison and changes nothing.
- An inserted, removed or moved item keeps the scroll position, the current row, the selection and (in a `TreeView`) the expanded rows; they move along with the items.
- If more than a few dozen items change at once, the view starts over: the scroll position and the rows reset. If only the content of the items changes while the count stays the same (live values), nothing resets.

The rows hold no data. A changed item only changes the elements of the slot that shows it.

### Row Height, Cell Size, Column Widths

| Pin | View | Meaning |
|---|---|---|
| `Row Height` | `ListView`, `TableView`, `TreeView` | height of every row in units of the renderer's `Space`; the content is placed in it like in a `Group`. Equal rows are Qt's fast path |
| `Row Height` 0 | `ListView`, `TreeView` | each row reaches down to the bottom of its content (its translation is a margin above it). The height is known one frame after the row appears, so the rows below can jump once |
| `Cell Size` | `GridView` | width and height of every cell |
| `Flow` | `GridView` | `LeftToRight` fills a row and scrolls down, `TopToBottom` fills a column and scrolls sideways |
| `Column Count`, `Column Widths` | `TableView` | the number of columns the items fill row by row, and the width of each; a column without an entry is 1.5 wide |
| `Indentation` | `TreeView` | how far each level moves a row to the right |

## The way back

| What | Pin | Meaning |
|---|---|---|
| Current row | `Current Index` (channel) | the row with the focus, an index into `Items`, -1 = none. A tap or the arrow keys write into it, the patch can set it and the view scrolls to it |
| Selection | `Selection Mode`, `Selection` (channel) | `Selection Mode`: `None`, `Single` (default), `Multi` (a tap toggles a row), `Extended` (Ctrl+tap toggles, Shift+tap selects a range). `Selection` holds the selected rows |
| Selection Behavior | `Selection Behavior` (`TableView`) | what a tap on a cell selects, see [TableView](#tableview) |
| Activated row | `On Activated` | the index of the row that was tapped (without Ctrl or Shift) or confirmed with Enter, for one frame; -1 otherwise |
| Expanded rows | `Expanded` (channel, `TreeView`) | the expanded rows; the indicator, Right and Left write into it |
| Edited items | `Items Channel` (optional) | the channel that also feeds `Items`: the view writes the edited items into it |
| Removed rows | `On Removed` | the indices of the rows removed since the last frame, see [Removing rows](#removing-rows) |

- **All indices are indices into `Items`**, not Qt's visible rows. They stay valid when a row is hidden under a collapsed one.
- The channels follow the rule of all channels in VL.Qt: Qt writes with the author "Qt", the patch writes by a value; the user's change wins in a frame with both. A plain value or an IOBox on `Current Index` is the start value and sets the row whenever it changes.
- Keys work while the view has the focus: Up, Down, Home, End move the current row (Shift extends the range in `Extended`, Ctrl moves without selecting), Space toggles in `Multi`, Enter activates. A new current row scrolls into view.

### Editing items

Widgets inside a row change the item, not the slot. Connect the changed item to the region's `Item` output and the optional channel that also feeds `Items` to `Items Channel`:

1. A `CheckDelegate` in the row shows a field of the item (say `Done`); you build the item with the field set to the delegate's `Value` and connect it to the `Item` output.
2. When the output of a slot differs from the item of its row, the view writes `Items` with that item replaced into `Items Channel`.
3. `Items` changes, the row shows the new item.

An unconnected `Item` output writes nothing. The first run of a slot for a row only sets the baseline, so showing a row never edits it.

### Removing rows

A `SwipeDelegate` that the user swipes to its action gives a bang (`Left Bang`, `Right Bang`). Connect the one that means "delete" to the region's `Remove` output: the view removes the row from `Items Channel` and reports its index in `On Removed`, a spread of the indices removed since the last frame. Without `Items Channel` the view has nothing to remove from, and only `On Removed` reports the request: remove the items in the patch.

A `TreeView` removes the row together with its subtree, and only when `Depth Channel` is connected as well (the channel that also feeds `Depth`), so items and depths stay in step; otherwise it only reports the removed indices in `On Removed`. A `TableView` removes the whole row of the cell that raises `Remove`: all `Column Count` items of that row (fewer in a partly empty last row), so the table stays rectangular; `On Removed` lists them all.

## ListView and GridView

`ListView` shows the rows one below the other, `GridView` the cells in rows and columns. Both have the region of the table above, `Size` and the pins of the way back. Help: `HowTo Show a Long List with ListView`, `HowTo Show Items in a GridView`.

`GridView` moves the current cell with all four arrow keys.

## TableView

Experimental, like the header views, `TreeView`, `FlattenTree` and the delegate widgets: pins and behaviour can still change.

`TableView` puts one item into each cell, row by row in `Column Count` columns, like `GridSpread`: item i is in row i / `Column Count` and column i % `Column Count`. The table has as many rows as the items fill; the cells past the end of `Items` in the last row stay empty. The region runs once per cell with `Item`, `Index`, `Row` and `Column`. `Current Index`, `Selection`, `On Activated` and `On Removed` are cell indices into `Items`, as in a `GridView`. Left and Right move the current cell inside its row, Up and Down by a row.

`Selection Behavior` sets what a tap on a cell selects; the flags combine:

| `Selection Behavior` | A tap selects |
|---|---|
| `Cell` (default) | the cell |
| `Row` | all cells of its row |
| `Column` | all cells of its column |
| `Row \| Column` | a cross: its row and its column |

`Selection Mode` decides how that set joins the selection, as one row does in a list: `Single` replaces the selection with it, `Multi` (and Ctrl+tap in `Extended`) adds it, or takes it out when the tapped cell is selected, and Shift+tap in `Extended` selects from the last tapped cell to this one (the cells between them, or the rows or columns between theirs). `Is Selected` is true per cell.

### Header views

`HorizontalHeaderView` (titles above the columns) and `VerticalHeaderView` (titles beside the rows) are nodes of their own; put them in a `Column` above or a `Row` beside the table. They scroll with the table and take the width of its columns or the height of its rows.

- The pin `Table` takes the output of the `TableView` node. That link is all: no name, no key to type.
- `Titles` is a spread of strings; a column without an entry has an empty title.
- `Table` has to be the table's own output, not an element that wraps it (`Group`), and the header and the table have to be in the same `Renderer`.

Help: `HowTo Show a Table with TableView`.

## TreeView

A tree is an **outline**: `Items` in depth-first order (a node, then its children) and `Depth`, one number per item (0 = top level, a row one deeper than the one before it is its child), like a table of contents. A folder listing or a file is patched to an outline without recursion. A row with deeper rows after it has children and an indicator that expands and collapses it.

`FlattenTree` makes the outline from a tree of VL.CoreLib (`IReadOnlyTree`, nodes with `Children`): connect `Items` and `Depth` of `FlattenTree` to the `TreeView`. `Include Root` decides whether the root is the first row or its children are the top level. It builds the outline anew only when a node, a `Children` list or its count changed.

The region holds the content of a row, right of the indentation and the indicator. The indentation and the indicator come from the `TreeView`: `Indentation`, and `Style` for the indicator (its `Indicator` color and size). Help: `HowTo Show a Tree with TreeView`.

- `Expanded` holds the expanded rows. A row under a collapsed one keeps its state and shows it when its parent expands.
- `Selection` and `Current Index` keep their rows while they are hidden under a collapsed one.

## Delegate widgets

`ItemDelegate`, `CheckDelegate`, `RadioDelegate`, `SwitchDelegate` and `SwipeDelegate` (category `Qt.Widgets.Delegate`) are widgets like `Button` and `CheckBox`: a row with a `Text`, an optional `Icon` and a `Style`. They know nothing about a view and work alone in a `Column`. In an item view you connect them to the row: `Text` from `Item`, `Highlighted` from `Is Current` (or `Is Selected`).

| Widget | What it adds to the row | Reports |
|---|---|---|
| `ItemDelegate` | a click on the row | `Bang`, `On Click` channel |
| `CheckDelegate` | a check box on the right | `Value`, `Channel`, `Has Changed` |
| `RadioDelegate` | a radio button; all radios of a group share one `Value` channel and have their own `Index` | `Value` channel, `Checked` |
| `SwitchDelegate` | a switch on the right | `Value`, `Channel`, `Has Changed` |
| `SwipeDelegate` | an action behind the row on its left and on its right, shown by a swipe | `Left Bang`, `Right Bang`, `Position`, `On Left Action`, `On Right Action` |

Inside a view, remember [the row is a slot](#the-row-is-a-slot): the `Channel` of a delegate is per slot, so a `CheckDelegate` there has to show a field of `Item` and send the change out through the `Item` output. Style: [styles.md](styles.md#delegates). Help: `HowTo Use Delegate Widgets`.

## Limits

- Experimental: `TableView`, the header views, `TreeView`, `FlattenTree` and the five delegate widgets; pins and behaviour can still change before the nodes lose the flag ([versioning.md](versioning.md)).
- A row that comes into view is empty for one frame; `Row Height` 0 can make rows below move once.
- `TableView` has one height per row and one width per column; merged cells, sorting and dragging a column are not offered.
- `Items` of any type, but the indices in the way back are `Items` indices: after a sort or filter outside the view, set `Current Index`, `Selection` and `Expanded` yourself.

## Help patches

- [HowTo Show a Long List with ListView](../help/Qt/HowTo%20Show%20a%20Long%20List%20with%20ListView.vl)
- [HowTo Show Items in a GridView](../help/Qt/HowTo%20Show%20Items%20in%20a%20GridView.vl)
- [HowTo Show a Table with TableView](../help/Qt/HowTo%20Show%20a%20Table%20with%20TableView.vl)
- [HowTo Show a Tree with TreeView](../help/Qt/HowTo%20Show%20a%20Tree%20with%20TreeView.vl)
- [HowTo Use Delegate Widgets](../help/Qt/HowTo%20Use%20Delegate%20Widgets.vl)

For contributors: the region, the model edits and the protocol are in [design/item-views.md](design/item-views.md) and [contributing/protocol.md](contributing/protocol.md#item-views).
