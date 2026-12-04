using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Color = System.Drawing.Color;
using Bitmap = System.Drawing.Bitmap;
using System.IO;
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

// TableView region (docs/design/item-views.md) end to end, the ListView path with columns: TableViewNode<string> with C# delegate
// instances in place of patched ones, a HorizontalHeaderView above and a VerticalHeaderView beside it → Reconciler → real QtNative →
// poll → FeedbackRouter. 10 000 rows x 5 columns in a view of 400 x 300 px (columns 150 px, rows 40 px); checks that only the cells in
// view get a slot and an instance, their Scene Bounds with the default and with given Column Widths, a click on a cell, the way back
// (a tap makes the row current and selected, the column current and activates; Down, Up, Left and Right move; Enter activates; the
// patch sets row, column and selection; a cell's changed item goes into Items Channel), that scrolling reuses the slots, and that the
// header views follow the table when it scrolls (their column and row borders, read from the pixels, move with the cells).
[TestFixture, NonParallelizable]
public static class TableViewTest
{
    /// <summary>TableView with the two header views: virtualised cells, columns and their widths, click per cell, selection, current row
    /// and column, keys, activation, item edits, reuse while scrolling, the headers following both scroll directions.</summary>
    [Test, Category("table-view")]
    public static void TableView() => Scenario.Run(Run);

    private const int RowCount = 10_000, Columns = 5;
    private const float ColW = 150, RowH = 40, ViewW = 400, ViewH = 300, HeaderH = 40, HeaderW = 60;

    /// <summary>Stands in for the patched region: one Button per cell (placed 5 px into it), its own node (feedback slot) per instance.</summary>
    private sealed class Cell : ITableViewDelegate<string>, IDisposable
    {
        public readonly ButtonNode Button = new(UnexpectedMessages.Store());
        public int Index = -1, Column = -1;
        public readonly List<(int Row, int Column)> Clicks = new();
        public RectangleF Bounds;
        public bool Ran; // ran in the last frame: its slot shows a cell
        public bool IsCurrent, IsSelected;
        public string? Edit; // the Item output while set, else the item

        public IElement? Update(string item, int index, int column, bool isCurrent, bool isSelected, out string changedItem, out bool remove)
        {
            remove = false;
            Index = index;
            Column = column;
            Ran = true;
            IsCurrent = isCurrent;
            IsSelected = isSelected;
            changedItem = Edit ?? item;
            var e = Button.Update(false, new Vector2(0.5f, 0.3f), Matrix.Translation(0.05f, 0.05f, 0), RectangleAnchor.TopLeft, null, item + "/" + column, true,
                false, 1, false, false, null, null, null, out bool bang, out _, out Bounds);
            if (bang)
                Clicks.Add((index, column));
            return e;
        }

        public void Dispose() => Button.Dispose();
    }

    private static void Run(Scenario s)
    {
        var w = NativeCalls.CreateWindow(800, 600, "VL.Qt table view test");
        s.Check(w != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(w);
        var cmd = new CommandWriter();
        var rec = new Reconciler(cmd, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        var buf = new byte[1 << 16];
        var cells = new List<Cell>();
        var table = new TableViewNode<string>(UnexpectedMessages.Store(), () =>
        {
            var c = new Cell();
            cells.Add(c);
            return c;
        });
        var hHeader = new HorizontalHeaderViewNode(UnexpectedMessages.Store());
        var vHeader = new VerticalHeaderViewNode(UnexpectedMessages.Store());
        var items = Enumerable.Range(0, RowCount).Select(i => "R" + i).ToSpread();
        int slotCount = 0;
        var widths = Spread<float>.Empty;
        var current = Channel.Create(-1);
        var column = Channel.Create(-1);
        var selection = Channel.Create(Spread<int>.Empty);
        var mode = SelectionMode.Single;
        IChannel<Spread<string>>? itemsChannel = null;
        var activations = new List<int>();
        var titles = new[] { "One", "Two", "Three", "Four", "Five" }.ToSpread();
        var dir = Path.Combine(SmokeParameters.SmokeDir, "table-view");
        Directory.CreateDirectory(dir);

        void Frame()
        {
            foreach (var c in cells)
                c.Ran = false;
            var t = table.Update(items, new Vector2(ViewW / 100, ViewH / 100), Matrix.Translation(HeaderW / 100, HeaderH / 100, 0), RectangleAnchor.TopLeft,
                Columns, widths, RowH / 100, current, column, mode, selection, itemsChannel, 1, false, null, null, out slotCount, out int activated, out _, out _, out _);
            if (activated >= 0)
                activations.Add(activated);
            var h = hHeader.Update(t, new Vector2(ViewW / 100, HeaderH / 100), Matrix.Translation(HeaderW / 100, 0, 0), RectangleAnchor.TopLeft, titles, 1, false, null, null,
                out _, out _);
            var v = vHeader.Update(t, new Vector2(HeaderW / 100, ViewH / 100), Matrix.Translation(0, HeaderH / 100, 0), RectangleAnchor.TopLeft,
                Enumerable.Range(1, 40).Select(i => "#" + i).ToSpread(), 1, false, null, null, out _, out _);
            var root = new Group { Children = ImmutableArray.Create((Element)h, (Element)v, (Element)t) };
            cmd.Clear();
            rec.Update(root, SpaceMapping.Default);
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

        // Cell (row, column) of the table at the unscrolled position: x of its left edge in the window, with the column widths of the moment.
        float ColX(int col) => HeaderW + Enumerable.Range(0, col).Sum(c => c < widths.Count ? widths[c] * 100 : ColW);
        float ColWidth(int col) => col < widths.Count ? widths[col] * 100 : ColW;

        void Tap(int row, int col)
        {
            Click(ColX(col) + 100, HeaderH + row * RowH + 20); // right of and below the Button: the cell itself
            Frames(2);
        }

        void Key(int key, int modifiers = 0)
        {
            NativeTest.vlqt_test_send_key(w, key, modifiers);
            Frames(2);
        }

        string Sel() => string.Join(",", selection.Value);

        // The Button of every cell in view sits 5 px into its cell: how far is each from where the table puts it (scroll offsets scrollX, scrollY)?
        float LayoutError(float scrollX, float scrollY, out string list)
        {
            var ran = cells.Where(c => c.Ran).OrderBy(c => c.Index).ThenBy(c => c.Column).ToList();
            list = string.Join(" ", ran.Take(6).Select(c => $"{c.Index}/{c.Column}@{c.Bounds.X * 100:F0},{c.Bounds.Y * 100:F0}"));
            return ran.Count == 0 ? float.NaN : ran.Max(c =>
                Math.Max(Math.Abs(c.Bounds.X * 100 - 5 - (ColX(c.Column) - scrollX)), Math.Abs(c.Bounds.Y * 100 - 5 - (HeaderH + c.Index * RowH - scrollY))));
        }

        // The borders of the header cells: x of the pixel columns along the top of the horizontal header (4 px below its edge, above the text)
        // where the colour jumps, and y of the pixel rows along the left of the vertical header. A border is two edges a few px apart: edges
        // closer than 6 px are one.
        List<float> Borders(string name, bool horizontal)
        {
            var path = Path.Combine(dir, name + ".png");
            if (NativeTest.vlqt_test_window_grab(w, path) != 0)
                return new List<float>();
            using var b = new Bitmap(path);
            float scale = b.Width / 800f;
            var edges = new List<float>();
            int length = horizontal ? (int)(ViewW + HeaderW) : (int)(ViewH + HeaderH);
            int from = horizontal ? (int)HeaderW : (int)HeaderH;
            Color Px(int p) => horizontal ? b.GetPixel((int)(p * scale), (int)(4 * scale)) : b.GetPixel((int)(4 * scale), (int)(p * scale));
            for (int p = from + 1; p < length - 1; p++)
            {
                var a = Px(p - 1);
                var c = Px(p);
                if (Math.Abs(a.R - c.R) + Math.Abs(a.G - c.G) + Math.Abs(a.B - c.B) > 60 && (edges.Count == 0 || p - edges[^1] >= 6))
                    edges.Add(p);
            }
            return edges;
        }

        // Only the cells in view: 3 columns (150 px of 400) x 8 rows (40 px of 300), plus the cache margin of Qt; nothing near 50 000.
        Frames(5);
        int initial = cells.Count;
        s.Info($"table-view: {RowCount} rows x {Columns} columns, {slotCount} slots, {initial} delegate instances after the first frames");
        s.Perf("table-view slots", slotCount, "slots");
        s.Check(slotCount >= 24 && slotCount <= 120, $"only the cells in view get a slot ({slotCount})");
        // A slot Qt keeps pooled shows no cell and has no instance yet.
        s.Check(initial >= 24 && initial <= slotCount, $"one delegate instance per slot that shows a cell ({initial} instances, {slotCount} slots)");
        s.Check(cells.All(c => c.Index >= 0 && c.Index < 40 && c.Column >= 0 && c.Column < Columns),
            $"the slots show the first cells ({string.Join(",", cells.Take(12).Select(c => c.Index + "/" + c.Column))})");
        s.Check(cells.Select(c => (c.Index, c.Column)).Distinct().Count() == cells.Count(c => c.Ran), "no two slots show the same cell");

        float error = LayoutError(0, 0, out var layout);
        s.Check(error < 1, $"cells in a grid of 150 x 40 px ({error:F1} px off: {layout})");

        // The header views are in place: one border per column in the horizontal header, one per row in the vertical one.
        Frames(2);
        var hBorders = Borders("headers_start", true);
        var vBorders = Borders("headers_start_v", false);
        s.Info($"table-view: header borders x: {string.Join(",", hBorders)}; y: {string.Join(",", vBorders)}");

        // A click on the Button in cell (row 2, column 1) reaches the instance that shows it, and only it.
        Click(ColX(1) + 20, HeaderH + 2 * RowH + 20);
        Frames(3);
        var clicked = cells.Where(c => c.Clicks.Count > 0).ToList();
        s.Check(clicked.Count == 1 && clicked[0].Clicks.SequenceEqual(new[] { (2, 1) }),
            $"click on cell 2/1 -> the instance of cell 2/1 ({string.Join("; ", clicked.Select(c => c.Index + "/" + c.Column + ":" + string.Join(",", c.Clicks)))})");
        foreach (var c in cells)
            c.Clicks.Clear();

        // The way back. Single (default): a tap on cell 3/2 makes row 3 current and selected, column 2 current, and activates row 3.
        activations.Clear();
        Tap(3, 2);
        s.Check(current.Value == 3 && column.Value == 2 && Sel() == "3" && activations.SequenceEqual(new[] { 3 }),
            $"tap on cell 3/2 -> current 3, column 2, selection 3, activated 3 ({current.Value}; {column.Value}; {Sel()}; {string.Join(",", activations)})");
        s.Check(cells.Count(c => c.Ran && c.IsCurrent) == 1 && cells.Single(c => c.Ran && c.IsCurrent) is { Index: 3, Column: 2 }
            && cells.Where(c => c.Ran && c.Index == 3).All(c => c.IsSelected) && cells.Count(c => c.Ran && c.IsSelected) == cells.Count(c => c.Ran && c.Index == 3),
            "only cell 3/2 is current, the cells of row 3 are selected");

        // Keys: Up and Down move the row, Left and Right the column; both stop at the edge.
        const int shift = 0x02000000, keyLeft = 0x01000012, keyUp = 0x01000013, keyRight = 0x01000014, keyDown = 0x01000015, keyReturn = 0x01000004;
        Key(keyDown);
        s.Check(current.Value == 4 && column.Value == 2 && Sel() == "4", $"Down: row 3 -> 4, selection follows ({current.Value}; {column.Value}; {Sel()})");
        Key(keyRight);
        Key(keyRight);
        s.Check(current.Value == 4 && column.Value == 4, $"Right twice: column 2 -> 4, the row stays ({current.Value}; {column.Value})");
        Key(keyRight);
        s.Check(column.Value == 4, $"Right at the last column stays at 4 ({column.Value})");
        Key(keyLeft);
        s.Check(column.Value == 3 && current.Value == 4, $"Left: column 4 -> 3 ({column.Value}; {current.Value})");
        Key(keyUp);
        Key(keyUp);
        Key(keyUp);
        Key(keyUp);
        Key(keyUp);
        s.Check(current.Value == 0, $"Up to the first row stays at 0 ({current.Value})");
        mode = SelectionMode.Extended;
        Frames(1);
        Tap(1, 0); // the anchor of a range
        Key(keyDown, shift);
        Key(keyDown, shift);
        s.Check(current.Value == 3 && Sel() == "1,2,3", $"Extended, Shift+Down twice: rows 1..3 ({current.Value}; {Sel()})");
        mode = SelectionMode.Single;
        Frames(1);
        activations.Clear();
        Key(keyReturn);
        s.Check(activations.SequenceEqual(new[] { 3 }), $"Enter activates the current row ({string.Join(",", activations)})");

        // The patch sets row, column and selection: shown in the cells, no event back.
        current.Value = 6;
        column.Value = 1;
        selection.Value = new[] { 0, 6 }.ToSpread();
        Frames(3);
        s.Check(current.Value == 6 && column.Value == 1 && Sel() == "0,6" && cells.Single(c => c.Ran && c.IsCurrent) is { Index: 6, Column: 1 },
            $"patch sets row 6, column 1, selection 0,6 ({current.Value}; {column.Value}; {Sel()})");

        // A cell's changed Item output goes into Items Channel at its row.
        var itemsCh = Channel.Create(items);
        itemsChannel = itemsCh;
        Frames(1);
        cells.Single(c => c.Ran && c.Index == 6 && c.Column == 2).Edit = "Edited";
        Frames(1);
        s.Check(itemsCh.Value.Count == RowCount && itemsCh.Value[6] == "Edited" && itemsCh.Value[7] == items[7],
            $"item output of cell 6/2 -> Items Channel ({itemsCh.Value[6]})");
        foreach (var c in cells)
            c.Edit = null;
        itemsChannel = null;
        current.Value = -1;
        column.Value = -1;
        selection.Value = Spread<int>.Empty;
        Frames(2);

        // Column Widths: 100, 200, 100, then the default.
        widths = new[] { 1f, 2f, 1f }.ToSpread();
        Frames(5);
        error = LayoutError(0, 0, out layout);
        s.Check(error < 1, $"column widths 100, 200, 100, 150, 150 ({error:F1} px off: {layout})");
        widths = Spread<float>.Empty;
        Frames(4);

        // Scroll sideways with the wheel (the content is 750 px wide in a view of 400): the cells and the horizontal header move together.
        for (int i = 0; i < 6; i++)
        {
            NativeTest.vlqt_test_send_wheel(w, HeaderW + 200, HeaderH + 150, -120, 0);
            Frame();
        }
        Frames(20);
        var anyCell = cells.First(c => c.Ran && c.Column == 2);
        float scrollX = ColX(2) - (anyCell.Bounds.X * 100 - 5);
        s.Info($"table-view: scrolled sideways by {scrollX:F0} px");
        s.Check(scrollX > 20, $"the wheel scrolled the table sideways ({scrollX:F1} px)");
        error = LayoutError(scrollX, 0, out layout);
        s.Check(error < 1, $"cells after scrolling sideways: still one grid ({error:F1} px off: {layout})");
        var hAfter = Borders("headers_scrolled_x", true);
        var expected = Enumerable.Range(0, Columns + 1).Select(c => ColX(c) - scrollX).Where(x => x > HeaderW && x < HeaderW + ViewW - 1).ToList();
        s.Info($"table-view: header borders x after scrolling sideways: {string.Join(",", hAfter)}; the cells' column borders: {string.Join(",", expected)}");
        s.Check(hAfter.Count > 0 && expected.All(x => hAfter.Any(b => Math.Abs(b - x) <= 2)) && hAfter.All(b => expected.Any(x => Math.Abs(b - x) <= 2)),
            "the horizontal header follows the table: its borders are the borders of the columns");
        for (int i = 0; i < 6; i++)
        {
            NativeTest.vlqt_test_send_wheel(w, HeaderW + 200, HeaderH + 150, 120, 0);
            Frame();
        }
        Frames(20);

        // Scroll down with the wheel: the slots are reused, no new instance; the vertical header follows.
        for (int i = 0; i < 60; i++)
        {
            NativeTest.vlqt_test_send_wheel(w, HeaderW + 200, HeaderH + 150, 0, -360);
            Frame();
        }
        Frames(30); // the flick comes to rest
        int afterFirst = cells.Count, topFirst = cells.Max(c => c.Index);
        for (int i = 0; i < 60; i++)
        {
            NativeTest.vlqt_test_send_wheel(w, HeaderW + 200, HeaderH + 150, 0, -360);
            Frame();
        }
        Frames(30);
        int top = cells.Max(c => c.Index);
        s.Info($"table-view reuse: {initial} instances at the start, {afterFirst} after scrolling to row {topFirst}, {cells.Count} after row {top}");
        s.Check(top > 200, $"the wheel scrolled the table down ({top})");
        s.Check(cells.Count == afterFirst && top > topFirst + 100, $"scrolling on reuses the slots ({cells.Count} instances, {afterFirst} after the first phase)");
        s.Check(cells.Count <= 2 * initial, $"the pool of Qt stays small ({cells.Count} instances, {initial} at the start)");

        // After scrolling the Scene Bounds follow, and a click reaches the cell it hits.
        var ran = cells.Where(c => c.Ran).ToList();
        var anyRow = ran.First(c => c.Column == 0);
        float scrollY = HeaderH + anyRow.Index * RowH - (anyRow.Bounds.Y * 100 - 5);
        error = LayoutError(0, scrollY, out layout);
        s.Check(error < 1, $"scene bounds follow the scrolling: one grid ({error:F1} px off: {layout})");
        var vAfter = Borders("headers_scrolled_y", false);
        var expectedY = Enumerable.Range(0, 3000).Select(r => HeaderH + r * RowH - scrollY).Where(y => y > HeaderH + 1 && y < HeaderH + ViewH - 1).ToList();
        expectedY = expectedY.Where(y => ran.Any(c => Math.Abs(c.Bounds.Y * 100 - 5 - y) < 1)).ToList();
        s.Info($"table-view: header borders y after scrolling down: {string.Join(",", vAfter)}; the rows' borders: {string.Join(",", expectedY)}");
        s.Check(vAfter.Count > 0 && expectedY.All(y => vAfter.Any(b => Math.Abs(b - y) <= 2)) && vAfter.All(b => expectedY.Any(y => Math.Abs(b - y) <= 2)),
            "the vertical header follows the table: its borders are the borders of the rows");
        foreach (var c in cells)
            c.Clicks.Clear();
        var target = ran.FirstOrDefault(c => c.Column == 1 && c.Bounds.Y * 100 > HeaderH + 10 && (c.Bounds.Y + c.Bounds.Height) * 100 < HeaderH + ViewH);
        s.Check(target is not null, "a cell of column 1 is fully in view");
        if (target is not null)
            Click((target.Bounds.X + target.Bounds.Width / 2) * 100, (target.Bounds.Y + target.Bounds.Height / 2) * 100);
        Frames(3);
        var hit = cells.Where(c => c.Clicks.Count > 0).ToList();
        s.Check(hit.Count == 1 && hit[0].Clicks.Count == 1 && hit[0].Clicks[0] == (target?.Index, 1) && hit[0].Index == target?.Index,
            $"click after scrolling -> one instance, with the cell that was hit ({string.Join("; ", hit.Select(c => c.Index + "/" + c.Column + ":" + string.Join(",", c.Clicks)))})");

        // Fewer rows and columns: no cell beyond them.
        items = items.Take(5).ToSpread();
        Frames(5);
        s.Check(cells.Where(c => c.Ran).All(c => c.Index < 5), $"no cell beyond the 5 rows ({string.Join(",", cells.Where(c => c.Ran).Select(c => c.Index))})");

        table.Dispose();
        hHeader.Dispose();
        vHeader.Dispose();
        cmd.Clear();
        rec.Update(null, SpaceMapping.Default);
        if (cmd.Length > 0)
            s.Check(Native.Apply(w, cmd.EndFrame()) == 0, "clear");
        Native.vlqt_scene_destroy(w);
        s.Pump(1);
    }
}
