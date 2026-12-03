using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using VL.Qt;
using VL.Qt.Interop;
using VL.Qt.Wire;
using static Pixels;
using Rec = WidgetRec;
using Rig = WidgetRig;

// ComboBox, Tumbler, Dial, RangeSlider and TextArea: raw protocol against QtNative with the base style, like ValueInputsTest.
// What the elements do in Qt itself, not only that they exist: ITEMS (also sent again from a reused command buffer) and the
// index as VALUE, an index of -1 or outside the items shows nothing, EVENT_VALUE only after user input (never for SET), the
// Tumbler wrap and visible item count set explicitly (Qt's defaults depend on the number of items), the RangeSlider pair as vec2
// (a pair with first > second is ordered by QtNative, Qt would collapse it), Dial wrap and input mode, the TextArea committing on
// focus loss only, wrapping and scrolling. Input comes from the TEST exports (mouse, wheel, keys); animations run per frame
// (1/60 s) in the pump, not per wall time. Grabs go to build/smoke/.
[TestFixture, NonParallelizable]
public static class InputWidgetsTest
{
    /// <summary>ComboBox: ITEMS and index, -1 and out of range, popup and keys as user input.</summary>
    [Test, Category("combo-box")]
    public static void ComboBox() => Scenario.Run(RunComboBox);

    /// <summary>Tumbler: wrap and visible item count set explicitly, keys, wheel and drag as user input.</summary>
    [Test, Category("tumbler")]
    public static void Tumbler() => Scenario.Run(RunTumbler);

    /// <summary>Dial: press on the ring, step snapping, keys, wheel, wrap and the input modes.</summary>
    [Test, Category("dial")]
    public static void Dial() => Scenario.Run(RunDial);

    /// <summary>RangeSlider: vec2 value, ordering of first above second, drag of both handles, steps, vertical.</summary>
    [Test, Category("range-slider")]
    public static void RangeSlider() => Scenario.Run(RunRangeSlider);

    /// <summary>TextArea: multi-line text, committed on focus loss only, wrap, scrolling, read-only.</summary>
    [Test, Category("text-area")]
    public static void TextArea() => Scenario.Run(RunTextArea);

    /// <summary>PageIndicator: count and current dot, a tap on a dot only while INTERACTIVE, no echo of SET.</summary>
    [Test, Category("page-indicator")]
    public static void PageIndicator() => Scenario.Run(RunPageIndicator);

    private const int KeyTab = 0x01000001;
    private const int KeyReturn = 0x01000004;
    private const int KeyEnd = 0x01000011;
    private const int KeyLeft = 0x01000012;
    private const int KeyUp = 0x01000013;
    private const int KeyRight = 0x01000014;
    private const int KeyDown = 0x01000015;
    private const int ControlModifier = 0x04000000;

    private static List<Rec> Values(List<Rec> recs, uint handle) => recs.FindAll(r => r.Event == Protocol.EventId.Value && r.Handle == handle);

    private static string S(List<Rec> recs) => string.Join("; ", recs.ConvertAll(r => r.Describe()));

    /// <summary>The size the element reports after two pumps (the last EVENT_MEASURED, also from before).</summary>
    private static (float W, float H)? Size(Rig r, uint handle)
    {
        r.Frame(2);
        return r.Measured(handle);
    }

    /// <summary>True if a pixel of the area is brighter than <paramref name="minR"/> (the text colour is 0xE0, the frame 0x38).</summary>
    private static bool HasText(Bitmap a, int x0, int y0, int x1, int y1, int minR = 0x90)
    {
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
                if (Px(a, x, y).R > minR)
                    return true;
        return false;
    }

    /// <summary>Number of text lines in the area: groups of pixel rows with text, separated by rows without.</summary>
    private static int Lines(Bitmap a, int x0, int y0, int x1, int y1, int minR = 0x90)
    {
        int lines = 0;
        bool inside = false;
        for (int y = y0; y < y1; y++)
        {
            bool row = HasText(a, x0, y, x1, y + 1, minR);
            if (row && !inside)
                lines++;
            inside = row;
        }
        return lines;
    }

    // --- ComboBox ---

    private static void RunComboBox(Scenario s)
    {
        const uint C = 1, M = 2, H = 81, HM = 82;
        var r = new Rig(s, "VL.Qt combo box test");
        // C: fixed 200 x 40; M: AUTO_SIZE, its width follows the widest item.
        r.Widget(C, Protocol.ElementType.ComboBox, H, 100, 100, 200, 40, null, 0);
        r.Cmd.SetStringList(C, Protocol.PropertyId.Items, new[] { "Alpha", "Beta", "Gamma" });
        r.Cmd.SetI32(C, Protocol.PropertyId.Value, 1);
        r.Cmd.Create(M, Protocol.ElementType.ComboBox);
        VL.Qt.Styles.BaseStyle.Write(r.Cmd, M);
        r.Cmd.SetPlace(M, 400, 100, 0, 0);
        r.Cmd.SetStringList(M, Protocol.PropertyId.Items, new[] { "a", "bb" });
        r.Cmd.SetI32(M, Protocol.PropertyId.Value, 0);
        r.Cmd.Reparent(M, 0, 1);
        r.Cmd.Bind(M, HM);
        r.Apply("combo create");
        r.Away();
        var recs = r.Frame(2);
        s.Check(Values(recs, H).Count == 0 && Values(recs, HM).Count == 0, $"SET ITEMS and VALUE give no EVENT_VALUE ({S(recs)})");

        // The current entry is drawn, an index of -1 or beyond the items shows nothing.
        const int tx0 = 108, ty0 = 106, tx1 = 250, ty1 = 134;
        void Shows(bool expected, string what)
        {
            using var a = s.Grab(r.W, "combo-box.png");
            s.Check(HasText(a, tx0, ty0, tx1, ty1) == expected, $"{what} -> text {(expected ? "drawn" : "empty")}");
        }
        Shows(true, "VALUE 1");
        r.Cmd.SetI32(C, Protocol.PropertyId.Value, -1);
        r.Apply("combo -1");
        r.Frame(2);
        Shows(false, "VALUE -1");
        r.Cmd.SetI32(C, Protocol.PropertyId.Value, 0);
        r.Apply("combo 0");
        r.Frame(2);
        Shows(true, "VALUE 0 after -1");
        r.Cmd.SetI32(C, Protocol.PropertyId.Value, 7);
        r.Apply("combo 7");
        recs = r.Frame(2);
        Shows(false, "VALUE 7 (3 items)");
        s.Check(Values(recs, H).Count == 0, $"VALUE out of range gives no EVENT_VALUE ({S(recs)})");
        r.Cmd.SetI32(C, Protocol.PropertyId.Value, 2);
        r.Apply("combo 2");
        r.Frame(2);
        Shows(true, "VALUE 2 after an out of range index");

        // AUTO_SIZE follows the widest item. ITEMS again: from a command buffer reused after a long list (dirty bytes).
        var sizeA = Size(r, HM);
        s.Check(sizeA is { } && sizeA.Value.W >= 24 && sizeA.Value.H >= 24, $"AUTO_SIZE measured ({sizeA})");
        var wide = new string[40];
        for (int i = 0; i < wide.Length; i++)
            wide[i] = "a very wide entry of the combo box " + i + new string('w', 30);
        r.Cmd.SetStringList(M, Protocol.PropertyId.Items, wide);
        r.Apply("combo long list");
        var sizeWide = Size(r, HM);
        s.Check(sizeWide is { } && sizeA is { } && sizeWide.Value.W > sizeA.Value.W + 100, $"long entries widen the box ({sizeA} -> {sizeWide})");
        r.DirtyBuffer();
        r.Cmd.SetStringList(M, Protocol.PropertyId.Items, new[] { "a", "bb" });
        r.Apply("combo short list again");
        var sizeB = Size(r, HM);
        s.Check(sizeB is { } && sizeA is { } && Math.Abs(sizeB.Value.W - sizeA.Value.W) < 0.5f, $"the same ITEMS again measure the same ({sizeA} -> {sizeB})");
        r.Cmd.SetStringList(M, Protocol.PropertyId.Items, ReadOnlySpan<string>.Empty);
        r.Apply("combo empty list");
        var sizeEmpty = Size(r, HM);
        s.Check(sizeEmpty is { } && sizeA is { } && sizeEmpty.Value.W <= sizeA.Value.W, $"empty ITEMS ({sizeEmpty})");

        // ITEMS resets Qt's index: the host sends VALUE after ITEMS. Both in one frame show the entry.
        r.DirtyBuffer();
        r.Cmd.SetStringList(C, Protocol.PropertyId.Items, new[] { "Delta", "Epsilon" });
        r.Cmd.SetI32(C, Protocol.PropertyId.Value, 1);
        r.Apply("combo new items + value");
        recs = r.Frame(2);
        Shows(true, "ITEMS + VALUE 1 in one frame");
        s.Check(Values(recs, H).Count == 0, $"ITEMS + VALUE give no EVENT_VALUE ({S(recs)})");
        r.Cmd.SetStringList(C, Protocol.PropertyId.Items, new[] { "Alpha", "Beta", "Gamma" });
        r.Cmd.SetI32(C, Protocol.PropertyId.Value, 0);
        r.Apply("combo items again");
        r.Frame(2);

        // User input: the popup. A click opens it below the box, a click on an entry chooses it (EVENT_VALUE i32 index).
        var rowH = sizeA!.Value.H;
        r.Click(200, 120);
        r.Frame(8);
        using (var a = s.Grab(r.W, "combo-box-popup.png"))
            s.Check(HasText(a, tx0, 145, tx1, 145 + (int)(3 * rowH) - 4), "popup open: the entries are drawn below the box");
        float entry2 = 140 + rowH * 2.5f;
        r.Click(200, entry2);
        recs = r.Frame(8);
        var v = Values(recs, H);
        s.Check(v.Count == 1 && v[0].ValueType == Protocol.ValueType.I32 && v[0].I32 == 2, $"popup entry 3 -> EVENT_VALUE i32 2 ({S(recs)})");
        Shows(true, "chosen entry shown");

        // Choosing the current entry again is a choice too (activated).
        r.Click(200, 120);
        r.Frame(8);
        r.Click(200, entry2);
        recs = r.Frame(8);
        v = Values(recs, H);
        s.Check(v.Count == 1 && v[0].I32 == 2, $"popup, the current entry again -> EVENT_VALUE i32 2 ({S(recs)})");

        // Keys on the closed box: Up/Down step the index and report it, at the ends nothing.
        r.Key(KeyUp);
        v = Values(r.Frame(2), H);
        s.Check(v.Count == 1 && v[0].I32 == 1, $"Up -> EVENT_VALUE i32 1 ({S(v)})");
        r.Key(KeyUp);
        v = Values(r.Frame(2), H);
        s.Check(v.Count == 1 && v[0].I32 == 0, $"Up -> EVENT_VALUE i32 0 ({S(v)})");
        r.Key(KeyUp);
        v = Values(r.Frame(2), H);
        s.Check(v.Count == 0, $"Up at the first entry -> nothing ({S(v)})");
        r.Key(KeyDown);
        v = Values(r.Frame(2), H);
        s.Check(v.Count == 1 && v[0].I32 == 1, $"Down -> EVENT_VALUE i32 1 ({S(v)})");

        // SET VALUE after user input: no echo.
        r.Cmd.SetI32(C, Protocol.PropertyId.Value, 2);
        r.Apply("combo set 2");
        s.Check(Values(r.Frame(2), H).Count == 0, "SET VALUE -> no EVENT_VALUE");

        // Disabled: no popup.
        r.Cmd.SetBool(C, Protocol.PropertyId.Enabled, false);
        r.Apply("combo disabled");
        r.Click(200, 120);
        r.Frame(8);
        using (var a = s.Grab(r.W, "combo-box-disabled.png"))
            s.Check(IsBg(Px(a, 200, 145 + (int)(rowH * 0.5f))), "disabled: no popup");

        r.Cmd.Destroy(C);
        r.Cmd.Destroy(M);
        r.Apply("combo destroy");
        r.Finish();
    }

    // --- Tumbler ---

    private static void RunTumbler(Scenario s)
    {
        const uint T = 1, M = 2, H = 91, HM = 92;
        var r = new Rig(s, "VL.Qt tumbler test");
        // T: fixed 120 x 200, five rows of 38.4; M: AUTO_SIZE, to measure the visible item count.
        r.Widget(T, Protocol.ElementType.Tumbler, H, 100, 100, 120, 200, null, 0);
        r.Cmd.SetStringList(T, Protocol.PropertyId.Items, new[] { "A", "B", "C" });
        r.Cmd.SetI32(T, Protocol.PropertyId.Value, 0);
        r.Cmd.Create(M, Protocol.ElementType.Tumbler);
        VL.Qt.Styles.BaseStyle.Write(r.Cmd, M);
        r.Cmd.SetPlace(M, 400, 100, 0, 0);
        r.Cmd.SetStringList(M, Protocol.PropertyId.Items, new[] { "A", "B", "C" });
        r.Cmd.Reparent(M, 0, 1);
        r.Cmd.Bind(M, HM);
        r.Apply("tumbler create");
        r.Away();
        var recs = r.Frame(2);
        s.Check(Values(recs, H).Count == 0, $"SET ITEMS and VALUE give no EVENT_VALUE ({S(recs)})");

        // Visible Item Count: the element sets it (5), Qt's own default is 3; the AUTO_SIZE height grows by one row per item.
        var h5 = Size(r, HM);
        var heights = new List<float>();
        foreach (var count in new[] { 3, 7, 1 })
        {
            r.Cmd.SetI32(M, Protocol.PropertyId.VisibleItemCount, count);
            r.Apply($"tumbler visible {count}");
            heights.Add(Size(r, HM)?.H ?? -1);
        }
        s.Check(h5 is { } && heights.All(h => h > 0), $"visible item counts measured ({h5}, {string.Join(", ", heights)})");
        if (h5 is { } five && heights.All(h => h > 0))
        {
            float row = (heights[1] - heights[0]) / 4;
            s.Check(row >= 10, $"row height from 3 and 7 rows ({row})");
            s.Check(Math.Abs(five.H - heights[0] - 2 * row) < 0.5f, $"the default is 5 rows, not Qt's 3 ({heights[0]}, {five.H}, {heights[1]})");
            s.Check(Math.Abs(heights[1] - five.H - 2 * row) < 0.5f, $"rows are linear in the count ({five.H}, {heights[1]})");
            s.Check(Math.Abs(five.H - heights[2] - 4 * row) < 0.5f, $"1 row ({five.H}, {heights[2]})");
        }
        // A count below 1 is refused by QtNative; the element goes on.
        r.Cmd.SetI32(M, Protocol.PropertyId.VisibleItemCount, 0);
        var rc = Native.Apply(r.W, r.Cmd.EndFrame());
        s.Check(rc != 0, $"VISIBLE_ITEM_COUNT 0 is rejected ({rc})");
        r.Cmd.Clear();

        // Wrap set explicitly: with 3 items and 5 rows Qt's own default would not wrap. Keys need the focus (Tab).
        r.Key(KeyTab);
        r.Frame(2);
        r.Key(KeyUp);
        var v = Values(r.Frame(2), H);
        s.Check(v.Count == 1 && v[0].ValueType == Protocol.ValueType.I32 && v[0].I32 == 2, $"WRAP on (3 items, 5 rows): Up at 0 -> EVENT_VALUE i32 2 ({S(v)})");
        r.Key(KeyDown);
        v = Values(r.Frame(2), H);
        s.Check(v.Count == 1 && v[0].I32 == 0, $"Down at the last item -> 0 ({S(v)})");
        r.Key(KeyDown);
        v = Values(r.Frame(2), H);
        s.Check(v.Count == 1 && v[0].I32 == 1, $"Down -> 1 ({S(v)})");

        r.Cmd.SetBool(T, Protocol.PropertyId.Wrap, false);
        r.Cmd.SetI32(T, Protocol.PropertyId.Value, 0);
        r.Apply("tumbler wrap off");
        s.Check(Values(r.Frame(2), H).Count == 0, "SET WRAP and VALUE -> no EVENT_VALUE");
        r.Key(KeyUp);
        v = Values(r.Frame(2), H);
        s.Check(v.Count == 0, $"WRAP off: Up at the first item -> nothing ({S(v)})");
        r.Key(KeyDown);
        v = Values(r.Frame(2), H);
        s.Check(v.Count == 1 && v[0].I32 == 1, $"WRAP off: Down -> 1 ({S(v)})");
        r.Key(KeyDown);
        r.Frame(2);
        r.Key(KeyDown);
        v = Values(r.Frame(2), H);
        s.Check(v.Count == 0, $"WRAP off: Down at the last item -> nothing ({S(v)})");
        r.Cmd.SetBool(T, Protocol.PropertyId.Wrap, true);
        r.Apply("tumbler wrap on");
        r.Key(KeyDown);
        v = Values(r.Frame(2), H);
        s.Check(v.Count == 1 && v[0].I32 == 0, $"WRAP on again: Down at the last item -> 0 ({S(v)})");

        // The mouse wheel: one notch = one row (up = previous).
        r.Wheel(160, 200, 120);
        v = Values(r.Frame(2), H);
        s.Check(v.Count == 1 && v[0].I32 == 2, $"wheel up at 0 (WRAP on) -> 2 ({S(v)})");
        r.Wheel(160, 200, -120);
        v = Values(r.Frame(2), H);
        s.Check(v.Count == 1 && v[0].I32 == 0, $"wheel down -> 0 ({S(v)})");

        // ITEMS again from a dirty buffer: more items, the index is sent again; the new rows are reachable.
        var items = new string[12];
        for (int i = 0; i < items.Length; i++)
            items[i] = "Item " + i + new string('x', i);
        r.DirtyBuffer();
        r.Cmd.SetStringList(T, Protocol.PropertyId.Items, items);
        r.Cmd.SetI32(T, Protocol.PropertyId.Value, 5);
        r.Apply("tumbler 12 items");
        s.Check(Values(r.Frame(3), H).Count == 0, "SET ITEMS + VALUE -> no EVENT_VALUE");
        r.Wheel(160, 200, -120);
        v = Values(r.Frame(2), H);
        s.Check(v.Count == 1 && v[0].I32 == 6, $"VALUE 5 after the new ITEMS, wheel down -> 6 ({S(v)})");
        r.DirtyBuffer();
        r.Cmd.SetStringList(T, Protocol.PropertyId.Items, new[] { "A", "B", "C" });
        r.Cmd.SetI32(T, Protocol.PropertyId.Value, 2);
        r.Apply("tumbler 3 items again");
        r.Frame(3);
        r.Wheel(160, 200, -120);
        v = Values(r.Frame(2), H);
        s.Check(v.Count == 1 && v[0].I32 == 0, $"3 items again: VALUE 2, wheel down wraps to 0 ({S(v)})");

        // The mouse drag moves the wheel: user events while it moves, the last one is the settled index.
        r.Cmd.SetStringList(T, Protocol.PropertyId.Items, items);
        r.Cmd.SetBool(T, Protocol.PropertyId.Wrap, false);
        r.Cmd.SetI32(T, Protocol.PropertyId.Value, 2);
        r.Apply("tumbler drag setup");
        r.Frame(3);
        r.Mouse(TestProtocol.Mouse.Move, 160, 200);
        r.Mouse(TestProtocol.Mouse.Press, 160, 200);
        var seen = new List<Rec>();
        for (int i = 1; i <= 12; i++)
        {
            r.Mouse(TestProtocol.Mouse.Move, 160, 200 - i * 10);
            seen.AddRange(Values(r.Frame(), H));
        }
        r.Mouse(TestProtocol.Mouse.Release, 160, 80);
        for (int i = 0; i < 120; i++)
            seen.AddRange(Values(r.Frame(), H));
        s.Check(seen.Count > 0 && seen[^1].I32 > 2, $"drag up -> EVENT_VALUE with a larger index ({S(seen)})");
        bool up = true;
        for (int i = 1; i < seen.Count; i++)
            up &= seen[i].I32 >= seen[i - 1].I32;
        s.Check(up, "drag up: the index only grows");
        s.Check(Values(r.Frame(30), H).Count == 0, $"the wheel has settled at {(seen.Count > 0 ? seen[^1].I32 : -1)}: no further events");

        r.Cmd.SetBool(T, Protocol.PropertyId.Enabled, false);
        r.Apply("tumbler disabled");
        r.Wheel(160, 200, 120);
        s.Check(Values(r.Frame(3), H).Count == 0, "disabled: the wheel does nothing");

        r.Cmd.Destroy(T);
        r.Cmd.Destroy(M);
        r.Apply("tumbler destroy");
        r.Finish();
    }

    // --- Dial ---

    private static void RunDial(Scenario s)
    {
        const uint D = 1, H = 101;
        var r = new Rig(s, "VL.Qt dial test");
        // 200 x 200 at (100, 100): centre (200, 200). Angle 0 = up, clockwise, the ring spans -140 .. 140 degrees.
        r.Widget(D, Protocol.ElementType.Dial, H, 100, 100, 200, 200, null, 0);
        r.Cmd.SetF32(D, Protocol.PropertyId.Minimum, 0);
        r.Cmd.SetF32(D, Protocol.PropertyId.Maximum, 100);
        r.Cmd.SetF32(D, Protocol.PropertyId.Step, 0);
        r.Cmd.SetF32(D, Protocol.PropertyId.Value, 25);
        r.Apply("dial create");
        r.Away();
        var recs = r.Frame(2);
        s.Check(Values(recs, H).Count == 0, $"SET value, bounds and step give no EVENT_VALUE ({S(recs)})");

        static (float X, float Y) OnRing(float angle)
        {
            double a = angle * Math.PI / 180;
            return (200 + 70 * (float)Math.Sin(a), 200 - 70 * (float)Math.Cos(a));
        }
        static float ValueAt(float angle) => (angle + 140) / 280 * 100;

        // Press at the first point, move through the others, release at the last: the events of every frame.
        List<Rec> Drag(IReadOnlyList<(float X, float Y)> points, string what)
        {
            var all = new List<Rec>();
            r.Mouse(TestProtocol.Mouse.Move, points[0].X, points[0].Y);
            r.Mouse(TestProtocol.Mouse.Press, points[0].X, points[0].Y);
            all.AddRange(Values(r.Frame(), H));
            for (int i = 1; i < points.Count; i++)
            {
                r.Mouse(TestProtocol.Mouse.Move, points[i].X, points[i].Y);
                all.AddRange(Values(r.Frame(), H));
            }
            r.Mouse(TestProtocol.Mouse.Release, points[^1].X, points[^1].Y);
            all.AddRange(Values(r.Frame(), H));
            s.Info($"{what}: {S(all)}");
            return all;
        }
        List<Rec> DragRing(float[] angles, string what) => Drag(angles.Select(a => OnRing(a)).ToList(), what);

        // Circular input mode (default): the value follows the angle of the pointer on the ring, from the press on. The press
        // sits near the current value (25 is at -70 degrees).
        var ev = DragRing(new float[] { -70, -60, -50 }, "drag on the ring");
        s.Check(ev.Count > 0 && ev[^1].ValueType == Protocol.ValueType.F32 && Math.Abs(ev[^1].F32 - ValueAt(-50)) < 1,
            $"drag on the ring to -50 degrees -> EVENT_VALUE f32 ~{ValueAt(-50):F1} ({S(ev)})");
        s.Check(ev.TrueForAll(e => e.F32 >= 24), $"the value rises with the angle ({S(ev)})");

        // STEP snaps a drag to from + k * step (SnapAlways).
        r.Cmd.SetF32(D, Protocol.PropertyId.Step, 10);
        r.Cmd.SetF32(D, Protocol.PropertyId.Value, 70);
        r.Apply("dial step 10");
        s.Check(Values(r.Frame(2), H).Count == 0, "SET STEP and VALUE -> no EVENT_VALUE");
        ev = DragRing(new float[] { 60, 70, 81 }, "step 10");
        s.Check(ev.Count > 0 && ev.TrueForAll(e => Math.Abs(e.F32 / 10 - Math.Round(e.F32 / 10)) < 0.001f) && Math.Abs(ev[^1].F32 - 80) < 0.001f,
            $"step 10: the value lands on multiples of 10, 78.9 snaps to 80 ({S(ev)})");

        // Keys step by STEP and report; the dial needs the focus (Tab). SET VALUE does not report.
        r.Cmd.SetF32(D, Protocol.PropertyId.Value, 50);
        r.Apply("dial value 50");
        s.Check(Values(r.Frame(2), H).Count == 0, "SET VALUE 50 -> no EVENT_VALUE");
        r.Key(KeyTab);
        r.Frame(2);
        r.Key(KeyRight);
        var v = Values(r.Frame(2), H);
        s.Check(v.Count == 1 && Math.Abs(v[0].F32 - 60) < 0.001f, $"Right key, step 10 -> EVENT_VALUE 60 ({S(v)})");
        r.Key(KeyLeft);
        r.Key(KeyLeft);
        v = Values(r.Frame(2), H);
        s.Check(v.Count == 1 && Math.Abs(v[0].F32 - 40) < 0.001f, $"two Left keys in one frame -> one EVENT_VALUE with the last value 40 ({S(v)})");

        // The wheel moves the knob (wheelEnabled); Qt's Dial does not emit `moved` for it.
        using (var before = s.Grab(r.W, "dial-before-wheel.png"))
        {
            r.Wheel(200, 200, 120);
            v = Values(r.Frame(3), H);
            using var after = s.Grab(r.W, "dial-after-wheel.png");
            s.Check(!SameImage(before, after), "wheel up over the dial moves the knob");
            s.Check(v.Count == 1 && Math.Abs(v[0].F32 - 50) < 0.001f, $"wheel up -> one EVENT_VALUE, one step, 50 ({S(v)})");
        }

        // WRAP: a drag across the gap at the bottom. Without wrap the value stays at the end it left, with wrap it jumps over.
        r.Cmd.SetF32(D, Protocol.PropertyId.Step, 0);
        r.Cmd.SetF32(D, Protocol.PropertyId.Value, 50);
        r.Apply("dial step 0");
        r.Frame(2);
        var around = new float[] { 100, 130, 160, 180, 200, 220, 235 }; // the press at 100 degrees is the value 85.7
        ev = DragRing(around, "across the gap, no wrap");
        s.Check(ev.Count > 0 && ev[^1].F32 > 90, $"WRAP off: the value stays at the maximum end ({S(ev)})");
        r.Cmd.SetBool(D, Protocol.PropertyId.Wrap, true);
        r.Cmd.SetF32(D, Protocol.PropertyId.Value, 50);
        r.Apply("dial wrap on");
        s.Check(Values(r.Frame(2), H).Count == 0, "SET WRAP -> no EVENT_VALUE");
        ev = DragRing(around, "across the gap, wrap");
        s.Check(ev.Count > 0 && ev[^1].F32 < 15, $"WRAP on: the value wraps past the maximum to the minimum side ({S(ev)})");

        // Input modes: horizontal and vertical drags change the value by the movement, not by the angle.
        r.Cmd.SetBool(D, Protocol.PropertyId.Wrap, false);
        r.Cmd.SetI32(D, Protocol.PropertyId.InputMode, 1);
        r.Cmd.SetF32(D, Protocol.PropertyId.Value, 50);
        r.Apply("dial horizontal");
        r.Frame(2);
        var right = Enumerable.Range(0, 7).Select(i => (200f + i * 10, 200f)).ToList();
        ev = Drag(right, "horizontal mode, right");
        s.Check(ev.Count > 0 && ev[^1].F32 > 50, $"horizontal mode: dragging right raises the value ({S(ev)})");
        r.Cmd.SetF32(D, Protocol.PropertyId.Value, 50);
        r.Apply("dial horizontal again");
        r.Frame(2);
        ev = Drag(Enumerable.Range(0, 7).Select(i => (200f, 200f - i * 10)).ToList(), "horizontal mode, up");
        s.Check(ev.Count == 0 || ev.TrueForAll(e => Math.Abs(e.F32 - 50) < 0.001f), $"horizontal mode: a vertical drag does not move the dial ({S(ev)})");
        r.Cmd.SetI32(D, Protocol.PropertyId.InputMode, 2);
        r.Cmd.SetF32(D, Protocol.PropertyId.Value, 50);
        r.Apply("dial vertical");
        r.Frame(2);
        var upward = Enumerable.Range(0, 7).Select(i => (200f, 200f - i * 10)).ToList();
        ev = Drag(upward, "vertical mode, up");
        s.Check(ev.Count > 0 && ev[^1].F32 > 50, $"vertical mode: dragging up raises the value ({S(ev)})");

        // An unknown input mode is rejected.
        r.Cmd.SetI32(D, Protocol.PropertyId.InputMode, 7);
        var rc = Native.Apply(r.W, r.Cmd.EndFrame());
        s.Check(rc != 0, $"INPUT_MODE 7 is rejected ({rc})");
        r.Cmd.Clear();

        r.Cmd.SetBool(D, Protocol.PropertyId.Enabled, false);
        r.Apply("dial disabled");
        r.Key(KeyRight);
        r.Wheel(200, 200, 120);
        s.Check(Values(r.Frame(3), H).Count == 0, "disabled: keys and wheel do nothing");

        r.Cmd.Destroy(D);
        r.Apply("dial destroy");
        r.Finish();
    }

    // --- RangeSlider ---

    private static void RunRangeSlider(Scenario s)
    {
        const uint R = 1, V = 2, H = 111, HV = 112;
        var r = new Rig(s, "VL.Qt range slider test");
        // Horizontal 300 x 40 at (100, 100): padding 8 / 4, handles of 14: the handle centre of position p is at
        // 115 + p * 270 (x) and 120 (y).
        r.Widget(R, Protocol.ElementType.RangeSlider, H, 100, 100, 300, 40, null, 0);
        r.Cmd.SetF32(R, Protocol.PropertyId.Minimum, 0);
        r.Cmd.SetF32(R, Protocol.PropertyId.Maximum, 100);
        r.Cmd.SetF32(R, Protocol.PropertyId.Step, 0);
        r.Cmd.SetVec2(R, Protocol.PropertyId.Value, 20, 80);
        // Vertical 40 x 300 at (500, 100): the low handle is at the bottom, centre y = 100 + 4 + 7 + (1 - p) * 278.
        r.Widget(V, Protocol.ElementType.RangeSlider, HV, 500, 100, 40, 300, null, 1);
        r.Cmd.SetI32(V, Protocol.PropertyId.Orientation, 2);
        r.Cmd.SetF32(V, Protocol.PropertyId.Minimum, 0);
        r.Cmd.SetF32(V, Protocol.PropertyId.Maximum, 100);
        r.Cmd.SetVec2(V, Protocol.PropertyId.Value, 20, 80);
        r.Apply("range create");
        r.Away();
        var recs = r.Frame(2);
        s.Check(Values(recs, H).Count == 0 && Values(recs, HV).Count == 0, $"SET VALUE (vec2) gives no EVENT_VALUE ({S(recs)})");

        static float X(float p) => 115 + p / 100 * 270;
        static float Y(float p) => 111 + (1 - p / 100) * 278;

        // Drag a handle: the events carry the pair (first, second) as vec2 of f32; the other handle is untouched.
        List<Rec> DragX(float from, float to, string what)
        {
            var all = new List<Rec>();
            r.Mouse(TestProtocol.Mouse.Move, from, 120);
            r.Mouse(TestProtocol.Mouse.Press, from, 120);
            const int steps = 8;
            for (int i = 1; i <= steps; i++)
            {
                r.Mouse(TestProtocol.Mouse.Move, from + (to - from) * i / steps, 120);
                all.AddRange(Values(r.Frame(), H));
            }
            r.Mouse(TestProtocol.Mouse.Release, to, 120);
            all.AddRange(Values(r.Frame(), H));
            s.Info($"{what}: {S(all)}");
            return all;
        }

        var evt = DragX(X(20), X(45), "first 20 -> 45");
        s.Check(evt.Count > 0 && evt.TrueForAll(e => e.ValueType == Protocol.ValueType.Vec2 && e.Payload.Length == 12), $"EVENT_VALUE is a vec2 ({S(evt)})");
        s.Check(evt.Count > 0 && Math.Abs(evt[^1].First - 45) < 3 && Math.Abs(evt[^1].Second - 80) < 0.01f, $"first handle to ~45, second stays 80 ({S(evt)})");

        // Past the other handle: the pair stays ordered (first stops at second).
        evt = DragX(X(45), X(95), "first past second");
        s.Check(evt.Count > 0 && evt.TrueForAll(e => e.First <= e.Second + 0.001f), $"first handle past the second: first <= second always ({S(evt)})");
        s.Check(evt.Count > 0 && Math.Abs(evt[^1].First - 80) < 3 && Math.Abs(evt[^1].Second - 80) < 3, $"first handle stops at the second ({S(evt)})");

        // The pair with first > second: QtNative orders it (Qt's setValues would collapse both to the smaller one).
        r.Cmd.SetVec2(R, Protocol.PropertyId.Value, 90, 10);
        r.Apply("range 90, 10");
        s.Check(Values(r.Frame(2), H).Count == 0, "SET VALUE (90, 10) -> no EVENT_VALUE");
        evt = DragX(X(10), X(15), "after (90, 10)");
        s.Check(evt.Count > 0 && Math.Abs(evt[^1].First - 15) < 3 && Math.Abs(evt[^1].Second - 90) < 0.01f,
            $"(90, 10) is ordered to (10, 90): the first handle sits at 10, the second at 90 ({S(evt)})");

        // Outside the bounds: Qt clamps to Minimum / Maximum.
        r.Cmd.SetVec2(R, Protocol.PropertyId.Value, -50, 500);
        r.Apply("range out of bounds");
        r.Frame(2);
        evt = DragX(X(0), X(5), "after (-50, 500)");
        s.Check(evt.Count > 0 && Math.Abs(evt[^1].First - 5) < 3 && Math.Abs(evt[^1].Second - 100) < 0.01f, $"(-50, 500) is clamped to (0, 100) ({S(evt)})");

        // The second handle, with STEP: the values land on multiples of the step.
        r.Cmd.SetF32(R, Protocol.PropertyId.Step, 10);
        r.Cmd.SetVec2(R, Protocol.PropertyId.Value, 20, 80);
        r.Apply("range step 10");
        r.Frame(2);
        evt = DragX(X(80), X(53), "second 80 -> ~53, step 10");
        s.Check(evt.Count > 0 && evt.TrueForAll(e => Math.Abs(e.Second / 10 - Math.Round(e.Second / 10)) < 0.001f)
            && Math.Abs(evt[^1].Second - 50) < 0.001f && Math.Abs(evt[^1].First - 20) < 0.001f,
            $"STEP 10: the second handle lands on 50, the first stays 20 ({S(evt)})");

        // Dragging between the handles moves the whole range: both values shift by the same snapped step, the distance
        // stays, the range stops at the bounds. The pair is (20, 50) here, the middle at 35.
        evt = DragX(X(35), X(35) + 20 * 2.7f, "range 20..50 shifted by +20");
        s.Check(evt.Count > 0 && evt.TrueForAll(e => e.ValueType == Protocol.ValueType.Vec2 && Math.Abs(e.Second - e.First - 30) < 0.001f)
            && Math.Abs(evt[^1].First - 40) < 0.001f && Math.Abs(evt[^1].Second - 70) < 0.001f,
            $"range drag: (20, 50) -> (40, 70), distance 30 and step 10 kept ({S(evt)})");
        evt = DragX(X(55), X(55) + 200, "range to the right bound");
        s.Check(evt.Count > 0 && evt.TrueForAll(e => Math.Abs(e.Second - e.First - 30) < 0.001f)
            && Math.Abs(evt[^1].First - 70) < 0.001f && Math.Abs(evt[^1].Second - 100) < 0.001f,
            $"range drag past the right bound stops at (70, 100), not squeezed ({S(evt)})");
        evt = DragX(X(85), X(85) - 270, "range to the left bound");
        s.Check(evt.Count > 0 && evt.TrueForAll(e => Math.Abs(e.Second - e.First - 30) < 0.001f)
            && Math.Abs(evt[^1].First) < 0.001f && Math.Abs(evt[^1].Second - 30) < 0.001f,
            $"range drag past the left bound stops at (0, 30) ({S(evt)})");

        // Vertical: the low handle is at the bottom; dragging it up raises the first value.
        var all = new List<Rec>();
        r.Mouse(TestProtocol.Mouse.Move, 520, Y(20));
        r.Mouse(TestProtocol.Mouse.Press, 520, Y(20));
        for (int i = 1; i <= 8; i++)
        {
            r.Mouse(TestProtocol.Mouse.Move, 520, Y(20) + (Y(50) - Y(20)) * i / 8);
            all.AddRange(Values(r.Frame(), HV));
        }
        r.Mouse(TestProtocol.Mouse.Release, 520, Y(50));
        all.AddRange(Values(r.Frame(), HV));
        s.Check(all.Count > 0 && Math.Abs(all[^1].First - 50) < 4 && Math.Abs(all[^1].Second - 80) < 0.01f,
            $"vertical: dragging the lower handle up to the middle -> first ~50, second 80 ({S(all)})");

        // Vertical range drag: the pair is (50, 80), the middle at 65; dragging up raises both values.
        all = new List<Rec>();
        r.Mouse(TestProtocol.Mouse.Move, 520, Y(65));
        r.Mouse(TestProtocol.Mouse.Press, 520, Y(65));
        for (int i = 1; i <= 8; i++)
        {
            r.Mouse(TestProtocol.Mouse.Move, 520, Y(65) - (Y(65) - Y(75)) * i / 8);
            all.AddRange(Values(r.Frame(), HV));
        }
        r.Mouse(TestProtocol.Mouse.Release, 520, Y(75));
        all.AddRange(Values(r.Frame(), HV));
        s.Check(all.Count > 0 && Math.Abs(all[^1].First - 60) < 4 && Math.Abs(all[^1].Second - 90) < 4
            && Math.Abs(all[^1].Second - all[^1].First - 30) < 0.01f,
            $"vertical: dragging the range up by 10 -> ~(60, 90), distance 30 ({S(all)})");

        r.Cmd.SetBool(R, Protocol.PropertyId.Enabled, false);
        r.Apply("range disabled");
        evt = DragX(X(20), X(40), "disabled");
        s.Check(evt.Count == 0, $"disabled: no EVENT_VALUE ({S(evt)})");

        r.Cmd.Destroy(R);
        r.Cmd.Destroy(V);
        r.Apply("range destroy");
        r.Finish();
    }

    // --- TextArea ---

    private static void RunTextArea(Scenario s)
    {
        const uint A = 1, B = 2, M = 3, H = 121, HB = 122, HM = 123;
        var r = new Rig(s, "VL.Qt text area test");
        // A: 300 x 150 at (100, 100); B: a second area to move the focus to; M (AUTO_SIZE) measures the height.
        r.Widget(A, Protocol.ElementType.TextArea, H, 100, 100, 300, 150, null, 0);
        r.Cmd.SetString(A, Protocol.PropertyId.Placeholder, "Type here");
        r.Widget(B, Protocol.ElementType.TextArea, HB, 100, 300, 300, 100, null, 1);
        r.Apply("text area create");
        r.Away();
        var recs = r.Frame(2);
        s.Check(Values(recs, H).Count == 0, $"creation gives no EVENT_VALUE ({S(recs)})");
        const int ax0 = 108, ax1 = 390, ay0 = 104, ay1 = 246;

        using (var a = s.Grab(r.W, "text-area0.png"))
            s.Check(HasText(a, ax0, ay0, ax1, ay0 + 24, 0x50), "the placeholder is drawn while empty");

        // Multi-line text: Enter starts a new line and does not commit; the text is sent on focus loss only.
        r.Click(250, 175);
        r.Frame(2);
        foreach (var c in "ab")
            r.Key(char.ToUpperInvariant(c), c.ToString());
        r.Key(KeyReturn, "\r");
        foreach (var c in "cd")
            r.Key(char.ToUpperInvariant(c), c.ToString());
        s.Check(Values(r.Frame(2), H).Count == 0, "typing and Enter -> no EVENT_VALUE (Enter is a new line)");
        using (var a = s.Grab(r.W, "text-area1.png"))
        {
            int lines = Lines(a, ax0, ay0, ax1, ay1);
            s.Check(lines == 2, $"two lines of text drawn ({lines})");
        }
        r.Click(250, 350);
        recs = r.Frame(2);
        var v = Values(recs, H);
        s.Check(v.Count == 1 && v[0].ValueType == Protocol.ValueType.String && v[0].Str == "ab\ncd", $"focus loss -> EVENT_VALUE string \"ab\\ncd\" ({S(recs)})");
        s.Check(Values(recs, HB).Count == 0, "the other area gets the focus without an event");
        r.Click(250, 175);
        r.Click(250, 350);
        s.Check(Values(r.Frame(2), H).Count == 0, "focus loss without an edit -> no EVENT_VALUE");

        // SET VALUE: no echo, also not on focus loss; the lines show.
        r.Cmd.SetString(A, Protocol.PropertyId.Value, "x\ny\nz");
        r.Apply("text area set");
        s.Check(Values(r.Frame(2), H).Count == 0, "SET VALUE -> no EVENT_VALUE");
        r.Click(250, 175);
        r.Click(250, 350);
        s.Check(Values(r.Frame(2), H).Count == 0, "focus loss after SET -> no EVENT_VALUE");
        using (var a = s.Grab(r.W, "text-area2.png"))
        {
            int lines = Lines(a, ax0, ay0, ax1, ay1);
            s.Check(lines == 3, $"SET VALUE with two line feeds -> three lines ({lines})");
        }

        // Wrap: a long line breaks at the width, without wrap it stays one line (and is clipped by the frame).
        r.Cmd.SetString(A, Protocol.PropertyId.Value, string.Concat(Enumerable.Repeat("word ", 30)).TrimEnd());
        r.Apply("text area long line");
        r.Frame(3);
        int wrapped;
        using (var a = s.Grab(r.W, "text-area3.png"))
        {
            wrapped = Lines(a, ax0, ay0, ax1, ay1);
            s.Check(wrapped >= 3, $"WRAP on (default): the long line breaks into lines ({wrapped})");
            s.Check(!HasText(a, 396, ay0, 404, ay1, 0x60), "wrapped text stays inside the frame");
        }
        r.Cmd.SetBool(A, Protocol.PropertyId.Wrap, false);
        r.Apply("text area no wrap");
        r.Frame(3);
        using (var a = s.Grab(r.W, "text-area4.png"))
        {
            int lines = Lines(a, ax0, ay0, ax1, ay1);
            s.Check(lines == 1, $"WRAP off: one line ({lines})");
            s.Check(!HasText(a, 396, ay0, 404, ay1, 0x60), "unwrapped text stays clipped to the frame");
        }
        r.Cmd.SetBool(A, Protocol.PropertyId.Wrap, true);
        r.Apply("text area wrap again");
        r.Frame(20);
        using (var a = s.Grab(r.W, "text-area5.png"))
        {
            int again = Lines(a, ax0, ay0, ax1, ay1);
            s.Check(again == wrapped, $"WRAP on again after off: the text wraps again ({wrapped} lines before, {again} now)");
        }

        // ScrollView: a text taller than the frame scrolls with the wheel.
        r.Cmd.SetString(A, Protocol.PropertyId.Value, string.Join("\n", Enumerable.Range(1, 30).Select(i => "line " + i)));
        r.Apply("text area tall");
        r.Frame(3);
        using (var a = s.Grab(r.W, "text-area6.png"))
        {
            s.Check(HasText(a, ax0, ay0, 200, ay0 + 16), "tall text: the first line is at the top");
            s.Check(!HasText(a, ax0, 248, 200, 252, 0x90), "tall text: clipped at the bottom of the frame");
        }
        r.Wheel(250, 175, -120 * 4);
        r.Frame(30);
        using (var a = s.Grab(r.W, "text-area7.png"))
        using (var before = new Bitmap(Path.Combine(s.OutDir, "text-area6.png")))
            s.Check(!SameImage(a, before), "wheel over the area scrolls the text (ScrollView)");

        // AUTO_SIZE: width of 24 characters at least, the height follows the text.
        r.Cmd.Create(M, Protocol.ElementType.TextArea);
        VL.Qt.Styles.BaseStyle.Write(r.Cmd, M);
        r.Cmd.SetPlace(M, 450, 100, 0, 0);
        r.Cmd.SetString(M, Protocol.PropertyId.Value, "one line");
        r.Cmd.Reparent(M, 0, 2);
        r.Cmd.Bind(M, HM);
        r.Apply("text area auto size");
        var one = Size(r, HM);
        r.Cmd.SetString(M, Protocol.PropertyId.Value, "1\n2\n3\n4\n5");
        r.Apply("text area auto size 5 lines");
        var five = Size(r, HM);
        s.Check(one is { } && five is { } && five.Value.H > one.Value.H + 30 && Math.Abs(five.Value.W - one.Value.W) < 0.5f,
            $"AUTO_SIZE: the height follows the lines, the width does not ({one}, {five})");
        s.Check(one is { } && one.Value.W >= 100, $"AUTO_SIZE width of about 24 characters ({one})");

        // Read-only: typing changes nothing and reports nothing.
        r.Cmd.SetString(A, Protocol.PropertyId.Value, "fixed");
        r.Cmd.SetBool(A, Protocol.PropertyId.Editable, false);
        r.Apply("text area read-only");
        r.Frame(2);
        r.Click(250, 175);
        r.Key('Z', "z");
        r.Click(250, 350);
        s.Check(Values(r.Frame(2), H).Count == 0, "read-only: typing -> no EVENT_VALUE");
        r.Cmd.SetBool(A, Protocol.PropertyId.Editable, true);
        r.Apply("text area editable again");
        r.Click(250, 175);
        r.Key(KeyEnd, null, ControlModifier); // Ctrl+End: the cursor to the end of the text
        r.Key('Q', "q");
        r.Click(250, 350);
        v = Values(r.Frame(2), H);
        s.Check(v.Count == 1 && v[0].Str == "fixedq", $"editable again: typed text is sent ({S(v)})");

        r.Cmd.SetBool(A, Protocol.PropertyId.Enabled, false);
        r.Apply("text area disabled");
        r.Click(250, 175);
        r.Key('Z', "z");
        r.Click(250, 350);
        s.Check(Values(r.Frame(2), H).Count == 0, "disabled: no EVENT_VALUE");

        r.Cmd.Destroy(A);
        r.Cmd.Destroy(B);
        r.Cmd.Destroy(M);
        r.Apply("text area destroy");
        r.Finish();
    }

    // --- PageIndicator ---

    private static void RunPageIndicator(Scenario s)
    {
        const uint P = 1, H = 91;
        var r = new Rig(s, "VL.Qt page indicator test");
        // 200 x 40 at (100, 100), base style: dots of 14 with a gap of 7, centred; four dots start at x = 161.5, centres 21 apart.
        r.Widget(P, Protocol.ElementType.PageIndicator, H, 100, 100, 200, 40, null, 0);
        r.Cmd.SetI32(P, Protocol.PropertyId.Count, 4);
        r.Cmd.SetI32(P, Protocol.PropertyId.Value, 1);
        r.Apply("page indicator create");
        r.Away();
        var recs = r.Frame(2);
        s.Check(Values(recs, H).Count == 0, $"SET COUNT and VALUE give no EVENT_VALUE ({S(recs)})");

        // The current dot has the indicator colour (0x9A), the others the track colour (0x2A, darker than the frame).
        float Dot(int i) => 168.5f + 21 * i;
        void Current(int expected, int count, string what)
        {
            using var a = s.Grab(r.W, "page-indicator.png");
            for (int i = 0; i < count; i++)
            {
                var isCurrent = Px(a, (int)Dot(i), 120).R > 0x80;
                s.Check(isCurrent == (i == expected), $"{what}: dot {i} {(i == expected ? "is" : "is not")} the current one");
            }
        }
        Current(1, 4, "VALUE 1 of 4");

        // Not interactive (the default): a tap on a dot does nothing.
        r.Click(Dot(3), 120);
        recs = r.Frame(4);
        s.Check(Values(recs, H).Count == 0, $"tap while not INTERACTIVE -> no EVENT_VALUE ({S(recs)})");
        Current(1, 4, "after the tap while not interactive");

        // Interactive: a tap on a dot reports its index and moves the current dot; a gap is no dot.
        r.Cmd.SetBool(P, Protocol.PropertyId.Interactive, true);
        r.Apply("page indicator interactive");
        s.Check(Values(r.Frame(2), H).Count == 0, "SET INTERACTIVE -> no EVENT_VALUE");

        // A held press gives the Pressed colours (white indicator) to the dot under it only, not to the current dot.
        void Pressed(int pressed, int current, string what)
        {
            r.Frame(2);
            using var a = s.Grab(r.W, "page-indicator.png");
            for (int i = 0; i < 4; i++)
            {
                var red = Px(a, (int)Dot(i), 120).R;
                var expected = i == pressed ? "white (Pressed)" : i == current ? "the indicator grey" : "the track";
                var ok = i == pressed ? red >= 0xE8 : i == current ? red >= 0x80 && red <= 0xB0 : red < 0x50;
                s.Check(ok, $"{what}: dot {i} is {expected} (R {red:X2})");
            }
        }
        r.Mouse(TestProtocol.Mouse.Move, Dot(3), 120);
        r.Mouse(TestProtocol.Mouse.Press, Dot(3), 120);
        Pressed(3, 1, "press on dot 3, current 1");
        r.Mouse(TestProtocol.Mouse.Release, Dot(3), 120);
        recs = r.Frame(4);
        var v = Values(recs, H);
        s.Check(v.Count == 1 && v[0].ValueType == Protocol.ValueType.I32 && v[0].I32 == 3, $"tap on dot 3 -> EVENT_VALUE i32 3 ({S(recs)})");
        Current(3, 4, "after the tap on dot 3");
        r.Click((Dot(0) + Dot(1)) / 2, 120);
        recs = r.Frame(4);
        s.Check(Values(recs, H).Count == 0, $"tap in the gap between two dots -> no EVENT_VALUE ({S(recs)})");
        r.Click(Dot(3), 120);
        v = Values(r.Frame(4), H);
        s.Check(v.Count == 1 && v[0].I32 == 3, $"tap on the current dot -> EVENT_VALUE i32 3 ({S(v)})");

        // The press on the current dot: it is the pressed one; in a gap no dot is.
        r.Mouse(TestProtocol.Mouse.Move, Dot(3), 120);
        r.Mouse(TestProtocol.Mouse.Press, Dot(3), 120);
        Pressed(3, 3, "press on the current dot 3");
        r.Mouse(TestProtocol.Mouse.Release, Dot(3), 120);
        r.Frame(4);
        var gap = (Dot(0) + Dot(1)) / 2;
        r.Mouse(TestProtocol.Mouse.Move, gap, 120);
        r.Mouse(TestProtocol.Mouse.Press, gap, 120);
        Pressed(-1, 3, "press in the gap, current 3");
        r.Mouse(TestProtocol.Mouse.Release, gap, 120);
        r.Frame(4);
        Pressed(-1, 3, "after the release");

        // SET VALUE and SET COUNT never report.
        r.Cmd.SetI32(P, Protocol.PropertyId.Value, 0);
        r.Apply("page indicator set 0");
        s.Check(Values(r.Frame(2), H).Count == 0, "SET VALUE -> no EVENT_VALUE");
        Current(0, 4, "SET VALUE 0");
        r.Cmd.SetI32(P, Protocol.PropertyId.Value, 3);
        r.Apply("page indicator set 3");
        r.Frame(2);
        Current(3, 4, "SET VALUE 3");

        // Fewer dots than the current index: the index is clamped to the last dot, without an event; a tap works.
        r.Cmd.SetI32(P, Protocol.PropertyId.Count, 2);
        r.Apply("page indicator count 2");
        s.Check(Values(r.Frame(2), H).Count == 0, "SET COUNT -> no EVENT_VALUE");
        {
            using var a = s.Grab(r.W, "page-indicator.png");
            // Two dots, centred: centres at 189.5 and 210.5.
            var lit = new List<int>();
            for (int i = 0; i < 2; i++)
                if (Px(a, 189 + 21 * i, 120).R > 0x80)
                    lit.Add(i);
            s.Check(lit.Count == 1 && lit[0] == 1, $"COUNT 2 below VALUE 3: the last dot is the current one (lit [{string.Join(",", lit)}])");
            s.Check(Px(a, 168, 120).R < 0x50 && Px(a, 232, 120).R < 0x50, "COUNT 2: the outer dots are gone");
        }
        r.Click(189 + 21, 120);
        v = Values(r.Frame(4), H);
        s.Check(v.Count == 1 && v[0].I32 == 1, $"tap on dot 1 of 2 after the count dropped -> EVENT_VALUE i32 1 ({S(v)})");
        r.Cmd.SetI32(P, Protocol.PropertyId.Value, 3);
        r.Cmd.SetI32(P, Protocol.PropertyId.Count, 5);
        r.Apply("page indicator count 5");
        r.Frame(2);
        {
            // Five dots start at x = 151, centres 21 apart from 158.
            using var a = s.Grab(r.W, "page-indicator.png");
            var lit = new List<int>();
            for (int i = 0; i < 5; i++)
                if (Px(a, 158 + 21 * i, 120).R > 0x80)
                    lit.Add(i);
            s.Check(lit.Count == 1 && lit[0] == 3, $"COUNT 5 with VALUE 3: dot 3 is the current one (lit [{string.Join(",", lit)}])");
        }
        r.Cmd.SetI32(P, Protocol.PropertyId.Value, 0);
        r.Cmd.SetI32(P, Protocol.PropertyId.Count, 2);
        r.Apply("page indicator count 2 value 0");
        r.Frame(2);

        // A negative count is refused.
        r.Cmd.SetI32(P, Protocol.PropertyId.Count, -1);
        var rc = Native.Apply(r.W, r.Cmd.EndFrame());
        r.Cmd.Clear();
        s.Check(rc != 0, $"negative COUNT is refused ({rc})");

        // Disabled: no tap.
        r.Cmd.SetBool(P, Protocol.PropertyId.Enabled, false);
        r.Apply("page indicator disabled");
        r.Frame(2);
        r.Click(168.5f + 21, 120);
        recs = r.Frame(4);
        s.Check(Values(recs, H).Count == 0, $"tap while disabled -> no EVENT_VALUE ({S(recs)})");

        r.Cmd.Destroy(P);
        r.Apply("page indicator destroy");
        r.Finish();
    }
}
