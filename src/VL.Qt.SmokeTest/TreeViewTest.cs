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

// TreeView region (docs/design/item-views.md) end to end, the ListView path on an outline: TreeViewNode<string> with C# delegate
// instances in place of patched ones → Reconciler → real QtNative → poll → FeedbackRouter. 2 000 folders of 5 files each (12 000
// items, depths 0 and 1) in a view of 400 x 400 px with rows of 40 px; checks that only the rows in view get a slot, that a click on
// the indicator expands and collapses a folder (Expanded written back), that the Expanded channel does the same, that the selection
// and the current row stay on their items when their folder collapses, Right and Left, an insert in front, and that scrolling reuses
// the slots.
[TestFixture, NonParallelizable]
public static class TreeViewTest
{
    /// <summary>TreeView: virtualised rows, expand and collapse by click and by channel, selection over a collapse, keys, edits, reuse.</summary>
    [Test, Category("tree-view")]
    public static void TreeView() => Scenario.Run(Run);

    private const int Folders = 2000, Files = 5;
    private const float RowPx = 40, ViewW = 400, ViewH = 400;

    /// <summary>Stands in for the patched region: one Button per row (placed 5 px into its content), its own node per instance.</summary>
    private sealed class Row : ITreeViewDelegate<string>, IDisposable
    {
        public readonly ButtonNode Button = new(UnexpectedMessages.Store());
        public int Index = -1, Depth = -1;
        public RectangleF Bounds;
        public bool Ran; // ran in the last frame: its slot shows a row
        public bool IsCurrent, IsSelected, IsExpanded, HasChildren;

        public IElement? Update(string item, int index, bool isCurrent, bool isSelected, int depth, bool isExpanded, bool hasChildren,
            out string changedItem, out bool remove)
        {
            remove = false;
            Index = index;
            Depth = depth;
            Ran = true;
            IsCurrent = isCurrent;
            IsSelected = isSelected;
            IsExpanded = isExpanded;
            HasChildren = hasChildren;
            changedItem = item;
            return Button.Update(false, new Vector2(0.5f, 0.3f), Matrix.Translation(0.05f, 0.05f, 0), RectangleAnchor.TopLeft, null, item, true,
                false, 1, false, false, null, null, null, out _, out _, out Bounds);
        }

        public void Dispose() => Button.Dispose();
    }

    private static void Run(Scenario s)
    {
        var w = NativeCalls.CreateWindow(800, 600, "VL.Qt tree view test");
        s.Check(w != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(w);
        var cmd = new CommandWriter();
        var rec = new Reconciler(cmd, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        var buf = new byte[1 << 16];
        var rows = new List<Row>();
        var tree = new TreeViewNode<string>(UnexpectedMessages.Store(), () =>
        {
            var r = new Row();
            rows.Add(r);
            return r;
        });
        var names = new List<string>();
        var depths = new List<int>();
        for (int f = 0; f < Folders; f++)
        {
            names.Add("Folder " + f);
            depths.Add(0);
            for (int i = 0; i < Files; i++)
            {
                names.Add($"File {f}.{i}");
                depths.Add(1);
            }
        }
        var items = names.ToSpread();
        var depth = depths.ToSpread();
        int slotCount = 0;
        var current = Channel.Create(-1);
        var selection = Channel.Create(Spread<int>.Empty);
        var expanded = Channel.Create(Spread<int>.Empty);

        void Frame()
        {
            foreach (var r in rows)
                r.Ran = false;
            var e = tree.Update(items, depth, new Vector2(ViewW / 100, ViewH / 100), Matrix.Identity, RectangleAnchor.TopLeft, RowPx / 100, 0.2f,
                current, SelectionMode.Single, selection, expanded, null, null, 1, false, null, null, null, out slotCount, out _, out _, out _, out _);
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
            Frames(3);
        }

        void Key(int key)
        {
            NativeTest.vlqt_test_send_key(w, key, 0);
            Frames(3);
        }

        // The items of the rows in view, top to bottom (by the Scene Bounds of their Buttons).
        string Shown() => string.Join(",", rows.Where(r => r.Ran && r.Bounds.Y * 100 >= 0 && r.Bounds.Y * 100 < ViewH)
            .OrderBy(r => r.Bounds.Y).Take(8).Select(r => r.Index));
        string Exp() => string.Join(",", expanded.Value);
        string Sel() => string.Join(",", selection.Value);

        // Only the top level shows, and only the rows in view get a slot.
        Frames(4);
        int initial = rows.Count;
        s.Info($"tree-view: {items.Count} items, {slotCount} slots, {initial} delegate instances; rows {Shown()}");
        s.Check(slotCount >= 10 && slotCount <= 40, $"only the rows in view get a slot ({slotCount})");
        s.Check(Shown() == "0,6,12,18,24,30,36,42", $"the top level shows, collapsed ({Shown()})");
        s.Check(rows.Single(r => r.Ran && r.Index == 0) is { HasChildren: true, IsExpanded: false, Depth: 0 }, "folder 0: has children, collapsed");

        // A click on the indicator of folder 0 (left in its row) expands it: its files show below it, Expanded = 0.
        Click(7, RowPx / 2);
        s.Check(Exp() == "0" && Shown() == "0,1,2,3,4,5,6,12", $"indicator click expands folder 0 ({Exp()}; {Shown()})");
        var file = rows.SingleOrDefault(r => r.Ran && r.Index == 1);
        s.Check(file is { Depth: 1, HasChildren: false }, "file 0.0: depth 1, no children");
        s.Check(file is not null && file.Bounds.X * 100 > 20 + 5 + 14, $"file 0.0 is indented ({(file?.Bounds.X ?? 0) * 100:F0} px)");
        Click(7, RowPx / 2);
        s.Check(Exp() == "" && Shown() == "0,6,12,18,24,30,36,42", $"a second click collapses it ({Exp()}; {Shown()})");

        // The Expanded channel expands folder 1 (item 6) without an event back.
        expanded.Value = new[] { 6 }.ToSpread();
        Frames(3);
        s.Check(Exp() == "6" && Shown() == "0,6,7,8,9,10,11,12", $"Expanded = 6 expands folder 1 ({Exp()}; {Shown()})");

        // A tap on file 1.1 (item 8, third row below folder 1) selects it; collapsing folder 1 keeps selection and current on item 8.
        Click(300, 3 * RowPx + RowPx / 2);
        s.Check(current.Value == 8 && Sel() == "8", $"tap on file 1.1 -> current 8, selection 8 ({current.Value}; {Sel()})");
        expanded.Value = Spread<int>.Empty;
        Frames(3);
        s.Check(current.Value == 8 && Sel() == "8" && Shown() == "0,6,12,18,24,30,36,42",
            $"collapse keeps current and selection on the hidden item 8 ({current.Value}; {Sel()}; {Shown()})");
        expanded.Value = new[] { 6 }.ToSpread();
        Frames(3);
        s.Check(rows.SingleOrDefault(r => r.Ran && r.Index == 8) is { IsSelected: true, IsCurrent: true }, "expanded again, item 8 is still selected");

        // Right and Left on the current folder expand and collapse it; Down moves through the rows shown.
        const int keyLeft = 0x01000012, keyRight = 0x01000014, keyDown = 0x01000015;
        expanded.Value = Spread<int>.Empty;
        current.Value = 0;
        Frames(3);
        Key(keyRight);
        s.Check(Exp() == "0", $"Right expands folder 0 ({Exp()})");
        Key(keyDown);
        s.Check(current.Value == 1, $"Down goes to its first file ({current.Value})");
        Key(keyLeft);
        s.Check(current.Value == 0, $"Left on a file goes to its folder ({current.Value})");
        Key(keyLeft);
        s.Check(Exp() == "" && Shown() == "0,6,12,18,24,30,36,42", $"Left collapses it ({Exp()}; {Shown()})");

        // An insert in front (a new folder with one file at the head) moves expanded, current and selection with their items.
        expanded.Value = new[] { 6 }.ToSpread();
        selection.Value = new[] { 8 }.ToSpread();
        current.Value = 8;
        Frames(3);
        items = new[] { "New", "New.0" }.Concat(names).ToSpread();
        depth = new[] { 0, 1 }.Concat(depths).ToSpread();
        Frames(4);
        s.Check(Exp() == "8" && Sel() == "10" && current.Value == 10 && Shown() == "0,2,8,9,10,11,12,13",
            $"insert at the head: expanded 8, selection 10, current 10 ({Exp()}; {Sel()}; {current.Value}; {Shown()})");
        items = names.ToSpread();
        depth = depths.ToSpread();
        expanded.Value = Spread<int>.Empty;
        selection.Value = Spread<int>.Empty;
        current.Value = -1;
        Frames(4);

        // Scroll down with the wheel: the slots are reused, no new instance.
        for (int i = 0; i < 60; i++)
        {
            NativeTest.vlqt_test_send_wheel(w, 200, 200, 0, -360);
            Frame();
        }
        Frames(30);
        int afterFirst = rows.Count, topFirst = rows.Max(r => r.Index);
        for (int i = 0; i < 60; i++)
        {
            NativeTest.vlqt_test_send_wheel(w, 200, 200, 0, -360);
            Frame();
        }
        Frames(30);
        int top = rows.Max(r => r.Index);
        s.Info($"tree-view reuse: {initial} instances at the start, {afterFirst} after scrolling to item {topFirst}, {rows.Count} after item {top}");
        s.Check(top > 600, $"the wheel scrolled the tree ({top})");
        s.Check(rows.Count == afterFirst && top > topFirst + 300, $"scrolling on reuses the slots ({rows.Count} instances, {afterFirst} after the first phase)");
        s.Check(rows.Count <= 2 * initial, $"the pool of Qt stays small ({rows.Count} instances, {initial} at the start)");
        var shown = rows.Where(r => r.Ran && r.Bounds.Y * 100 >= 0 && r.Bounds.Y * 100 < ViewH).OrderBy(r => r.Bounds.Y).ToList();
        s.Check(shown.Count > 0 && shown.All(r => r.Index % (Files + 1) == 0)
            && shown.Zip(shown.Skip(1)).All(p => p.Second.Index == p.First.Index + Files + 1),
            $"after scrolling the rows in view are consecutive folders ({string.Join(",", shown.Select(r => r.Index))})");

        tree.Dispose();
        cmd.Clear();
        rec.Update(null, SpaceMapping.Default);
        if (cmd.Length > 0)
            s.Check(Native.Apply(w, cmd.EndFrame()) == 0, "clear");
        Native.vlqt_scene_destroy(w);
        s.Pump(1);
    }
}
