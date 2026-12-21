using System;
using System.Collections.Generic;
using System.Diagnostics;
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

// ListView region (docs/design/item-views.md) end to end: ListViewNode<string> with C# delegate instances in place of patched
// ones → Reconciler → real QtNative → poll → FeedbackRouter. 10 000 items; checks that only the rows in view get a slot and a
// delegate instance, that scrolling reuses the slots (no new instances), that a click on a row reaches the instance that shows that
// row, the way back (a tap selects and makes the row current, Ctrl and Shift taps in Extended, the arrow keys move the current row
// and Shift extends the selection, a tap and Enter activate, a row's changed item goes into Items Channel), that the Scene Bounds of
// the rows follow the scrolling, that inserts and removes (SET_MODEL) keep the scroll position, that Row Height 0 makes each row as
// high as its content, and measures the C# allocation and time per frame while scrolling.
[TestFixture, NonParallelizable]
public static class ListViewTest
{
    /// <summary>ListView: virtualised rows, reuse while scrolling, click per row, selection, current, activation, item edits, bounds,
    /// edits, row height 0, cost per frame.</summary>
    [Test, Category("list-view")]
    public static void ListView() => Scenario.Run(Run);

    private const int ItemCount = 10_000;
    private const float RowPx = 40, ViewPx = 400;

    /// <summary>Stands in for the patched region: one Button per row, its own node (feedback slot) per instance.</summary>
    private sealed class Row : IItemViewDelegate<string>, IDisposable
    {
        public readonly ButtonNode Button = new(UnexpectedMessages.Store());
        public int Index = -1;
        public readonly List<int> Clicks = new();
        public RectangleF Bounds;
        public bool Ran; // ran in the last frame: its slot shows a row
        public bool IsCurrent, IsSelected;
        public string? Edit; // the Item output while set, else the item
        public bool Remove;  // the Remove output
        public string Item = "";

        public IElement? Update(string item, int index, bool isCurrent, bool isSelected, out string changedItem, out bool remove)
        {
            remove = Remove;
            Item = item;
            Index = index;
            Ran = true;
            IsCurrent = isCurrent;
            IsSelected = isSelected;
            changedItem = Edit ?? item;
            var e = Button.Update(false, new Vector2(2, 0.3f), Matrix.Translation(0.05f, 0.05f, 0), RectangleAnchor.TopLeft, null, item, true,
                false, 1, false, false, null, null, null, out bool bang, out _, out Bounds);
            if (bang)
                Clicks.Add(index);
            return e;
        }

        public void Dispose() => Button.Dispose();
    }

    private static void Run(Scenario s)
    {
        var w = NativeCalls.CreateWindow(800, 600, "VL.Qt list view test");
        s.Check(w != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(w);
        var cmd = new CommandWriter();
        var rec = new Reconciler(cmd, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        var buf = new byte[1 << 16];
        var rows = new List<Row>();
        var list = new ListViewNode<string>(UnexpectedMessages.Store(), () =>
        {
            var r = new Row();
            rows.Add(r);
            return r;
        });
        var items = Enumerable.Range(0, ItemCount).Select(i => "Item " + i).ToSpread();
        int slotCount = 0;
        long frameBytes = 0;
        double frameMs = 0;
        float rowHeight = RowPx / 100;
        var current = Channel.Create(-1);
        var selection = Channel.Create(Spread<int>.Empty);
        var mode = SelectionMode.Single;
        IChannel<Spread<string>>? itemsChannel = null;
        int activated = -1;
        var activations = new List<int>();
        var removals = new List<int>(); // On Removed, every frame that had a removal

        void Frame()
        {
            // Measured: the node with its delegate instances and the reconciler, the C# part of a frame.
            foreach (var r in rows)
                r.Ran = false;
            var t0 = Stopwatch.GetTimestamp();
            long b0 = GC.GetAllocatedBytesForCurrentThread();
            var e = list.Update(items, new Vector2(ViewPx / 100, ViewPx / 100), Matrix.Identity, RectangleAnchor.TopLeft, rowHeight, current,
                mode, selection, itemsChannel, 1, false, null, null, out slotCount, out activated, out var removed, out _, out _);
            removals.AddRange(removed);
            if (activated >= 0)
                activations.Add(activated);
            cmd.Clear();
            rec.Update((Element)e, SpaceMapping.Default);
            frameBytes = GC.GetAllocatedBytesForCurrentThread() - b0;
            frameMs = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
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

        // The rows in view: 400 / 40 = 10, plus Qt's cache margin; nothing near 10 000.
        Frames(4);
        int initial = rows.Count;
        s.Info($"list-view: {ItemCount} items, {slotCount} slots, {initial} delegate instances after the first frames");
        s.Perf("list-view slots", slotCount, "slots");
        s.Check(slotCount >= 10 && slotCount <= 40, $"only the rows in view get a slot ({slotCount})");
        s.Check(initial == slotCount, $"one delegate instance per slot ({initial} instances, {slotCount} slots)");
        s.Check(rows.All(r => r.Index >= 0 && r.Index < 40), $"the slots show the first rows ({string.Join(",", rows.Select(r => r.Index))})");

        // A click on row 3 reaches the instance that shows row 3, and only it.
        Click(60, 3 * RowPx + 20);
        Frames(3);
        var clicked = rows.Where(r => r.Clicks.Count > 0).ToList();
        s.Check(clicked.Count == 1 && clicked[0].Clicks.SequenceEqual(new[] { 3 }),
            $"click on row 3 -> instance of row 3 ({string.Join("; ", clicked.Select(r => r.Index + ":" + string.Join(",", r.Clicks)))})");
        foreach (var r in rows)
            r.Clicks.Clear();

        // The way back. Single (default): the tap on row 3 made it current, selected and activated it; the rows know it.
        string Sel() => string.Join(",", selection.Value);
        s.Check(current.Value == 3 && Sel() == "3" && activations.SequenceEqual(new[] { 3 }),
            $"tap on row 3 -> current 3, selection 3, activated 3 ({current.Value}; {Sel()}; {string.Join(",", activations)})");
        s.Check(rows.Count(r => r.Ran && r.IsCurrent) == 1 && rows.Single(r => r.Ran && r.IsCurrent).Index == 3
            && rows.Single(r => r.Ran && r.IsSelected).Index == 3, "row 3 gets Is Current and Is Selected");
        void Tap(int row, int modifiers)
        {
            NativeTest.vlqt_test_set_modifiers(w, modifiers);
            Click(300, row * RowPx + 20); // right of the Button: the row itself
            NativeTest.vlqt_test_set_modifiers(w, 0);
            Frames(2);
        }
        void Key(int key, int modifiers)
        {
            NativeTest.vlqt_test_send_key(w, key, modifiers);
            Frames(2);
        }
        const int ctrl = 0x04000000, shift = 0x02000000, keyDown = 0x01000015, keyReturn = 0x01000004;
        mode = SelectionMode.Extended;
        Frames(1);
        activations.Clear();
        Tap(1, 0);
        s.Check(Sel() == "1" && current.Value == 1, $"extended: tap row 1 -> 1 ({Sel()}, current {current.Value})");
        Tap(4, ctrl);
        s.Check(Sel() == "1,4" && current.Value == 4, $"extended: Ctrl+tap row 4 -> 1,4 ({Sel()}, current {current.Value})");
        Tap(6, shift);
        s.Check(Sel() == "4,5,6" && current.Value == 6, $"extended: Shift+tap row 6 -> 4,5,6 from the anchor ({Sel()}, current {current.Value})");
        s.Check(activations.SequenceEqual(new[] { 1 }), $"only the plain tap activates ({string.Join(",", activations)})");
        Key(keyDown, shift);
        s.Check(current.Value == 7 && Sel() == "4,5,6,7", $"Shift+Down -> current 7, 4..7 ({current.Value}; {Sel()})");
        Key(keyDown, 0);
        s.Check(current.Value == 8 && Sel() == "8", $"Down -> current 8, selection 8 ({current.Value}; {Sel()})");
        activations.Clear();
        Key(keyReturn, 0);
        s.Check(activations.SequenceEqual(new[] { 8 }), $"Enter activates the current row ({string.Join(",", activations)})");
        // The patch sets current and selection: shown in the rows, no event back.
        current.Value = 2;
        selection.Value = new[] { 0, 2 }.ToSpread();
        Frames(3);
        s.Check(current.Value == 2 && Sel() == "0,2" && rows.Single(r => r.Ran && r.IsCurrent).Index == 2,
            $"patch sets current 2, selection 0,2 ({current.Value}; {Sel()})");
        // A row's changed Item output goes into Items Channel at its index.
        var itemsCh = Channel.Create(items);
        itemsChannel = itemsCh;
        Frames(1);
        rows.Single(r => r.Ran && r.Index == 2).Edit = "Edited";
        Frames(1);
        s.Check(itemsCh.Value.Count == ItemCount && itemsCh.Value[2] == "Edited" && itemsCh.Value[3] == items[3],
            $"item output of row 2 -> Items Channel ({itemsCh.Value[2]})");
        foreach (var r in rows)
            r.Edit = null;
        itemsChannel = null;
        mode = SelectionMode.Single;
        current.Value = -1;
        selection.Value = Spread<int>.Empty;
        Frames(2);

        // A row's Remove output takes the row out of Items Channel and shows in On Removed; the rows behind it move up, current row and
        // selection move down with them (the patch feeds Items from the channel: here the next frame's input).
        itemsChannel = itemsCh;
        items = itemsCh.Value;
        current.Value = 8;
        selection.Value = new[] { 3, 8 }.ToSpread();
        Frames(3);
        string item5 = items[5], item6 = items[6];
        removals.Clear();
        var removed5 = rows.Single(r => r.Ran && r.Index == 5);
        removed5.Remove = true;
        Frame();
        s.Check(removals.SequenceEqual(new[] { 5 }) && itemsCh.Value.Count == ItemCount - 1 && itemsCh.Value[5] == item6 && itemsCh.Value[4] == items[4],
            $"Remove of row 5 -> On Removed 5, row taken out of Items Channel ({string.Join(",", removals)}; {itemsCh.Value.Count} items, row 5 now {itemsCh.Value[5]})");
        items = itemsCh.Value;
        removals.Clear();
        Frames(4);
        s.Check(removals.Count == 0, $"Remove staying true does not repeat ({string.Join(",", removals)})");
        s.Check(rows.Where(r => r.Ran && r.Index == 5).All(r => r.Item == item6) && itemsCh.Value.Count == ItemCount - 1,
            $"the rows behind the removed one moved up (row 5 shows {rows.FirstOrDefault(r => r.Ran && r.Index == 5)?.Item}, was {item5}, now {item6})");
        s.Check(current.Value == 7 && Sel() == "3,7", $"current and selection moved down behind the removed row ({current.Value}; {Sel()})");
        removed5.Remove = false;
        itemsChannel = null;
        current.Value = -1;
        selection.Value = Spread<int>.Empty;
        Frames(2);

        // Scroll down with the wheel: the slots are reused, no new instance; C# cost per frame. Qt takes the speed of a wheel flick from the
        // wall time between the wheel events, its animation runs on the frame clock: one event per frame of wall time, like a real wheel.
        long maxBytes = 0, sumBytes = 0;
        double maxMs = 0, sumMs = 0;
        int scrollFrames = 0;
        for (int i = 0; i < 60; i++)
        {
            NativeTest.vlqt_test_send_wheel(w, 200, 200, 0, -360);
            System.Threading.Thread.Sleep(16);
            Frame();
            scrollFrames++;
            maxBytes = Math.Max(maxBytes, frameBytes);
            sumBytes += frameBytes;
            maxMs = Math.Max(maxMs, frameMs);
            sumMs += frameMs;
        }
        Frames(30); // the flick comes to rest
        int afterFirst = rows.Count, topFirst = rows.Max(r => r.Index);
        // Second phase, further down: Qt's pool is filled now, every row that scrolls in reuses a slot.
        for (int i = 0; i < 60; i++)
        {
            NativeTest.vlqt_test_send_wheel(w, 200, 200, 0, -360);
            System.Threading.Thread.Sleep(16);
            Frame();
        }
        Frames(30);
        int top = rows.Max(r => r.Index);
        s.Info($"list-view reuse: {initial} instances at the start, {afterFirst} after scrolling to row {topFirst}, {rows.Count} after row {top}");
        s.Info($"list-view scroll: rows up to {top}, {slotCount} slots, {rows.Count} instances; C# per frame avg {sumBytes / scrollFrames} B "
            + $"max {maxBytes} B, avg {sumMs / scrollFrames:F3} ms max {maxMs:F3} ms");
        s.Perf("list-view scroll bytes/frame", sumBytes / (double)scrollFrames, "B");
        s.Perf("list-view scroll ms/frame", sumMs / scrollFrames);
        s.Check(top > 100, $"the wheel scrolled the list ({top})");
        s.Check(rows.Count == afterFirst && top > topFirst + 100, $"scrolling on reuses the slots ({rows.Count} instances, {afterFirst} after the first phase)");
        s.Check(rows.Count <= 2 * initial, $"Qt's pool stays small ({rows.Count} instances, {initial} at the start)");

        // The rows in view, each with its distance to the row above (px): their Scene Bounds follow the rows, in place in the list.
        string Layout(out float spread, float pitch)
        {
            var ran = rows.Where(r => r.Ran).OrderBy(r => r.Index).ToList();
            var offsets = ran.Select(r => r.Bounds.Y * 100 - r.Index * pitch).ToList();
            spread = offsets.Count > 0 ? offsets.Max() - offsets.Min() : float.NaN;
            return string.Join(" ", ran.Select(r => $"{r.Index}@{r.Bounds.Y * 100:F1}"));
        }

        // Clicks after scrolling, one row height apart: each reaches exactly one instance, the second the row after the first. The
        // flick comes to rest at any offset, so the click goes to the middle of the Button of the row nearest to y (its bounds).
        float clickY = 0;
        int ClickedRow(float y)
        {
            foreach (var r in rows)
                r.Clicks.Clear();
            var nearest = rows.Where(r => r.Ran).OrderBy(r => Math.Abs((r.Bounds.Y + r.Bounds.Height / 2) * 100 - y)).FirstOrDefault();
            clickY = nearest is null ? y : (nearest.Bounds.Y + nearest.Bounds.Height / 2) * 100;
            Click(60, clickY);
            Frames(3);
            var hit = rows.Where(r => r.Clicks.Count > 0).ToList();
            s.Check(hit.Count == 1 && hit[0].Clicks.Count == 1 && hit[0].Clicks[0] == hit[0].Index,
                $"click at {y} -> one instance, with the row it shows ({string.Join("; ", hit.Select(r => r.Index + ":" + string.Join(",", r.Clicks)))})");
            return hit.Count == 1 ? hit[0].Clicks[0] : -1;
        }
        int first = ClickedRow(150);
        float firstY = clickY;
        int second = ClickedRow(150 + RowPx);
        s.Check(first > topFirst && second == first + 1, $"click a row height lower -> next row ({first}, {second})");

        // Scene Bounds after scrolling: every row in view at its place in the list, the clicked one under the click.
        var layout = Layout(out float offsetSpread, RowPx);
        var hitRow = rows.FirstOrDefault(r => r.Ran && r.Index == first);
        s.Check(offsetSpread < 1, $"scene bounds follow the scrolling: rows one row height apart (spread {offsetSpread:F1} px: {layout})");
        s.Check(hitRow is not null && hitRow.Bounds.Y * 100 <= firstY + 1 && (hitRow.Bounds.Y + hitRow.Bounds.Height) * 100 >= firstY - 1,
            $"the clicked row {first} has its scene bounds under the click at {firstY} px ({hitRow?.Bounds})");

        // Inserts and removes in front of the rows in view (SET_MODEL): the same items stay under the same place.
        string shownItem = items[first];
        items = new[] { "New" }.Concat(items).ToSpread();
        Frames(3);
        int afterInsert = ClickedRow(150);
        s.Check(afterInsert == first + 1 && items[afterInsert] == shownItem,
            $"insert at the head keeps the scroll position ({shownItem} at 150 px, now row {afterInsert}: {(afterInsert >= 0 ? items[afterInsert] : "-")})");
        items = items.Skip(2).ToSpread();
        Frames(3);
        int afterRemove = ClickedRow(150);
        s.Check(afterRemove == first - 1 && items[afterRemove] == shownItem,
            $"remove at the head keeps the scroll position ({shownItem} at 150 px, now row {afterRemove}: {(afterRemove >= 0 ? items[afterRemove] : "-")})");
        // A move from the head to behind the rows in view (SET_MODEL MOVE) keeps them in place too.
        items = items.Skip(1).Take(first + 20).Concat(items.Take(1)).Concat(items.Skip(first + 21)).ToSpread();
        Frames(3);
        int afterMove = ClickedRow(150);
        s.Check(afterMove >= 0 && items[afterMove] == shownItem,
            $"a move keeps the scroll position ({shownItem} at 150 px, now row {afterMove}: {(afterMove >= 0 ? items[afterMove] : "-")})");

        items = items.Take(5).ToSpread();
        Frames(5);
        var shown = rows.Where(r => r.Index >= 0).Select(r => r.Index).Distinct().Count();
        s.Check(slotCount >= 5, $"5 items after removing: slots remain ({slotCount})");
        s.Check(rows.All(r => r.Index < ItemCount), $"no row beyond the items ({shown} rows shown)");

        // Row Height 0: each row reaches down to the bottom of its content (the Button: 5 px margin + 30 px), one frame late.
        rowHeight = 0;
        Frames(6);
        layout = Layout(out offsetSpread, 35);
        int ranRows = rows.Count(r => r.Ran);
        s.Check(ranRows == 5 && offsetSpread < 1, $"row height 0: rows 35 px apart ({ranRows} rows, spread {offsetSpread:F1} px: {layout})");

        list.Dispose();
        cmd.Clear();
        rec.Update(null, SpaceMapping.Default);
        if (cmd.Length > 0)
            s.Check(Native.Apply(w, cmd.EndFrame()) == 0, "clear");
        Native.vlqt_scene_destroy(w);
        s.Pump(1);
    }
}
