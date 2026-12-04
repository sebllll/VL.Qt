using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using VL.Qt.Wire;
using static Pixels;
using Rec = WidgetRec;
using Rig = WidgetRig;

// SwipeDelegate: raw protocol against QtNative with the base style, like DelegateWidgetsTest. A drag over the row shows the action behind
// it (pixels of the grab), a completed swipe is EVENT_LEFT_ACTION or EVENT_RIGHT_ACTION once, the position goes out as EVENT_VALUE f32,
// CLOSE (a counter) slides the row back, SWIPE_BEHAVIOR 1 closes it by itself, an empty label has no action. Grabs go to build/smoke/.
[TestFixture, NonParallelizable]
public static class SwipeDelegateTest
{
    /// <summary>Swipes to both sides, CLOSE, CloseAfterAction, an empty label.</summary>
    [Test, Category("swipe-delegate")]
    public static void SwipeDelegate() => Scenario.Run(RunSwipe);

    private const int DragStepMs = 12;

    private static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private static string S(List<Rec> recs) => string.Join("; ", recs.ConvertAll(r => $"ev{r.Event} h{r.Handle} [{string.Join(",", r.Payload)}]"));

    private static uint Sum(List<Rec> recs, ushort ev, uint handle)
    {
        uint c = 0;
        foreach (var r in recs)
            if (r.Event == ev && r.Handle == handle) c += r.U32;
        return c;
    }

    /// <summary>The last EVENT_VALUE f32 (the swipe position) of the handle, NaN if there was none.</summary>
    private static float LastPosition(List<Rec> recs, uint handle)
    {
        float last = float.NaN;
        foreach (var r in recs)
            if (r.Event == Protocol.EventId.Value && r.Handle == handle && r.ValueType == Protocol.ValueType.F32)
                last = r.F32;
        return last;
    }

    /// <summary>Press at the start, moves with a frame each, release, then frames until the animation had time to run. The events of all frames.</summary>
    private static List<Rec> Drag(Rig r, float x0, float y0, float x1, int steps = 10)
    {
        var recs = new List<Rec>();
        r.Mouse(TestProtocol.Mouse.Move, x0, y0);
        r.Mouse(TestProtocol.Mouse.Press, x0, y0);
        recs.AddRange(r.Frame(1));
        for (int i = 1; i <= steps; i++)
        {
            Thread.Sleep(DragStepMs);
            r.Mouse(TestProtocol.Mouse.Move, x0 + (x1 - x0) * i / steps, y0);
            recs.AddRange(r.Frame(1));
        }
        r.Mouse(TestProtocol.Mouse.Release, x1, y0);
        recs.AddRange(Settle(r));
        return recs;
    }

    /// <summary>The frames of about a second: the swipe animation takes a third of it.</summary>
    private static List<Rec> Settle(Rig r)
    {
        var recs = new List<Rec>();
        for (int i = 0; i < 60; i++)
        {
            Thread.Sleep(16);
            recs.AddRange(r.Frame(1));
        }
        return recs;
    }

    private static void RunSwipe(Scenario s)
    {
        const uint W = 1, HW = 41;
        var r = new Rig(s, "VL.Qt swipe delegate test");
        r.Widget(W, Protocol.ElementType.SwipeDelegate, HW, 100, 100, 300, 40, "Swipe", 0);
        r.Cmd.SetString(W, Protocol.PropertyId.LeftAction, "Left");
        r.Cmd.SetString(W, Protocol.PropertyId.RightAction, "Right");
        r.Apply("swipe delegate create");
        r.Away();

        // A row at rest: the frame colour over the whole row (read above the text); the actions sit behind it.
        using (var a = s.Grab(r.W, "swipe-delegate0.png"))
        {
            s.Check(Near(Px(a, 110, 104), 0x38, 0x38, 0x38), $"at rest: the frame at the left edge ({Hex(Px(a, 110, 104))})");
            s.Check(Near(Px(a, 390, 104), 0x38, 0x38, 0x38), $"at rest: the frame at the right edge ({Hex(Px(a, 390, 104))})");
        }

        // A drag to the right completes the swipe to the left action: one EVENT_LEFT_ACTION, the position ends at 1, the row stays open.
        var recs = Drag(r, 150, 120, 380);
        s.Check(Sum(recs, Protocol.EventId.LeftAction, HW) == 1 && Sum(recs, Protocol.EventId.RightAction, HW) == 0,
            $"swipe right -> one LEFT_ACTION, no RIGHT_ACTION ({S(recs)})");
        s.Check(Math.Abs(LastPosition(recs, HW) - 1f) < 0.01f, $"swipe right: the position ends at 1 ({LastPosition(recs, HW)})");
        using (var a = s.Grab(r.W, "swipe-delegate1.png"))
        {
            var p = Px(a, 105, 120);
            s.Check(p.B > p.R + 20, $"the left action shows behind the row ({Hex(p)})");
        }
        recs = Settle(r);
        s.Check(Sum(recs, Protocol.EventId.LeftAction, HW) == 0, $"the action is sent once ({S(recs)})");

        // CLOSE slides it back: the position ends at 0 and the action is gone.
        r.Cmd.SetI32(W, Protocol.PropertyId.Close, 1);
        r.Apply("close");
        recs = Settle(r);
        s.Check(Math.Abs(LastPosition(recs, HW)) < 0.01f, $"CLOSE: the position ends at 0 ({LastPosition(recs, HW)})");
        s.Check(Sum(recs, Protocol.EventId.LeftAction, HW) == 0 && Sum(recs, Protocol.EventId.RightAction, HW) == 0, $"CLOSE reports no action ({S(recs)})");
        r.Away(); // the pointer stays over the row after the drag: hovered colour
        using (var a = s.Grab(r.W, "swipe-delegate2.png"))
            s.Check(Near(Px(a, 110, 104), 0x38, 0x38, 0x38), $"closed: the frame again ({Hex(Px(a, 110, 104))})");

        // A drag to the left completes the swipe to the right action; the position ends at -1.
        recs = Drag(r, 350, 120, 120);
        s.Check(Sum(recs, Protocol.EventId.RightAction, HW) == 1 && Sum(recs, Protocol.EventId.LeftAction, HW) == 0,
            $"swipe left -> one RIGHT_ACTION, no LEFT_ACTION ({S(recs)})");
        s.Check(Math.Abs(LastPosition(recs, HW) + 1f) < 0.01f, $"swipe left: the position ends at -1 ({LastPosition(recs, HW)})");
        r.Cmd.SetI32(W, Protocol.PropertyId.Close, 2);
        r.Apply("close again");
        Settle(r);

        // CloseAfterAction: the action is reported and the row slides back by itself.
        r.Cmd.SetI32(W, Protocol.PropertyId.SwipeBehavior, Protocol.SwipeBehavior.CloseAfterAction);
        r.Apply("behavior close after action");
        recs = Drag(r, 150, 120, 380);
        s.Check(Sum(recs, Protocol.EventId.LeftAction, HW) == 1, $"CloseAfterAction: one LEFT_ACTION ({S(recs)})");
        s.Check(Math.Abs(LastPosition(recs, HW)) < 0.01f, $"CloseAfterAction: the position is back at 0 ({LastPosition(recs, HW)})");
        r.Cmd.SetI32(W, Protocol.PropertyId.SwipeBehavior, Protocol.SwipeBehavior.StayOpen);
        r.Apply("behavior stay open");

        // An empty label has no action: that side cannot be swiped.
        r.Cmd.SetString(W, Protocol.PropertyId.RightAction, "");
        r.Apply("right action empty");
        recs = Drag(r, 350, 120, 120);
        s.Check(Sum(recs, Protocol.EventId.RightAction, HW) == 0 && Sum(recs, Protocol.EventId.LeftAction, HW) == 0,
            $"no right action: a swipe left reports nothing ({S(recs)})");
        s.Check(!(Math.Abs(LastPosition(recs, HW)) > 0.01f), $"no right action: the row does not move ({LastPosition(recs, HW)})");

        // Disabled: no swipe.
        r.Cmd.SetBool(W, Protocol.PropertyId.Enabled, false);
        r.Apply("disabled");
        recs = Drag(r, 150, 120, 380);
        s.Check(Sum(recs, Protocol.EventId.LeftAction, HW) == 0, $"disabled: no swipe ({S(recs)})");

        r.Cmd.Destroy(W);
        r.Apply("swipe delegate destroy");
        r.Finish();
    }
}
