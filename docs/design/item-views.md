# Item views

**Status: implemented** in [#526](https://github.com/sebllll/VL.Qt/issues/526). This note covers how a spread or a tree from vvvv becomes the model of a Qt item view (`ListView`, `GridView`, `TableView`, `TreeView`) and how a patcher builds the row template (the delegate), so that Qt builds only the visible rows and reuses them while scrolling. Code: `src/VL.Qt/Nodes/Widgets/` (category `Qt.Widgets.View` and `Qt.Widgets.Delegate`), `src/VL.Qt/Reconciliation/`, `src/VL.Qt.Native/elements/type_views.cpp`, the item-view records of `protocol.h`. User page: [item-views.md](../item-views.md).

## Context

An item view shows a model through a delegate. Qt creates delegate instances only for the rows in the viewport plus a cache margin, and with `reuseItems` it puts a delegate that scrolls out into a pool and hands it the next row that scrolls in. A model of 100 000 rows costs about 30 items. That is the reason for item views; a `Column` with a spread of 100 000 elements costs 100 000 items.

The model is a `QAbstractItemModel`; it announces inserts, removes and moves, and a `modelReset` drops every delegate, the current index and the selection. `TreeView` needs a hierarchical model; `TableView` adds columns, and the header views follow a table through `syncView`.

VL.Qt around it:

- **The patch owns the state** and builds an element tree each frame; the reconciler diffs it with the mirror of the last frame ([reconciler.md](reconciler.md)). Identity is position plus type ([reconciler-identity.md](reconciler-identity.md)); one element node is one feedback slot, and an element shown at several places merges its events ([events-and-interaction.md](events-and-interaction.md#an-element-shown-at-several-places)).
- **Nearest precedents.** `ComboBox` and `Tumbler` send their model as one `SET ITEMS` with no roles and no diff; the navigation hosts place their children through `TypeDef::attachChild` ([protocol.md](../contributing/protocol.md)).
- **vvvv libraries do not virtualise** (VL.ImGui builds every row each frame). VL.Core offers custom regions in C# (`IRegion<TInlay>`): the region gets a factory for the patched inlay and may create as many inlay instances as it wants, each with its own state.

The core problem is the delegate: the patch must describe a row, but Qt decides when and how often a row exists, and the reconciler walks one tree per frame on the main thread, never inside Qt's layout.

## Design

### Overview

**A view node is a region; its inlay is the delegate; one inlay instance runs per pooled Qt delegate (slot).** QtNative owns a model that holds only the row structure (count, tree, nothing of the data), creates the delegate slots and tells C# which row each slot shows. The view node runs the inlay once per slot with the data of that row and outputs the results as the children of the view element. The reconciler diffs them like any children; `attachChild` puts child *i* into slot *i*.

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

- **Data stays in C#.** The model in QtNative carries no roles: the patched delegate reads the row value inside the region, so a `Spread<T>` of any type works, and nothing per row crosses the wire except what the visible delegates draw. A changed item only changes the elements of the slot that shows it.
- **Edits instead of resets.** `ItemViewRegion<T>` keeps the last spread. The same reference costs nothing; a new spread with equal content one walk (`SpreadEquality.SameContent`); neither allocates. Otherwise `ListModelDiff` computes edits: the common head and tail stay, Myers finds the edits between them up to an edit distance of 64. Rows hold no data, so a changed item at the same place is no edit. A removed and an inserted run of the same items becomes a `MOVE`. Above the cap the model resets; if the count stayed, nothing is sent, so a list whose items all change every frame keeps its scroll position. The edits travel as one `SET_MODEL` command (`RESET`, `INSERT`, `REMOVE`, `MOVE`) that QtNative turns into the `begin…/end…` calls, so scroll position, current row, selection and expanded rows survive an insert. Wire format: [protocol.md](../contributing/protocol.md#item-views).
- **Tree as an outline.** A tree is the item spread plus a `Depth` spread (one depth per item, depth-first order), like a table of contents. It is patched from a folder listing or a file without recursion, it diffs like a list, and every item keeps its index in the input spread whether its parent is expanded or not. `TreeOutline` normalizes the depths (one level deeper at most, a missing depth is 0) and sends the item edits with the depths of the rows they bring (a reset with all depths when a kept row changed its depth). QtNative's `TreeViewModel`, a subclass of `ItemViewModel`, builds the parent/child indexes from the depths and rebuilds the tree in one model reset per `SET_MODEL`, keeping current row, selection and expanded rows by item.
- **Tree from VL.CoreLib.** `FlattenTree` takes an `IReadOnlyTree<T>` (nodes with `Children`) and outputs `Items` + `Depth`, so the view has one model path. The root reference alone does not show a change, because `Children` may be a mutable list behind the same reference; each frame `FlattenTree` walks the tree and compares each node and its `Children` reference and count with the last outline, without allocation, and flattens again only on a difference.
- **Cost per frame.** An unchanged spread costs one reference compare; a new spread with equal content one walk; neither allocates. Edits allocate only in frames that change the structure.

### Delegate region

- Each view node is a custom region (`IRegion<TInlay>` of VL.Core, the pattern of `ForEach (Key)`): a generic process node with an input `Items` and border control points. The inlay is an interface with one operation whose parameters are the inputs inside the region: `IItemViewDelegate<T>` for `ListView` and `GridView` (`Item`, `Index`, `Is Current`, `Is Selected`), `ITreeViewDelegate<T>` (adds `Depth`, `Is Expanded`, `Has Children`) and `ITableViewDelegate<T>` (`Index` is the row, adds `Column`). The return value is the output `Element`; out parameters are `Item` and, with the way back, `Remove`. `Items` needs no splicer: the region passes the item of the row as a parameter.
- **One inlay instance per slot**, created when QtNative reports a new slot and kept while the slot is pooled, until the node is disposed. Nodes inside an inlay keep their state per slot, so every Button or CheckBox in a row has its own feedback slot and its own channels, and a reused Qt delegate is a reused inlay: the reconciler sends only the SETs of the new row. This is Qt's reuse model expressed in vvvv.
- **State belongs to the slot, not to the row.** A CheckBox in a row keeps its state when Qt hands the slot to another row. Per-row state has to come from the items and go back into them through `Item` and `Items Channel`.
- **Every slot is evaluated every frame**, as `ForEach` does with its iterations, so a row can animate. The cost scales with the visible rows plus the cache margin, not with the model.
- **Slot children.** The children of the view element are the slot contents in slot order; new slots are appended, so "children change at the tail only" holds. QtNative creates the slot item itself (a host `ItemViewSlot`; for `TreeView` a `TreeViewDelegate` whose `contentItem` is the host) and `attachChild` places the content into it. The content sits in a holder that is visible only while it was built for the row the slot shows (`SLOT_ROWS`).
- **One frame of latency on new rows.** Qt creates or reuses a slot during layout in the pump; C# learns it at the poll and fills it in the next frame. A slot whose content was built for another row stays hidden until the content for its current row arrives, so fast scrolling can show an empty row for one frame, never a wrong one. The cache margin hides this for normal scrolling.
- **Row height.** A delegate's height must be known for Qt's layout. A fixed `Row Height` is the default (uniform rows are Qt's fast path). With `Row Height` 0 each slot reaches down to the bottom of its content's bounds, the content placed as in a Group (its translation is a margin above it); a slot whose content is not built for its row takes the last measured height, and at least 1 px, so Qt never creates a delegate for every row. The height is known one frame after the slot appears and can make rows below it jump once.
- **Scene Bounds follow scrolling:** QtNative marks the view for the geometry poll on every content move and every move of a delegate.

### Tables and header views

In `TableView` the items fill the cells, row by row like a `GridSpread` (decision 9): item i is in row i / `Column Count` and column i % `Column Count`, the table has ceil(items / `Column Count`) rows, and the cells past the end of `Items` in the last row stay empty. The cells are the model of the shared `ItemViewModel` (edits, selection, current cell, taps, keys), so `Current Index`, `Selection`, `On Activated` and `On Removed` are cell indices into `Items`, as in a `GridView`; Qt's `TableView` shows them through a table model of the rows they fill. A slot is a cell and reports its cell index; the inlay gets `Item`, `Index`, `Row`, `Column`, `Is Current` and `Is Selected`. The arrow keys move the current cell in two directions. `Selection Behavior` (flags `Cell`, `Row`, `Column`, default `Cell`) sets what a tap selects: the cell, all cells of its row, all cells of its column, or a union (`Row | Column` is a cross); `Selection Mode` combines that set with the selection as it combines one row in a list. `Remove` in a cell removes all `Column Count` items of its row, so the table stays rectangular. The table has `Column Widths` too (missing = 1.5 units). TableView and the header views are experimental: the cell model is new and has only had one manual check.

`HorizontalHeaderView` and `VerticalHeaderView` are placed by the patcher (in a Column above or a Row beside the table) and follow the table through Qt's `syncView`: its scroll position and its column widths or row heights. The element tree has no way to name another element, so the link is a key: the `TableView` element carries a process-wide key (one per node), the header node has a pin `Table` that takes the output of the TableView node and reads the key from that element, and QtNative keeps the tables by key and sets the `syncView` of every header with the same key (also when the table is created later). The header takes the number of sections from the table element as well, so only `Titles` is patched. Limits: `Table` has to be the TableView's own output (not wrapped in a Group), and a table and its header have to be in the same Renderer.

### Delegate nodes

`ItemDelegate`, `CheckDelegate`, `RadioDelegate`, `SwitchDelegate` and `SwipeDelegate` are widgets like `Button` and `CheckBox`: elements with `Text`, `Icon`, value channel and `Style`, usable inside an inlay and also in a `Column`. They have no model knowledge; the inlay connects them to the row (`Text` from the item, `Highlighted` from `Is Current`). The look of a `TreeView` row (indentation, indicator) is not a node: it comes from `Indentation` and `Style` on the `TreeView` and the `TreeViewDelegate` of style VLQt in QtNative; the inlay patches only the content of the row.

### Way back

Current row (`Current Index`; the current cell in a table), `Selection` with `Selection Mode`, `Expanded`, `Items Channel`, `On Activated` and `On Removed`, and the inlay inputs `Is Current` and `Is Selected`: the pins are on the user page ([item-views.md](../item-views.md#the-way-back)). All indices refer to the input spread, not to Qt's visible rows, so they stay valid when a tree node collapses. Every channel follows the rule of the elements: Qt writes with author "Qt", the patch writes with SET, the user's change wins in a frame with both ([events-and-interaction.md](events-and-interaction.md#what-the-elements-give-back)). Wire: `VALUE` / `EVENT_VALUE` for the current row, `SELECTION` / `EVENT_VIEW_SELECTION`, `EXPANDED` / `EVENT_VIEW_EXPANDED`, `EVENT_VIEW_ACTIVATED`.

- **One helper for current row, selection and activation.** `ViewSelection` takes the user's changes from the feedback, the patch's from the channels, and moves both through the model edits of the frame: an insert in front of the current row moves it along, a removed row drops out, a reset keeps the rows below the new count. QtNative's selection on the row model moves its rows through the same `SET_MODEL` edits, so both sides agree without a resend. A user change refers to the rows before the frame's edits and is moved too; a value the patch set in that frame refers to the new rows and stays. `Expanded` follows `Selection` (`IndexSetChannel`).
- **Input in QtNative.** A `TapHandler` in each delegate (passive grab: a Button in the row still gets its click) and the keys of the focused view drive current row and selection per `Selection Mode`; Qt's own `currentIndex` and key navigation are off, so the views share one input path. Keys and taps are listed on the user page.
- **Item output.** The inlay's out parameter is shown as `Item`. A slot's output that changed since its last run for the same row and differs from the row's item is an edit: the view writes `Items` with it replaced into `Items Channel`. An unpatched output never changes and writes nothing; the first run of a slot for a row only sets the baseline. `Items Channel` is a pin of its own because `Items` stays a plain spread (the region infers `T` from it); connect the channel that also feeds `Items`.
- **Remove.** A true at `Remove` removes the row from `Items Channel` like an edit that deletes the item, moves current row, selection and expanded rows through it, and the index goes into `On Removed` for one frame. Without `Items Channel` only `On Removed` reports the request.

## Consequences

- The element-per-row rule of the node set changes: the elements of a view are those of its slots, visible in the region, not those of its model ([nodeset.md](nodeset.md)).
- The region API of VL.Core is new to VL.Qt. vvvv 8.0-0156 compiles it; the parameterless `IRegion<TInlay>` is used, the factory form exists only from 8.0-0439 on.
- One frame of latency for newly visible rows, and possibly one layout jump per row with variable heights. Both follow from Qt laying out inside the pump while the patch runs before it.
- State inside a row is per slot, not per row: a patcher who keeps a channel in a row loses it on scroll. The user page says so first.
- The drift tests of `protocol.h` and the SmokeTest scenarios (`list-view`, `grid-view`, `tree-view`, `table-view`) protect the wire and the behaviour of the native views.

## Alternatives considered

- **Built-in delegates only, data as roles.** The view node sends the model as role columns (`Text`, `Icon`, `Checked`, … as lists), QtNative instantiates a fixed QML delegate per row. Zero latency and simple, but nothing can be patched into a row, every row crosses the wire as data (`LIST` is capped at 65 536) and VL.Qt fixes the role set. A possible fast path if the region turns out too slow.
- **Patched template cloned in QtNative.** The patch builds one element tree once, with placeholders that bind a pin to a role; QtNative clones it per row. Zero latency, but it needs a "bound to role" form for every property, a cloner per element type and per-row routing of interaction in QtNative: a second reconciler in C++. Logic in a row would be impossible.
- **vvvv's `Delegate` region (`Func<T, Element>`).** Called once per visible row, but the process nodes inside share one state across all calls: every row's Button would be the same feedback slot, so a click cannot be told apart by row and hover is the OR of all rows.
- **Delegate as a QML file.** A `.qml` file (as `QmlElement`) with `required property` per role, the data goes as role lists. Without latency, but the row is not patched and the data crosses the wire. Possible later as `ListView (QML)` on the same native view.
- **Model reset on every change** (the `ComboBox` way): loses scroll position, current index, selection and expanded rows, and rebuilds every delegate.
- **A tree type of VL.Qt (`TreeItem` with `Children`) or a lazy children callback:** a type of its own duplicates `IReadOnlyTree<T>` of VL.CoreLib, which `FlattenTree` takes; a callback runs patch code inside Qt's expand.
- **No virtualisation (a `Column` in a scroll view, the ImGui way):** fine for dozens of rows, but every row is a Qt item, which is what item views exist to avoid.
- **Header as a child of the table, a table name as a string pin on both nodes, a reconciler that resolves element references after the walk:** the patcher could not place the header freely; typos link nothing and nothing tells which table is meant; a new mechanism in the reconciler for one use.

## Decisions

1. **The delegate is a vvvv region of its own, one patch instance per delegate that Qt reuses.** Built-in delegates with role data only stay a possible fast path.
2. **Tree input: both.** The base form is the outline (`Items` + `Depth`); `FlattenTree` takes an `IReadOnlyTree<T>` of VL.CoreLib and flattens it into the outline.
3. **Row height: fixed by default.** A `Row Height` pin sets the height of every row (Qt's fast path); 0 = every row takes the measured size of its content, one frame late.
4. **Edits in a row go back through the region output `Item`.** The view writes the changed item at its index into an optional `Items Channel`. Widget channels inside the region belong to the slot, not to the row.
5. **Indices in the way back.** `Current Index`, `Selection` and `Expanded` are indices into `Items`, not keys taken from the items.
6. **The look of a `TreeView` row is set on the `TreeView`** (`Indentation`, `Style`; the `TreeViewDelegate` of QtNative draws it); the inlay patches only the content of the row.
7. **SwipeDelegate actions go back through a separate inlay output `Remove`** (bool). The view removes the row from the optional `Items Channel` and reports the removed indices in `On Removed`.
8. **Selection comes with the first view:** `Selection Mode` (None, Single, Multi, Extended) and the `Selection` channel, which `GridView`, `TreeView` and `TableView` take over.
9. **A table is a model of cells (2026-12-04, after the manual check of PR #546; replaces "an item is a row, selection by rows" for `TableView`).** The items fill the cells row-major like a `GridSpread`; `Current Index`, `Selection` and `On Activated` are cell indices, and `Current Column` is gone (the cell index says row and column). A flag pin `Selection Behavior` (`Cell`, `Row`, `Column`, combinable) sets what a tap selects; `Selection Mode` keeps its meaning. `Remove` removes the whole row of the cell. `TableView`, `HorizontalHeaderView` and `VerticalHeaderView` are experimental.

## Open questions

- A scroll position channel (`Position`) for the views is not built: [#526](https://github.com/sebllll/VL.Qt/issues/526).
- How the vvvv editor shows the region (inner pins, border control points, hot reload of the inlay) is checked by hand in the help patches ([#526](https://github.com/sebllll/VL.Qt/issues/526)).

## Evidence

- Qt 6.12 documentation of `ListView` (`cacheBuffer`, `reuseItems`, `ListView.pooled/reused`), `TableView` (`reuseItems`, `syncView`), `TreeView` (hierarchical `QAbstractItemModel`, `expand`/`collapse`), `TreeViewDelegate` (required properties), `HorizontalHeaderView`, `ItemSelectionModel` and `QAbstractItemModel` (insert/remove/move notifications, `modelReset`).
- VL.StandardLibs: `VL.ImGui/src/Widgets/ListBox.cs`, `Table/TableRetained.cs`, `Tree/TreeNode.cs` (no virtualisation, `Collapsed` channel); `VL.Core/src/CustomRegionInterfaces.cs` (`IRegion<TInlay>`, `RegionAttribute`, `ControlPointType.Splicer`). VL.Lang (vvvv 8.0-0156) `PatchInlayCodeGenerator`: inlay operations may have parameters and a return value, matched by pin name; VL.CoreLib `ForEachKey<TKey>` (`Control/Synchronize.cs`) as the precedent of a generic C# region with one inlay per key.
- VL.Qt: `SET ITEMS` of ComboBox and Tumbler (`elements/type_controls.cpp`, `Nodes/Widgets/WidgetItems.cs`), `TypeDef::attachChild` (`elements/element_types.h`, `type_navigation.cpp`).
- **Spike (2026-12-04, arm64 notebook, Qt 6.12, x64 not measured).** SmokeTest `list-view`: 10 000 items, view 400 px, rows 40 px, C# delegates in place of patched ones. 19 slots and instances for 10 rows in view; 29 after a fast scroll to row 123 and still 29 after row 229 (Qt's pool fills during a flick); a click reaches exactly the instance that shows the clicked row, also after scrolling; C# cost per scroll frame (node, 29 delegates, reconciler) 1 050 B and 0.05 ms on average, 2 936 B and 0.10 ms at most. The allocation comes from frames in which a slot changes its row. The one frame of latency has no pixel check.
- SmokeTest `list-view`, `grid-view`, `tree-view` and `table-view` check on the real QtNative: scene bounds of the rows after scrolling, the clicked row under the click, an insert, a remove and a move in front of the rows keeping the same items in place, and `Row Height` 0.
