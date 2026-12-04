using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Qt.Elements;
using VL.Qt.Interop;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt;
using VL.Qt.Wire;

// ListView region (docs/design/item-views.md) end to end: ListViewNode<string> with C# delegate instances in place of patched
// ones → Reconciler → real QtNative → poll → FeedbackRouter. 10 000 items; checks that only the rows in view get a slot and a
// delegate instance, that scrolling reuses the slots (no new instances), that a click on a row reaches the instance that shows that
// row, that the Scene Bounds of the rows follow the scrolling, that inserts and removes (SET_MODEL) keep the scroll position, that
// Row Height 0 makes each row as high as its content, and measures the C# allocation and time per frame while scrolling.
[TestFixture, NonParallelizable]
public static class ListViewTest
{
    /// <summary>ListView: virtualised rows, reuse while scrolling, click per row, bounds, edits, row height 0, cost per frame.</summary>
    [Test, Category("list-view")]
    public static void ListView() => Scenario.Run(Run);

    private const int ItemCount = 10_000;
    private const float RowPx = 40, ViewPx = 400;

    /// <summary>Stands in for the patched region: one Button per row, its own node (feedback slot) per instance.</summary>
    private sealed class Row : IListViewDelegate<string>, IDisposable
    {
        public readonly ButtonNode Button = new(UnexpectedMessages.Store());
        public int Index = -1;
        public readonly List<int> Clicks = new();
        public RectangleF Bounds;
        public bool Ran; // ran in the last frame: its slot shows a row

        public IElement? Update(string item, int index)
        {
            Index = index;
            Ran = true;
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

        void Frame()
        {
            // Measured: the node with its delegate instances and the reconciler, the C# part of a frame.
            foreach (var r in rows)
                r.Ran = false;
            var t0 = Stopwatch.GetTimestamp();
            long b0 = GC.GetAllocatedBytesForCurrentThread();
            var e = list.Update(items, new Vector2(ViewPx / 100, ViewPx / 100), Matrix.Identity, RectangleAnchor.TopLeft, rowHeight, 1, false,
                null, null, out slotCount, out _, out _);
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

        // Scroll down with the wheel: the slots are reused, no new instance; C# cost per frame.
        long maxBytes = 0, sumBytes = 0;
        double maxMs = 0, sumMs = 0;
        int scrollFrames = 0;
        for (int i = 0; i < 60; i++)
        {
            NativeTest.vlqt_test_send_wheel(w, 200, 200, 0, -360);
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

        // Clicks after scrolling, one row height apart: each reaches exactly one instance, the second the row after the first.
        int ClickedRow(float y)
        {
            foreach (var r in rows)
                r.Clicks.Clear();
            Click(60, y);
            Frames(3);
            var hit = rows.Where(r => r.Clicks.Count > 0).ToList();
            s.Check(hit.Count == 1 && hit[0].Clicks.Count == 1 && hit[0].Clicks[0] == hit[0].Index,
                $"click at {y} -> one instance, with the row it shows ({string.Join("; ", hit.Select(r => r.Index + ":" + string.Join(",", r.Clicks)))})");
            return hit.Count == 1 ? hit[0].Clicks[0] : -1;
        }
        int first = ClickedRow(150), second = ClickedRow(150 + RowPx);
        s.Check(first > topFirst && second == first + 1, $"click a row height lower -> next row ({first}, {second})");

        // Scene Bounds after scrolling: every row in view at its place in the list, the clicked one under the click.
        var layout = Layout(out float offsetSpread, RowPx);
        var hitRow = rows.FirstOrDefault(r => r.Ran && r.Index == first);
        s.Check(offsetSpread < 1, $"scene bounds follow the scrolling: rows one row height apart (spread {offsetSpread:F1} px: {layout})");
        s.Check(hitRow is not null && hitRow.Bounds.Y * 100 <= 151 && (hitRow.Bounds.Y + hitRow.Bounds.Height) * 100 >= 149,
            $"the clicked row {first} has its scene bounds under the click at 150 px ({hitRow?.Bounds})");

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
