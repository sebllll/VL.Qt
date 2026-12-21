using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Drawing;
using VL.Qt;
using VL.Qt.Wire;
using static Pixels;
using Rec = WidgetRec;
using Rig = WidgetRig;

// ProgressBar and BusyIndicator: raw protocol against QtNative with the base style, like InputWidgetsTest (PageIndicator is
// there). Both only display, so what Qt does is read from the pixels: VALUE, MINIMUM and MAXIMUM of the ProgressBar reach
// the control and move the fill (a value outside the range is clamped, a range change moves the fill again), INDETERMINATE
// swaps the fill for a segment that moves along the groove, RUNNING of the BusyIndicator shows and hides the ring (and the
// frame) and the arc turns. Animations run per frame (1/60 s) in the pump, not per wall time. No element sends an event.
// Grabs go to build/smoke/.
[TestFixture, NonParallelizable]
public static class IndicatorWidgetsTest
{
    /// <summary>ProgressBar: value, range and clamping move the fill, indeterminate moves a segment, no events.</summary>
    [Test, Category("progress-bar")]
    public static void ProgressBar() => Scenario.Run(RunProgressBar);

    /// <summary>BusyIndicator: RUNNING (default on) shows and hides frame and ring, the arc turns while it runs.</summary>
    [Test, Category("busy-indicator")]
    public static void BusyIndicator() => Scenario.Run(RunBusyIndicator);

    private static string S(List<Rec> recs) => string.Join("; ", recs.ConvertAll(r => r.Describe()));

    /// <summary>True for the TrackFill colour (0x5A8FCB, also the disabled one stays far from the groove): blue well above red.</summary>
    private static bool IsFill(Color c) => c.B - c.R > 0x30;

    // --- ProgressBar ---

    // 216 x 24 at (100, 100), base style: padding 8 / 4, groove 4 thick in the middle (y 110..114) from x = 108, 200 wide.
    private const float GrooveX = 108, GrooveWidth = 200, GrooveY = 112;

    /// <summary>The first and last x of the fill colour on the groove row, (-1, -1) if there is none.</summary>
    private static (int Left, int Right) FillSpan(Bitmap a)
    {
        int left = -1, right = -1;
        for (int x = 100; x < 316; x++)
            if (IsFill(Px(a, x, (int)GrooveY)))
            {
                if (left < 0)
                    left = x;
                right = x;
            }
        return (left, right);
    }

    private static void RunProgressBar(Scenario s)
    {
        const uint P = 1, H = 92;
        var r = new Rig(s, "VL.Qt progress bar test");
        r.Widget(P, Protocol.ElementType.ProgressBar, H, 100, 100, 216, 24, null, 0);
        r.Apply("progress bar create");
        r.Away();
        var events = new List<Rec>();
        events.AddRange(r.Frame(3));

        // A fill of p of the groove ends at GrooveX + p * GrooveWidth (a pixel of tolerance for the rounded ends).
        void Fill(float p, string what)
        {
            r.Frame(2);
            using var a = s.Grab(r.W, "progress-bar.png");
            var (left, right) = FillSpan(a);
            if (p <= 0)
            {
                s.Check(left < 0, $"{what}: no fill ({left}..{right})");
                return;
            }
            var expected = GrooveX + p * GrooveWidth;
            s.Check(left >= 0 && left <= GrooveX + 3 && Math.Abs(right + 1 - expected) <= 3,
                $"{what}: the fill ends at {expected:0} (is {left}..{right + 1})");
        }

        // Defaults: 0 to 1, value 0.
        Fill(0, "default value 0");

        r.Cmd.SetF32(P, Protocol.PropertyId.Value, 0.5f);
        r.Apply("progress value 0.5");
        Fill(0.5f, "VALUE 0.5 of 0..1");
        events.AddRange(r.Frame(1));

        r.Cmd.SetF32(P, Protocol.PropertyId.Value, 0.25f);
        r.Apply("progress value 0.25");
        Fill(0.25f, "VALUE 0.25 (moved back)");

        r.Cmd.SetF32(P, Protocol.PropertyId.Value, 1f);
        r.Apply("progress value 1");
        Fill(1, "VALUE 1 = full");

        // Outside the range: clamped, not drawn beyond the groove.
        r.Cmd.SetF32(P, Protocol.PropertyId.Value, 2.5f);
        r.Apply("progress value 2.5");
        Fill(1, "VALUE 2.5 above the range is clamped to full");
        r.Cmd.SetF32(P, Protocol.PropertyId.Value, -3f);
        r.Apply("progress value -3");
        Fill(0, "VALUE -3 below the range is clamped to empty");

        // MINIMUM / MAXIMUM: the value is a position within them.
        r.Cmd.SetF32(P, Protocol.PropertyId.Minimum, 10);
        r.Cmd.SetF32(P, Protocol.PropertyId.Maximum, 20);
        r.Cmd.SetF32(P, Protocol.PropertyId.Value, 12.5f);
        r.Apply("progress range 10..20 value 12.5");
        Fill(0.25f, "range 10..20, VALUE 12.5");
        r.Cmd.SetF32(P, Protocol.PropertyId.Value, 15f);
        r.Apply("progress value 15");
        Fill(0.5f, "range 10..20, VALUE 15");

        // A range change alone moves the fill.
        r.Cmd.SetF32(P, Protocol.PropertyId.Maximum, 30);
        r.Apply("progress maximum 30");
        Fill(0.25f, "MAXIMUM 30 with VALUE 15 (range 10..30)");
        r.Cmd.SetF32(P, Protocol.PropertyId.Minimum, 15);
        r.Apply("progress minimum 15");
        Fill(0, "MINIMUM 15 with VALUE 15 = empty");
        r.Cmd.SetF32(P, Protocol.PropertyId.Minimum, 0);
        r.Cmd.SetF32(P, Protocol.PropertyId.Maximum, 100);
        r.Cmd.SetF32(P, Protocol.PropertyId.Value, 100f);
        r.Apply("progress range 0..100 value 100");
        Fill(1, "range 0..100, VALUE 100");
        r.Cmd.SetF32(P, Protocol.PropertyId.Maximum, 10);
        r.Apply("progress maximum 10 below the value");
        Fill(1, "MAXIMUM 10 below VALUE 100 is clamped to full");

        // Indeterminate: a segment (30 % of the groove) runs in at the left, along the groove (1.4 s per round, 84 frames).
        // It does not depend on VALUE, which is 100 of 0..10 here (full when determinate).
        r.Cmd.SetF32(P, Protocol.PropertyId.Value, 0f);
        r.Cmd.SetBool(P, Protocol.PropertyId.Indeterminate, true);
        r.Apply("progress indeterminate");
        events.AddRange(r.Frame(2));
        var rights = new List<int>();
        var widths = new List<int>();
        for (int i = 0; i < 14; i++)
        {
            events.AddRange(r.Frame(3));
            using var a = s.Grab(r.W, "progress-bar.png");
            var (left, right) = FillSpan(a);
            rights.Add(right);
            widths.Add(right - left + 1);
        }
        s.Info($"indeterminate: right edge every 3 frames {string.Join(", ", rights)}; width {string.Join(", ", widths)}");
        s.Check(rights.TrueForAll(x => x >= 0), "INDETERMINATE: a segment is drawn (VALUE 0)");
        var steps = new List<int>();
        for (int i = 1; i < rights.Count; i++)
            steps.Add(rights[i] - rights[i - 1]);
        // 260 px (segment plus groove) in 84 frames = 3.1 px per frame: about 9 per sample.
        s.Check(steps.TrueForAll(d => d >= 4 && d <= 16),
            $"INDETERMINATE: the segment moves right by about 9 px every 3 frames (steps {string.Join(", ", steps)})");
        s.Check(widths[^1] >= 50 && widths[^1] <= 70, $"INDETERMINATE: the segment is 30 % of the groove, 60 px wide (is {widths[^1]})");

        // Off again: the segment is gone, the value fill is back (value 0 = empty), and nothing moves.
        r.Cmd.SetBool(P, Protocol.PropertyId.Indeterminate, false);
        r.Apply("progress determinate");
        Fill(0, "INDETERMINATE off, VALUE 0: no segment");
        r.Cmd.SetF32(P, Protocol.PropertyId.Value, 5f);
        r.Apply("progress value 5");
        Fill(0.5f, "VALUE 5 of 0..10 after the segment");
        events.AddRange(r.Frame(20));
        Fill(0.5f, "the fill holds still 20 frames later");

        // Display only: a click gives no event.
        r.Click(200, 112);
        events.AddRange(r.Frame(3));
        s.Check(events.Count == 0, $"ProgressBar sends no events, also not for a click ({S(events)})");

        r.Cmd.Destroy(P);
        r.Apply("progress bar destroy");
        r.Finish();
    }

    // --- BusyIndicator ---

    // 60 x 60 at (100, 100) and (200, 100), base style: padding 8 / 4, the ring is the content square of 44, centred at
    // (130, 130), arc radius 20, 4 thick; the frame is 0x38 (the window is 0x20).
    private const float RingCentre = 130, RingRadius = 20;

    /// <summary>
    /// Number of fill-coloured pixels in the 60 x 60 area at <paramref name="x0"/> and the angle (degrees, clockwise from
    /// 3 o'clock) of their mean direction.
    /// </summary>
    private static (int Count, double Angle) Arc(Bitmap a, int x0)
    {
        int count = 0;
        double sx = 0, sy = 0;
        for (int y = 100; y < 160; y++)
            for (int x = x0; x < x0 + 60; x++)
                if (IsFill(Px(a, x, y)))
                {
                    count++;
                    sx += x + 0.5 - (x0 + 30);
                    sy += y + 0.5 - RingCentre;
                }
        return (count, count == 0 ? 0 : Math.Atan2(sy, sx) * 180 / Math.PI);
    }

    private static double Turn(double from, double to)
    {
        var d = (to - from) % 360;
        return d < 0 ? d + 360 : d;
    }

    private static void RunBusyIndicator(Scenario s)
    {
        const uint A = 1, B = 2, HA = 93, HB = 94;
        var r = new Rig(s, "VL.Qt busy indicator test");
        // A: no RUNNING set (the protocol default is on). B: created with RUNNING off.
        r.Widget(A, Protocol.ElementType.BusyIndicator, HA, 100, 100, 60, 60, null, 0);
        r.Widget(B, Protocol.ElementType.BusyIndicator, HB, 200, 100, 60, 60, null, 1);
        r.Cmd.SetBool(B, Protocol.PropertyId.Running, false);
        r.Apply("busy indicator create");
        r.Away();
        var events = new List<Rec>();
        events.AddRange(r.Frame(3));

        bool Frame(Bitmap a, int x0) => Near(Px(a, x0 + 5, 105), 0x38, 0x38, 0x38);

        using (var a = s.Grab(r.W, "busy-indicator.png"))
        {
            var (count, _) = Arc(a, 100);
            s.Check(Frame(a, 100) && count > 30, $"default RUNNING is on: frame and arc are drawn (arc pixels {count})");
            var (countB, _) = Arc(a, 200);
            s.Check(IsBg(Px(a, 205, 105)) && countB == 0, $"RUNNING off at creation: no frame, no arc (arc pixels {countB})");
        }

        // The arc turns once per second: 6 degrees per frame of the frame clock, clockwise.
        var angles = new List<double>();
        for (int i = 0; i < 5; i++)
        {
            events.AddRange(r.Frame(10));
            using var a = s.Grab(r.W, "busy-indicator.png");
            angles.Add(Arc(a, 100).Angle);
        }
        var turns = new List<double>();
        for (int i = 1; i < angles.Count; i++)
            turns.Add(Turn(angles[i - 1], angles[i]));
        s.Info($"arc angles every 10 frames {string.Join(", ", angles.ConvertAll(x => x.ToString("0")))}; turn {string.Join(", ", turns.ConvertAll(x => x.ToString("0")))}");
        s.Check(turns.TrueForAll(t => t >= 40 && t <= 80), $"the arc turns clockwise by about 60 degrees every 10 frames (turns {string.Join(", ", turns.ConvertAll(x => x.ToString("0")))})");

        // Not running: frame and ring hidden, the element keeps its place.
        r.Cmd.SetBool(A, Protocol.PropertyId.Running, false);
        r.Cmd.SetBool(B, Protocol.PropertyId.Running, true);
        r.Apply("busy indicator swap");
        events.AddRange(r.Frame(3));
        using (var a = s.Grab(r.W, "busy-indicator.png"))
        {
            var (countA, _) = Arc(a, 100);
            s.Check(IsBg(Px(a, 105, 105)) && countA == 0, $"RUNNING off: no frame, no arc (arc pixels {countA})");
            var (countB, _) = Arc(a, 200);
            s.Check(Frame(a, 200) && countB > 30, $"RUNNING on again: frame and arc are drawn (arc pixels {countB})");
        }
        // A stays hidden while it is off, however long.
        events.AddRange(r.Frame(30));
        using (var a = s.Grab(r.W, "busy-indicator.png"))
            s.Check(Arc(a, 100).Count == 0, "RUNNING off: still no arc 30 frames later");

        // B turns after the switch, too.
        var b0 = Angle(r, s, 200);
        events.AddRange(r.Frame(10));
        var b1 = Angle(r, s, 200);
        s.Check(Turn(b0, b1) is >= 40 and <= 80, $"the arc of the switched-on one turns ({b0:0} -> {b1:0})");

        r.Click(130, 130);
        events.AddRange(r.Frame(3));
        s.Check(events.Count == 0, $"BusyIndicator sends no events, also not for a click ({S(events)})");

        r.Cmd.Destroy(A);
        r.Cmd.Destroy(B);
        r.Apply("busy indicator destroy");
        r.Finish();
    }

    private static double Angle(Rig r, Scenario s, int x0)
    {
        r.Frame(1);
        using var a = s.Grab(r.W, "busy-indicator.png");
        return Arc(a, x0).Angle;
    }
}
