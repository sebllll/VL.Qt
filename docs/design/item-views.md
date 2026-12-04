# Item views

**Status: decided (2026-12-04); the delegate region is carried by a spike, the ListView model, protocol and way back, GridView, TableView and TreeView on the same path are built, the rest of the implementation is in progress.** The design below is decided in [#526](https://github.com/sebllll/VL.Qt/issues/526). It covers how a spread or a tree from vvvv becomes the model of a Qt item view (ListView, GridView, TableView, TreeView) and how a patcher builds the row template (delegate), so that Qt builds only the visible rows and reuses them while scrolling. Code it would touch: `src/VL.Qt/Nodes/Widgets/` (category `Qt.Widgets.Delegate`), `src/VL.Qt/Reconciliation/`, `src/VL.Qt.Native/elements/` (a new `type_views.cpp`), `protocol.h`. User page: none yet.

## Context

An item view shows a model through a delegate. Qt creates delegate instances only for the rows in the viewport plus a cache margin (`cacheBuffer`, `displayMarginBeginning/End`), and with `reuseItems` (default in TableView and TreeView, opt-in in ListView) it puts a delegate that scrolls out into a pool and hands it the next row that scrolls in (attached signals `pooled` and `reused`). A model of 100 000 rows costs about 30 items. That is the reason for item views; a `Column` with a spread of 100 000 elements costs 100 000 items.

The model is a `QAbstractItemModel`. Delegates read its data through roles (`required property string display`, `index`, `row`, `model`). The model announces changes with `beginInsertRows`/`endInsertRows`, `beginRemoveRows`, `beginMoveRows` and `dataChanged`; a `modelReset` drops every delegate, the current index and the selection. TreeView (Qt 6.3) needs a hierarchical model (parent/child indexes) and flattens it into rows itself; its `TreeViewDelegate` gets `depth`, `expanded`, `hasChildren`, `isTreeNode`, `current` and `selected` as required properties, and the view has `expand(row)`, `collapse(row)` and the signals `expanded`/`collapsed`. TableView adds columns, `HorizontalHeaderView`/`VerticalHeaderView` read `headerData` and follow the table through `syncView`. Selection is an `ItemSelectionModel`.

VL.Qt today:

- **The patch owns the state** and builds an element tree each frame; the reconciler diffs it with the mirror of the last frame and writes commands ([reconciler.md](reconciler.md)). Identity is position plus type ([reconciler-identity.md](reconciler-identity.md)); one element node is one feedback slot, and an element shown at several places merges its events ([events-and-interaction.md](events-and-interaction.md#an-element-shown-at-several-places)).
- **Nearest precedents.** `ComboBox` and `Tumbler` send their model as one `SET ITEMS` (a string list, Qt resets the index, C# resends `VALUE`), no roles, no diff. The navigation hosts (TabBar, SwipeView, StackView, Drawer) place their children through the native hook `TypeDef::attachChild`, so a child need not become a direct child item ([protocol.md](../contributing/protocol.md), section Navigation). User QML sends lists as `VLQT_VALUE_TYPE_LIST`, at most 65 536 elements ([user-qml.md](user-qml.md#list-values)).
- **The node set** lists "Repeater, ListView, GridView, models: none, a spread of elements is the model; virtualised views would hide which elements exist" ([nodeset.md](nodeset.md)). The widget issue [#446](https://github.com/sebllll/VL.Qt/issues/446) has since decided that item views and delegates are wanted.
- **vvvv libraries** do not virtualise. VL.ImGui builds every row each frame (`ListBox` loops over `Items`, `TableRetained` over its columns, `TreeNode` nests and keeps open/closed in a `Collapsed` channel), which is cheap in an immediate-mode GUI. VL.Core offers custom regions written in C# (`IRegion<TInlay>`, `[Region]`, `VL.Core/src/CustomRegionInterfaces.cs`): the region gets a factory for the patched inlay and may create as many inlay instances as it wants, each with its own state, with splicers like `ForEach`.

The core problem is the delegate: the patch must describe a row, but Qt decides when and how often a row exists, and the reconciler walks one tree per frame on the main thread, never inside Qt's layout.

## Design

### Overview

The proposal: **a view node is a region; its inlay is the delegate; one inlay instance per pooled Qt delegate (slot).** QtNative owns a model that holds only the row structure (count, tree, nothing of the data), creates the delegate slots and tells C# which row each slot shows. The view node evaluates the inlay once per slot with the data of that row and outputs the results as the children of the view element. The reconciler diffs them like any children; QtNative's `attachChild` puts child *i* into slot *i*.

```mermaid
sequenceDiagram
    participant P as View node (region)
    participant R as Reconciler
    participant Q as QtNative view
    P->>R: view element: model edits + children[slot] = inlay[slot](row data)
    R->>Q: SET_MODEL edits, SETs into existing slot children, CREATE + attachChild for new slots
    Q->>Q: layout (pump): create, pool or reuse delegate slots
    Q-->>P: EVENT slot -> row (poll), current, selection, expanded
    Note over P: next frame: inlay[slot] gets the new row
```

### Model

- **Data stays in C#.** The model in QtNative carries no roles: the patched delegate reads the row value inside the region, so a `Spread<T>` of any type works (records, strings, `QtImage` handles), and nothing per row crosses the wire except what the visible delegates draw. Changed row content costs nothing in the model; it only changes the elements of the slot that shows it.
- **Edits instead of resets.** The view node keeps the last spread. Same reference: nothing. Otherwise it compares content (`SpreadEquality.SameContent`, no allocation) and, if the count or an item differs, computes edits: append/truncate at the tail directly, otherwise a bounded diff on item equality (Myers, edit distance capped at 64) and a reset above the cap, or no edit if the count stayed (rows hold no data). The edits go as one command `SET_MODEL` (RESET n, INSERT at count, REMOVE at count, MOVE from to count) that QtNative turns into the `begin…/end…` calls, so scroll position, current index, selection and expanded rows survive an insert.
- **Tree as an outline.** A tree is the item spread plus a `Depth` spread (one depth per item, depth-first order), like a table of contents. It is patched from a folder listing or a file without recursion, it diffs like a list, and every item keeps its index in the input spread whether its parent is expanded or not. QtNative builds the parent/child indexes of its `QAbstractItemModel` from the depths. A lazy subtree from a callback is not part of it, see Alternatives.
- **Tree from VL.CoreLib.** A variant of TreeView (or a helper node in front of it) takes an `IReadOnlyTree<T>` (`VL.Lib.Collections.Trees`: nodes with `Children`) and flattens it depth-first into `Items` + `Depth`, so the view itself has one model path. Cost for the implementation: flatten only when the tree changed, not every frame (one walk and two spreads per change). The root reference alone does not show a change, because `Children` may be a mutable list behind the same reference; the cheapest safe check is a walk that compares each node and its `Children` reference and count with the last flat form, without allocation, and a flatten only on a difference. A tree built immutably (new nodes on every change) could skip the walk when the root reference is the same; `FlattenTree` does not trust that and always walks.
- **Cost per frame.** An unchanged spread costs one reference compare; a new spread with equal content one walk over it; neither allocates. Edits allocate only in frames that change the structure.

### Delegate region

- Each view node (`ListView`, `GridView`, `TableView`, `TreeView`) is a custom region (`IRegion<TInlay>` of VL.Core, the pattern of `ForEach (Key)`): a generic process node with an input `Items` (`Spread<T>`) and further border control points. Its inlay is an interface with one operation whose parameters are the inputs inside the region, `Item` (`T`), `Index` (into `Items`), `Is Current` and `Is Selected`; TreeView adds `Depth`, `Is Expanded`, `Has Children`; TableView adds `Column`. Its return value is the output `Element`, an out parameter the output `Item` ([Way back](#way-back)). The spike showed that `Items` needs no splicer: the region passes the item of the row as a parameter.
- **One inlay instance per slot**, created when QtNative reports a new slot and kept while the slot is pooled. Nodes inside an inlay keep their state per slot, so every Button or CheckBox in a row has its own feedback slot and its own channels, and a reused Qt delegate is a reused inlay: the reconciler sends only the SETs of the new row. This is Qt's reuse model expressed in vvvv.
- **Every slot is evaluated every frame**, as `ForEach` does with its iterations, so a row can animate. The cost scales with the visible rows plus the cache margin, not with the model.
- **Slot children.** The children of the view element are the slot contents in slot order; new slots are appended, so "children change at the tail only" holds. QtNative creates the slot item itself (a host `Item`; for TreeView a `TreeViewDelegate` whose `contentItem` is the host) and `attachChild` places the content into it.
- **One frame of latency on new rows.** Qt creates or reuses a slot during layout in the pump; C# learns it at the poll and fills it in the next frame. A slot whose content was built for another row stays hidden until the content for its current row arrives (C# sends the row per slot with the children), so fast scrolling can show an empty row for one frame, never a wrong one. The cache margin hides this for normal scrolling.
- **Row height.** A delegate's height must be known for Qt's layout. Default: a fixed `Row Height` (uniform rows are also Qt's fast path); with `Row Height` 0 the slot reaches down to the bottom of its content, which is known one frame after the slot appears and can make rows below it jump once.

### Delegate nodes

`ItemDelegate`, `CheckDelegate`, `RadioDelegate`, `SwitchDelegate` and `SwipeDelegate` are widgets like `Button` and `CheckBox`: elements with `Text`, `Icon`, value channel and `Style`, usable inside an inlay and also in a `Column`. They have no model knowledge; the inlay connects them to the row (`Text` from the item, `Highlighted` from `Is Current`). `TreeViewDelegate` is the exception: it is the look of the TreeView slot (indentation, indicator, padding) and is set on the TreeView, not patched per row.

### Way back

| What | Pin | Source in Qt |
|---|---|---|
| Current row | `IChannel<int>` `Current Index` (-1 = none), an index into `Items` | selection model current; `VALUE` / `EVENT_VALUE` |
| Selection | `IChannel<Spread<int>>` `Selection`, pin `Selection Mode` (None, Single, Multi, Extended; default Single) | `ItemSelectionModel`; `SELECTION` / `EVENT_VIEW_SELECTION` |
| Activated row | `On Activated` (int: the row for one frame, -1 otherwise) | tap without Ctrl or Shift, or Enter; `EVENT_VIEW_ACTIVATED` |
| State of a row | inlay inputs `Is Current`, `Is Selected` (bool) | from C#'s copies of current row and selection |
| Edits in a row (CheckDelegate, TextField in a row) | inlay output `Item` (`T`); a changed item is written into the optional `IChannel<Spread<T>>` `Items Channel` | the widgets inside the inlay |
| Expanded rows (TreeView) | `IChannel<Spread<int>>` `Expanded`, indices into `Items` | `expanded` / `collapsed`; `EXPANDED` / `EVENT_VIEW_EXPANDED` |
| Scroll position (planned) | optional `IChannel<float>` `Position` | `contentY` / `positionViewAtIndex` |

All indices refer to the input spread, not to Qt's visible rows, so they stay valid when a tree node collapses. Every channel follows the existing rule: Qt writes with author "Qt", the patch writes with SET, the user's change wins in a frame with both ([events-and-interaction.md](events-and-interaction.md#what-the-elements-give-back)).

How ListView builds it (GridView, TreeView and TableView take over the same pieces):

- **One helper for current row, selection and activation.** `ViewSelection` (`Nodes/Widgets/ViewSelection.cs`) takes the user's changes from the feedback, the patch's from the channels, and moves both through the model edits of the frame: an insert in front of the current row moves it along, a removed row drops out, a reset keeps the rows below the new count. QtNative's `QItemSelectionModel` on the row model moves its rows through the same `SET_MODEL` edits, so both sides agree without a resend. A user change refers to the rows before the frame's edits and is moved too; a value the patch set in that frame refers to the new rows and stays.
- **Input in QtNative.** A `TapHandler` in each delegate (passive grab: a Button in the row still gets its click) and the keys of the focused view drive current row and selection per `Selection Mode`; ListView's own `currentIndex` and key navigation are off. Taps: Single selects the row, Multi toggles it, Extended selects one row, Ctrl+tap toggles, Shift+tap selects the range from the anchor. Keys: Up, Down, Home, End move the current row (Shift extends the range in Extended, Ctrl moves without selecting), Space toggles in Multi (Ctrl+Space in Extended), Enter activates. A new current row scrolls into view.
- **Item output.** The inlay operation has an out parameter shown as `Item`. A slot's output that changed since its last run for the same row and differs from the row's item is an edit: the view writes `Items` with it replaced into `Items Channel`. An unpatched output never changes and writes nothing; the first run of a slot for a row only sets the baseline. `Items Channel` is a pin of its own because `Items` stays a plain spread (the region infers `T` from it); connect the channel that also feeds `Items`.

### Protocol (sketch)

New element types for the four views, the header views and the five delegates; `SET_MODEL` with the edit list (for TreeView the depths of inserted rows); a per-slot row list sent with the children; events `VIEW_SLOT` (slot, row; -1 = pooled), `VIEW_SELECTION`, `VIEW_EXPANDED`; `VALUE` for the current index as in TabBar. The drift tests and the ABI bump apply as for every protocol change.

## Consequences

- The element-per-row rule of the node set changes: the elements of a view are those of its slots, visible in the region, not those of its model. [nodeset.md](nodeset.md) gets a row for item views when the first view ships.
- The region API of VL.Core is new to VL.Qt. vvvv 8.0-0156 compiles it (spike); how well the editor handles it is checked by hand (help patch `HowTo Show a Long List with ListView`).
- One frame of latency for newly visible rows, and possibly one layout jump per row with variable heights. Both follow from Qt laying out inside the pump while the patch runs before it.
- `ComboBox` and `Tumbler` keep their string model; a later switch to `SET_MODEL` would give them diffs too.

## Alternatives considered

- **(a) Built-in delegates only, data as roles.** The view node sends the model as role columns (`Text`, `Icon`, `Checked`, … as lists), QtNative instantiates a fixed QML delegate per row. Zero latency and simple, but nothing can be patched into a row, every row crosses the wire as data, `LIST` is capped at 65 536 and the role set is fixed by VL.Qt. Worth keeping only as a fast path if the region turns out too slow, which the cost model above does not suggest.
- **(b′) Patched template cloned in QtNative.** The patch builds one element tree once, with placeholders that bind a pin to a role; QtNative clones it per row. Zero latency, but every property would need a "bound to role" form on the wire, QtNative would need a cloner per element type and per-row routing of interaction: a second reconciler in C++. Logic in a row (a colour from a value) would be impossible.
- **(b″) vvvv's `Delegate` region (`Func<T, Element>`).** Called once per visible row, but the process nodes inside share one state across all calls: every row's Button would be the same feedback slot, so a click cannot be told apart by row and hover is the OR of all rows ([events-and-interaction.md](events-and-interaction.md#an-element-shown-at-several-places)).
- **(c) Delegate as a QML file.** The delegate is a `.qml` file (as `QmlElement`) with `required property` per role, the data goes as role lists. Qt-native and without latency, good for very large and very simple lists, but the row is not patched and the data crosses the wire. Possible later as `ListView (QML)` on top of the same native view.
- **Model reset on every change** (the `ComboBox` way): loses scroll position, current index, selection and expanded rows, and rebuilds every delegate.
- **A tree type of VL.Qt (`TreeItem` with `Children`) or a lazy children callback:** a type of its own duplicates `IReadOnlyTree<T>` of VL.CoreLib, which the variant above takes; a callback runs patch code inside Qt's expand.
- **No virtualisation (a `Column` in a scroll view, the ImGui way):** fine for dozens of rows, but every row is a Qt item, which is what item views exist to avoid.

## Decisions

1. **The delegate is a vvvv region of its own, one patch instance per delegate that Qt reuses** (decided 2026-12-04, with a spike first; result in [Spike](#spike)). Built-in delegates with role data only (a) stay a possible fast path.
2. **Tree input: both.** The base form is the outline (`Items` + `Depth`); a variant or helper node takes an `IReadOnlyTree<T>` of VL.CoreLib and flattens it into the outline (decided 2026-12-04; costs under [Model](#model)).
3. **Row height: fixed by default.** A `Row Height` pin sets the height of every row (Qt's fast path); 0 = every row takes the measured size of its content, one frame late (decided 2026-12-04; see [Delegate region](#delegate-region)).
4. **Edits in a row go back through the region output `Item`.** The view writes the changed item at its index into an optional `Items` channel (decided 2026-12-04; see [Way back](#way-back)). Widget channels inside the region belong to the slot, not to the row ([Spike](#spike)).

5. **Indices in the way back.** `Current Index`, `Selection` and `Expanded` are indices into `Items`, not keys taken from the items (decided 2026-12-04).
6. **`TreeViewDelegate` is set on the TreeView** as the look of its slots (indentation, indicator, padding); the inlay patches only the content of the row (decided 2026-12-04).
7. **SwipeDelegate actions go back through a separate inlay output `Remove`** (bool). The view removes the row from the optional `Items` channel and reports the removed indices in `On Removed` (decided 2026-12-04).
8. **Selection comes with the first ListView:** `Selection Mode` (None, Single, Multi, Extended) and the `Selection` channel, which GridView, TreeView and TableView take over (decided 2026-12-04).

## Split

The split of #526, each step with the usual interface, QtNative, unit-test, SmokeTest and help-patch parts:

1. **Spike: custom region in VL.Qt.** Done, see [Spike](#spike); open is the check in the vvvv editor.
2. **Delegate widgets:** `ItemDelegate`, `CheckDelegate`, `RadioDelegate`, `SwitchDelegate` as standalone widgets (no view needed, like CheckBox). Can run in parallel with 1.
3. **ListView:** `SET_MODEL` with edits, slots, `VIEW_SLOT`, `Current Index`, `On Activated`, `Row Height`, `Selection Mode` and `Selection` (decision 8). Built.
4. **GridView:** the ListView path with cell size and flow. Built (T3): `ItemViewRegion<T>`, `ItemViewModel` in QtNative and the reconciler diff are shared with ListView, `IItemViewDelegate<T>` is the inlay of both; GridView adds `Cell Size` and `Flow` and moves the current cell with all four arrow keys. Help: `HowTo Show Items in a GridView`.
5. **TreeView + TreeViewDelegate:** outline model, the `IReadOnlyTree<T>` variant with flatten on change, `Expanded`, tree inlay inputs. Built (T4): `TreeView` is the ListView path (`ItemViewRegion<T>` with an adapter that adds `Depth`, `Is Expanded`, `Has Children` to the inlay `ITreeViewDelegate<T>`), `TreeOutline` normalizes the depths and sends the item edits with the depths of the rows they bring (a reset with all depths when a kept row changed its depth), `Expanded` follows `Selection` (`IndexSetChannel`). In QtNative `TreeViewModel` (a subclass of `ItemViewModel`) builds the tree from the depths and rebuilds it in one model reset per `SET_MODEL`, keeping current row, selection and expanded rows by item; each slot is a `TreeViewDelegate` (style VLQt: indentation, indicator in the view's style) whose contentItem is the `ItemViewSlot`. The variant for trees is a helper node in front, `FlattenTree` (`IReadOnlyTree<T>` to `Items` + `Depth`, rebuilt only when a node, a `Children` list or its count changed). Help: `HowTo Show a Tree with TreeView`; SmokeTest `tree-view`.
6. **TableView + HorizontalHeaderView / VerticalHeaderView:** columns, cell inlay with `Column`, header titles and widths. Built (T5): the rows are the model of the shared `ItemViewModel` (edits, selection, current row, taps, keys), Qt's TableView shows them through a table model around it, a slot is a cell and reports its column besides its row; the inlay is `ITableViewDelegate<T>` (`Item`, `Index` = row, `Column`, `Is Current`, `Is Selected`, output `Item`), the region is the shared `ItemViewRegion<T>`. The table has `Column Count`, `Column Widths` (missing = 1.5 units), `Row Height`, `Current Index` (row), `Current Column`, `Selection Mode` and `Selection` (rows), `On Activated` and `Items Channel`. `Is Current` is true for the cell in the current row and the current column, and for the whole current row while no column is current. The headers are nodes of their own with `Table` and `Titles`; see [Header views](#header-views). Help: `HowTo Show a Table with TableView`.
7. **SwipeDelegate:** swipe actions and the inlay output `Remove` (decision 7).
8. **Help and docs:** Gallery entries or own HowTo patches, user page, [nodeset.md](nodeset.md) row, this note rewritten in the present tense.

### Header views

`HorizontalHeaderView` and `VerticalHeaderView` are placed by the patcher (in a Column above or a Row beside the table) and follow the table through Qt's `syncView`: its scroll position and its column widths or row heights. The element tree has no way to name another element, so the link is a key: the `TableView` element carries a process-wide key (one per node), the header node has a pin `Table` that takes the output of the TableView node and reads the key from that element, and QtNative keeps the tables by key and sets the `syncView` of every header with the same key (also when the table is created later). The header takes the number of sections from the table element as well (columns, or rows for the vertical header), so only `Titles` is patched. Limits: `Table` has to be the TableView's own output (not wrapped in a Group), and a table and its header have to be in the same Renderer. Alternatives that were not taken: the header as a child of the table (the patcher could not place it freely), a table name as a string pin on both nodes (typos link nothing, and nothing tells which is meant), a reconciler that resolves element references to object ids after the walk (a new mechanism in the reconciler for one use).

## Spike

Branch `feat/526-item-views`. A minimal `ListView` region (category `Qt.Widgets.View`, experimental) end to end. Its protocol shortcuts are replaced since, see [Built after the spike](#built-after-the-spike).

What was built:

- **C#.** `ListViewNode<T>` implements `IRegion<IItemViewDelegate<T>>`; the inlay is `IElement Update(T item, int index)`. A new slot reported by QtNative gets a patch instance from the inlay factory; every frame the node runs the instance of each slot that shows a row and passes the results as the children of the `ListView` element, child i = slot i. Border control points carry values in; a border output gets the value of the last slot that ran. Model edits: the common head and tail of the old and new items stay, the rows between are removed and inserted (a changed item at the same place is no edit). `Slot Count` shows the number of patch instances.
- **QtNative** (`elements/type_views.cpp`, `qml/elements/ListViewElement.qml`). A `QAbstractListModel` with only a row count; `MODEL_EDITS` becomes `beginInsertRows` / `beginRemoveRows` / reset. The ListView has `reuseItems` on; each delegate takes the lowest free slot number when Qt makes it and reports its row on reuse, pooling and index changes; the poll sends one `EVENT_VIEW_SLOT` (slot, row) per changed slot. The content of slot i sits in a holder inside the delegate that is visible only while the content was built for the row shown (`SLOT_ROWS`); a slot without delegate parks its content. Shortcut of the spike, replaced since: edits and slot rows travelled as `f32_array` (exact up to $2^{24}$ rows).

What carries (SmokeTest `list-view`, arm64, 800 x 600 window, view 400 px, rows 40 px, C# delegates in place of patched ones):

| Check | Result |
|---|---|
| 10 000 items, rows built | 19 slots and 19 instances (10 rows in view plus Qt's cache margin) |
| Reuse while scrolling | 29 instances after scrolling to row 123 (Qt's pool fills during a fast flick), still 29 after row 229 |
| Click on row 3 | reaches the instance that shows row 3, no other |
| Clicks after scrolling, one row height apart | exactly one instance each, the second click the next row |
| Insert at the head, remove two, shrink to 5 items | no error, slots stay |
| C# cost per scroll frame (node, 29 delegates, reconciler) | 1 050 B average, 2 936 B max; 0.05 ms average, 0.10 ms max |
| vvvvc on the help patch (region with `Item`, `Index`, `Output` inside) | exit 0 |

The allocation comes from the frames in which a slot changes its row: new children and slot-row arrays and the elements of the changed rows. A frame in which no slot changes its row builds no new arrays (by construction; not measured separately).

What does not carry yet:

- **Scene Bounds inside the list did not follow scrolling** (fixed since): the rows reported stale scene bounds (about 6 units down in a 4-unit view), because the geometry poll did not see a Flickable moving its content. Interaction was not affected.
- **State belongs to the slot, not to the row.** By construction a CheckBox in a row keeps its state when Qt hands the slot to another row (not tested). This is Qt's reuse model; per-row state has to come from the items (decision 4).
- **Not checked in the editor.** How vvvv shows the region (inner pins `Item`, `Index`, `Output`, border control points, hot reload of the inlay) is for the manual check of the help patch. The `IRegion<TFactory, TInlay>` with factory inputs exists only from vvvv 8.0-0439 on; the spike uses the parameterless `IRegion<TInlay>` of 8.0-0156.
- **Latency not measured visually.** A row that comes into view is empty for one frame by construction (holder hidden until its content arrives); no pixel check exists for it yet.
- Patch instances live until the node is disposed (at most the number of slots); border outputs per row are not built.

Consequences for the decisions:

- 2 (tree input, decided since): edits from a flat spread work, so the outline and the flattened `IReadOnlyTree<T>` need no other model path.
- 3 (row height, decided since): a fixed `Row Height` works as Qt's fast path; measured heights (0) are built since.
- 4 (edits in a row, decided since): widget channels inside the region are per slot and move with reuse, so a change has to go back into the items, as decided (`Item` output into an `Items` channel).
- 5 (indices): the slot rows are indices into `Items` already; nothing speaks against them.
- 6, 7, 8: not touched by the spike.

### Built after the spike

The final form of the ListView model and protocol (#526, step 3 without the way back):

- **`SET_MODEL`** (op 21) carries the edits as (kind, a, b, c): `RESET`, `INSERT`, `REMOVE`, `MOVE`; QtNative turns them into `beginResetModel`, `beginInsertRows`, `beginRemoveRows`, `beginMoveRows`. `SLOT_ROWS` is a `LIST` of `I32`. Wire format in [protocol.md](../contributing/protocol.md#item-views).
- **Bounded diff** (`ListModelDiff`): the same spread costs one reference compare, a new spread with the same items one `SpreadEquality.SameContent` walk, neither allocates. Otherwise the common head and tail stay and Myers finds the edits between them, up to an edit distance of 64. Rows carry no data, so a changed item at the same place is no edit: a run of removed and inserted items between two kept ones keeps the rows it replaces and removes or inserts only the difference. One removed and one inserted run of the same items becomes a `MOVE`. Above the distance the model resets; if the count stayed, nothing is sent, so a list whose items all change every frame (live values) keeps its scroll position.
- **Row Height 0**: each slot reaches down to the bottom of its content's bounds, the content placed as in a Group (its translation is a margin above it); a slot whose content is not built for its row takes the last measured height, and at least 1 px, so Qt never creates a delegate for every row.
- **Scene Bounds** of the rows follow scrolling: QtNative marks the view for the geometry poll on every content move of the Flickable and every move of a delegate.

SmokeTest `list-view` checks all of it on the real QtNative: the rows in view one row height apart in their scene bounds after scrolling, the clicked row under the click, an insert, a remove and a move in front of the rows in view keep the same items under the same place, Row Height 0 lays out the 35 px rows of a Button with 5 px margin.

## Evidence

- Qt 6.12 documentation of `ListView` (`cacheBuffer`, `reuseItems`, `ListView.pooled/reused`), `TableView` (`reuseItems`, `syncView`), `TreeView` (hierarchical `QAbstractItemModel`, `expand`/`collapse`), `TreeViewDelegate` (required properties), `HorizontalHeaderView`, `ItemSelectionModel` and `QAbstractItemModel` (insert/remove/move notifications, `modelReset`). Which states survive a `modelReset` in TreeView is to be confirmed in the spike.
- VL.StandardLibs: `VL.ImGui/src/Widgets/ListBox.cs`, `Table/TableRetained.cs`, `Tree/TreeNode.cs` (no virtualisation, `Collapsed` channel); `VL.Core/src/CustomRegionInterfaces.cs` (`IRegion<TInlay>`, `RegionAttribute`, `ControlPointType.Splicer`).
- VL.Qt: `SET ITEMS` of ComboBox and Tumbler (`elements/type_controls.cpp`, `Nodes/Widgets/WidgetItems.cs`), `TypeDef::attachChild` (`elements/element_types.h`, `type_navigation.cpp`).
- Measurements: [Spike](#spike) (arm64); x64 not measured. VL.Lang (vvvv 8.0-0156) `PatchInlayCodeGenerator`: inlay operations may have parameters and a return value, matched by pin name; VL.CoreLib `ForEachKey<TKey>` (`Control/Synchronize.cs`) as the precedent of a generic C# region with one inlay per key.
