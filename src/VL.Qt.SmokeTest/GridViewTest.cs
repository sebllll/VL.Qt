using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Interop;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt;
using VL.Qt.Wire;

// GridView region (docs/design/item-views.md) end to end, the ListView path with cells: GridViewNode<string> with C# delegate
// instances in place of patched ones → Reconciler → real QtNative → poll → FeedbackRouter. 10 000 items in a view of 400 x 300 px
// with cells of 100 x 100 px; checks that only the cells in view get a slot and a delegate instance, their Scene Bounds in the grid
// (Flow LeftToRight and TopToBottom, another Cell Size), a click on a cell, that scrolling reuses the slots, the way back (a tap
// selects, makes current and activates; the arrow keys move the current cell in two directions and stop at the edge; Enter
// activates; the patch sets current and selection; a cell's changed item goes into Items Channel).
[TestFixture, NonParallelizable]
public static class GridViewTest
{
    /// <summary>GridView: virtualised cells, layout by Flow and Cell Size, click per cell, reuse while scrolling, selection, current,
    /// arrow keys in two directions, activation, item edits.</summary>
    [Test, Category("grid-view")]
    public static void GridView() => Scenario.Run(Run);

    private const int ItemCount = 10_000;
    private const float CellPx = 100, ViewW = 400, ViewH = 300;

    /// <summary>Stands in for the patched region: one Button per cell (placed 5 px into it), its own node (feedback slot) per instance.</summary>
    private sealed class Cell : IItemViewDelegate<string>, IDisposable
    {
        public readonly ButtonNode Button = new(UnexpectedMessages.Store());
        public int Index = -1;
        public readonly List<int> Clicks = new();
        public RectangleF Bounds;
        public bool Ran; // ran in the last frame: its slot shows a cell
        public bool IsCurrent, IsSelected;
        public string? Edit; // the Item output while set, else the item

        public IElement? Update(string item, int index, bool isCurrent, bool isSelected, out string changedItem, out bool remove)
        {
            remove = false;
            Index = index;
            Ran = true;
            IsCurrent = isCurrent;
            IsSelected = isSelected;
            changedItem = Edit ?? item;
            var e = Button.Update(false, new Vector2(0.5f, 0.3f), Matrix.Translation(0.05f, 0.05f, 0), RectangleAnchor.TopLeft, null, item, true,
                false, 1, false, false, null, null, null, out bool bang, out _, out Bounds);
            if (bang)
                Clicks.Add(index);
            return e;
        }

        public void Dispose() => Button.Dispose();
    }

    private static void Run(Scenario s)
    {
        var w = NativeCalls.CreateWindow(800, 600, "VL.Qt grid view test");
        s.Check(w != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(w);
        var cmd = new CommandWriter();
        var rec = new Reconciler(cmd, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        var buf = new byte[1 << 16];
        var cells = new List<Cell>();
        var grid = new GridViewNode<string>(UnexpectedMessages.Store(), () =>
        {
            var c = new Cell();
            cells.Add(c);
            return c;
        });
        var items = Enumerable.Range(0, ItemCount).Select(i => "Item " + i).ToSpread();
        int slotCount = 0;
        var cellSize = new Vector2(1, 1);
        var flow = FlowDirection.LeftToRight;
        var current = Channel.Create(-1);
        var selection = Channel.Create(Spread<int>.Empty);
        var mode = SelectionMode.Single;
        IChannel<Spread<string>>? itemsChannel = null;
        var activations = new List<int>();

        void Frame()
        {
            foreach (var c in cells)
                c.Ran = false;
            var e = grid.Update(items, new Vector2(ViewW / 100, ViewH / 100), Matrix.Identity, RectangleAnchor.TopLeft, cellSize, flow,
                current, mode, selection, itemsChannel, 1, false, null, null, out slotCount, out int activated, out _, out _, out _);
            if (activated >= 0)
                activations.Add(activated);
            cmd.Clear();
            rec.Update((Element)e, SpaceMapping.Default);
            if (cmd.Length > 0)
            {
                var rc = Native.Apply(w, cmd.EndFrame());
                s.Check(rc == 0, $"apply ({rc}) {(rc != 0 ? Native.LastError() : "")}");
            }
            s.Pump(1);
            int n = NativeCalls.Poll(w, buf);
            s.Check(n >= 0, $"poll ({n})");
            var res = rec.FeedbackRouter.Dispatch(buf.AsSpan(0, Math.Max(n, 0)));
            s.Check(res.Error is null, $"dispatch ({res.Error})");
        }

        void Frames(int count)
        {
            for (int i = 0; i < count; i++)
                Frame();
        }

        void Click(float x, float y)
        {
            NativeTest.vlqt_test_send_mouse(w, TestProtocol.Mouse.Press, x, y);
            NativeTest.vlqt_test_send_mouse(w, TestProtocol.Mouse.Release, x, y);
        }

        void Tap(int col, int row, int modifiers = 0)
        {
            NativeTest.vlqt_test_set_modifiers(w, modifiers);
            Click(col * CellPx + 80, row * CellPx + 70); // right of and below the Button: the cell itself
            NativeTest.vlqt_test_set_modifiers(w, 0);
            Frames(2);
        }

        void Key(int key, int modifiers = 0)
        {
            NativeTest.vlqt_test_send_key(w, key, modifiers);
            Frames(2);
        }

        string Sel() => string.Join(",", selection.Value);

        // The Button of every cell in view sits 5 px into its cell: how far is each from where a grid of the given shape puts it?
        // Returns the largest distance in px and lists the first cells.
        float LayoutError(Func<int, (float X, float Y)> expected, out string list)
        {
            var ran = cells.Where(c => c.Ran).OrderBy(c => c.Index).ToList();
            list = string.Join(" ", ran.Take(8).Select(c => $"{c.Index}@{c.Bounds.X * 100:F0},{c.Bounds.Y * 100:F0}"));
            return ran.Count == 0 ? float.NaN : ran.Max(c =>
            {
                var (x, y) = expected(c.Index);
                return Math.Max(Math.Abs(c.Bounds.X * 100 - 5 - x), Math.Abs(c.Bounds.Y * 100 - 5 - y));
            });
        }

        // Only the cells in view: 4 x 3 = 12, plus the cache margin of Qt; nothing near 10 000.
        Frames(4);
        int initial = cells.Count;
        s.Info($"grid-view: {ItemCount} items, {slotCount} slots, {initial} delegate instances after the first frames");
        s.Perf("grid-view slots", slotCount, "slots");
        s.Check(slotCount >= 12 && slotCount <= 60, $"only the cells in view get a slot ({slotCount})");
        s.Check(initial == slotCount, $"one delegate instance per slot ({initial} instances, {slotCount} slots)");
        s.Check(cells.All(c => c.Index >= 0 && c.Index < 60), $"the slots show the first cells ({string.Join(",", cells.Select(c => c.Index))})");

        // Flow LeftToRight: 4 columns of 100 px, rows below each other.
        float error = LayoutError(i => (i % 4 * CellPx, i / 4 * CellPx), out var layout);
        s.Check(error < 1, $"left to right: 4 cells per row ({error:F1} px off: {layout})");

        // A click on the Button in cell (2, 1) = index 6 reaches the instance that shows 6, and only it.
        Click(2 * CellPx + 20, 1 * CellPx + 20);
        Frames(3);
        var clicked = cells.Where(c => c.Clicks.Count > 0).ToList();
        s.Check(clicked.Count == 1 && clicked[0].Clicks.SequenceEqual(new[] { 6 }),
            $"click on cell 6 -> instance of cell 6 ({string.Join("; ", clicked.Select(c => c.Index + ":" + string.Join(",", c.Clicks)))})");
        foreach (var c in cells)
            c.Clicks.Clear();

        // The way back. Single (default): a tap on cell 5 makes it current, selected and activated.
        activations.Clear();
        Tap(1, 1);
        s.Check(current.Value == 5 && Sel() == "5" && activations.SequenceEqual(new[] { 5 }),
            $"tap on cell 5 -> current 5, selection 5, activated 5 ({current.Value}; {Sel()}; {string.Join(",", activations)})");
        s.Check(cells.Count(c => c.Ran && c.IsCurrent) == 1 && cells.Single(c => c.Ran && c.IsCurrent).Index == 5
            && cells.Single(c => c.Ran && c.IsSelected).Index == 5, "cell 5 gets Is Current and Is Selected");

        // The arrow keys move the current cell in two directions and stop at the edge of the grid.
        const int shift = 0x02000000, keyLeft = 0x01000012, keyUp = 0x01000013, keyRight = 0x01000014, keyDown = 0x01000015, keyReturn = 0x01000004;
        Key(keyRight);
        s.Check(current.Value == 6, $"Right: 5 -> 6 ({current.Value})");
        Key(keyRight);
        s.Check(current.Value == 7, $"Right: 6 -> 7 ({current.Value})");
        Key(keyRight);
        s.Check(current.Value == 7, $"Right at the end of the row stays at 7 ({current.Value})");
        Key(keyDown);
        s.Check(current.Value == 11 && Sel() == "11", $"Down: 7 -> 11, selection follows ({current.Value}; {Sel()})");
        Key(keyLeft);
        s.Check(current.Value == 10, $"Left: 11 -> 10 ({current.Value})");
        Key(keyUp);
        Key(keyUp);
        s.Check(current.Value == 2, $"Up twice: 10 -> 6 -> 2 ({current.Value})");
        Key(keyUp);
        s.Check(current.Value == 2, $"Up at the top row stays at 2 ({current.Value})");
        mode = SelectionMode.Extended;
        Frames(1);
        Tap(2, 0); // sets the anchor of a range
        Key(keyDown, shift);
        s.Check(current.Value == 6 && Sel() == "2,3,4,5,6", $"Extended, Shift+Down: range 2..6, the cells in between ({current.Value}; {Sel()})");
        mode = SelectionMode.Single;
        Frames(1);
        activations.Clear();
        Key(keyReturn);
        s.Check(activations.SequenceEqual(new[] { 6 }), $"Enter activates the current cell ({string.Join(",", activations)})");

        // The patch sets current and selection: shown in the cells, no event back.
        current.Value = 9;
        selection.Value = new[] { 0, 9 }.ToSpread();
        Frames(3);
        s.Check(current.Value == 9 && Sel() == "0,9" && cells.Single(c => c.Ran && c.IsCurrent).Index == 9,
            $"patch sets current 9, selection 0,9 ({current.Value}; {Sel()})");

        // A cell's changed Item output goes into Items Channel at its index.
        var itemsCh = Channel.Create(items);
        itemsChannel = itemsCh;
        Frames(1);
        cells.Single(c => c.Ran && c.Index == 9).Edit = "Edited";
        Frames(1);
        s.Check(itemsCh.Value.Count == ItemCount && itemsCh.Value[9] == "Edited" && itemsCh.Value[10] == items[10],
            $"item output of cell 9 -> Items Channel ({itemsCh.Value[9]})");
        foreach (var c in cells)
            c.Edit = null;
        itemsChannel = null;
        current.Value = -1;
        selection.Value = Spread<int>.Empty;
        Frames(2);

        // Another Cell Size: 200 x 100 px cells, 2 per row.
        cellSize = new Vector2(2, 1);
        Frames(4);
        error = LayoutError(i => (i % 2 * 2 * CellPx, i / 2 * CellPx), out layout);
        s.Check(error < 1, $"cell size 200 x 100: 2 cells per row ({error:F1} px off: {layout})");
        cellSize = new Vector2(1, 1);
        Frames(4);

        // Flow TopToBottom: 3 cells per column (300 px), the next column to the right; Down moves one cell, Right a column.
        flow = FlowDirection.TopToBottom;
        Frames(4);
        error = LayoutError(i => (i / 3 * CellPx, i % 3 * CellPx), out layout);
        s.Check(error < 1, $"top to bottom: 3 cells per column ({error:F1} px off: {layout})");
        current.Value = 1;
        Frames(2);
        Key(keyDown);
        s.Check(current.Value == 2, $"top to bottom, Down: 1 -> 2 ({current.Value})");
        Key(keyDown);
        s.Check(current.Value == 2, $"top to bottom, Down at the end of the column stays at 2 ({current.Value})");
        Key(keyRight);
        s.Check(current.Value == 5, $"top to bottom, Right: 2 -> 5, the next column ({current.Value})");
        Key(keyLeft);
        Key(keyLeft);
        s.Check(current.Value == 2, $"top to bottom, Left at the first column stays at 2 ({current.Value})");
        flow = FlowDirection.LeftToRight;
        current.Value = -1;
        Frames(4);

        // Scroll down with the wheel: the slots are reused, no new instance.
        for (int i = 0; i < 60; i++)
        {
            NativeTest.vlqt_test_send_wheel(w, 200, 150, 0, -360);
            Frame();
        }
        Frames(30); // the flick comes to rest
        int afterFirst = cells.Count, topFirst = cells.Max(c => c.Index);
        for (int i = 0; i < 60; i++)
        {
            NativeTest.vlqt_test_send_wheel(w, 200, 150, 0, -360);
            Frame();
        }
        Frames(30);
        int top = cells.Max(c => c.Index);
        s.Info($"grid-view reuse: {initial} instances at the start, {afterFirst} after scrolling to cell {topFirst}, {cells.Count} after cell {top}");
        s.Check(top > 200, $"the wheel scrolled the grid ({top})");
        s.Check(cells.Count == afterFirst && top > topFirst + 100, $"scrolling on reuses the slots ({cells.Count} instances, {afterFirst} after the first phase)");
        s.Check(cells.Count <= 2 * initial, $"the pool of Qt stays small ({cells.Count} instances, {initial} at the start)");

        // After scrolling the Scene Bounds follow: the cells in view sit in one grid of 4 per row, and a click reaches the cell it hits.
        var ranCells = cells.Where(c => c.Ran).OrderBy(c => c.Index).ToList();
        var offsets = ranCells.Select(c => c.Bounds.Y * 100 - (c.Index / 4) * CellPx).ToList();
        s.Check(offsets.Count > 0 && offsets.Max() - offsets.Min() < 1 && ranCells.All(c => Math.Abs(c.Bounds.X * 100 - 5 - c.Index % 4 * CellPx) < 1),
            $"scene bounds follow the scrolling: one grid ({string.Join(" ", ranCells.Take(6).Select(c => $"{c.Index}@{c.Bounds.X * 100:F0},{c.Bounds.Y * 100:F0}"))})");
        foreach (var c in cells)
            c.Clicks.Clear();
        // The scroll position is not a multiple of the cell size: click the middle of the Button of a cell in column 1 in view.
        var target = ranCells.FirstOrDefault(c => c.Index % 4 == 1 && c.Bounds.Y * 100 > 10 && (c.Bounds.Y + c.Bounds.Height) * 100 < ViewH);
        s.Check(target is not null, "a cell of column 1 is fully in view");
        if (target is not null)
            Click((target.Bounds.X + target.Bounds.Width / 2) * 100, (target.Bounds.Y + target.Bounds.Height / 2) * 100);
        Frames(3);
        var hit = cells.Where(c => c.Clicks.Count > 0).ToList();
        s.Check(hit.Count == 1 && hit[0].Clicks.Count == 1 && hit[0].Clicks[0] == hit[0].Index && hit[0].Index == target?.Index,
            $"click after scrolling -> one instance, with the cell that was hit ({string.Join("; ", hit.Select(c => c.Index + ":" + string.Join(",", c.Clicks)))})");

        items = items.Take(5).ToSpread();
        Frames(5);
        s.Check(cells.Where(c => c.Ran).All(c => c.Index < 5), $"no cell beyond the 5 items ({string.Join(",", cells.Where(c => c.Ran).Select(c => c.Index))})");

        grid.Dispose();
        cmd.Clear();
        rec.Update(null, SpaceMapping.Default);
        if (cmd.Length > 0)
            s.Check(Native.Apply(w, cmd.EndFrame()) == 0, "clear");
        Native.vlqt_scene_destroy(w);
        s.Pump(1);
    }
}
