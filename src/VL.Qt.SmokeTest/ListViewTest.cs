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

// ListView region (spike, docs/design/item-views.md) end to end: ListViewNode<string> with C# delegate instances in place
// of patched ones → Reconciler → real QtNative → poll → FeedbackRouter. 10 000 items; checks that only the rows in view get a slot
// and a delegate instance, that scrolling reuses the slots (no new instances), that a click on a row reaches the instance that shows
// that row, inserts and removes, and measures the C# allocation and time per frame while scrolling.
[TestFixture, NonParallelizable]
public static class ListViewTest
{
    /// <summary>ListView: virtualised rows, reuse while scrolling, click per row, inserts and removes, cost per frame.</summary>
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

        public IElement? Update(string item, int index)
        {
            Index = index;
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

        void Frame()
        {
            // Measured: the node with its delegate instances and the reconciler, the C# part of a frame.
            var t0 = Stopwatch.GetTimestamp();
            long b0 = GC.GetAllocatedBytesForCurrentThread();
            var e = list.Update(items, new Vector2(ViewPx / 100, ViewPx / 100), Matrix.Identity, RectangleAnchor.TopLeft, RowPx / 100, 1, false,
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

        // Clicks after scrolling, one row height apart: each reaches exactly one instance, the second the row after the first.
        // (Scene Bounds of the row contents do not follow the scrolling, see the design note: no pixel ground truth here.)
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

        // Inserts and removes: model edits, no error, the slots follow.
        items = new[] { "New" }.Concat(items).ToSpread();
        Frames(3);
        items = items.Skip(2).ToSpread();
        Frames(3);
        items = items.Take(5).ToSpread();
        Frames(5);
        var shown = rows.Where(r => r.Index >= 0).Select(r => r.Index).Distinct().Count();
        s.Check(slotCount >= 5, $"5 items after removing: slots remain ({slotCount})");
        s.Check(rows.All(r => r.Index < ItemCount), $"no row beyond the items ({shown} rows shown)");

        list.Dispose();
        cmd.Clear();
        rec.Update(null, SpaceMapping.Default);
        if (cmd.Length > 0)
            s.Check(Native.Apply(w, cmd.EndFrame()) == 0, "clear");
        Native.vlqt_scene_destroy(w);
        s.Pump(1);
    }
}
