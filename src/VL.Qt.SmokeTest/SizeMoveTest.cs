using NUnit.Framework;
using System;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Stride.Core.Mathematics;
using VL.Lib.Mathematics;
using VL.Qt;
using VL.Qt.Elements;
using VL.Qt.Interop;
using VL.Qt.Reconciliation;
using VL.Qt.Wire;
using QtRect = VL.Qt.Elements.Rectangle;

// Windows' modal size/move loop (a drag on the window frame): an Expose that arrives during the loop, outside the pump,
// renders in the next pump instead of inside the window procedure, where QRhi D3D11 waited up to 1 s for the frame
// latency object and the frame stood still. Outside the loop the same Expose still renders directly. The loop is
// simulated with WM_ENTERSIZEMOVE / WM_EXITSIZEMOVE around SetWindowPos and the dispatch of the Win32 messages.
// A press on a window border that the pump dispatches is held back and posted again after the pump, so the drag runs in
// the host's message loop; in the next pump it passes.
[TestFixture, NonParallelizable]
public static class SizeMoveTest
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string? cls, string title);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool UpdateWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern bool PeekMessage(out Msg m, IntPtr h, uint min, uint max, uint remove);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref Msg m);
    [DllImport("user32.dll")] private static extern IntPtr DispatchMessage(ref Msg m);

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public int x, y; public uint priv; }

    private const uint SwpNoMove = 0x2, SwpNoZOrder = 0x4, SwpNoActivate = 0x10;
    private const uint WmEnterSizeMove = 0x0231, WmExitSizeMove = 0x0232, WmNcLButtonDown = 0x00A1, WmLButtonUp = 0x0202;
    private const int HtBottomRight = 17;
    private const uint PmRemove = 1;

    /// <summary>Expose during Windows' size/move loop renders in the next pump.</summary>
    [Test, Category("size-move")]
    public static void SizeMove() => Scenario.Run(Run);

    private static void Run(Scenario s)
    {
        if (!OperatingSystem.IsWindows())
            return;
        const string title = "VL.Qt size move test";
        var w = NativeCalls.CreateWindow(600, 400, title);
        s.Check(w != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(w);
        var cmd = new CommandWriter();
        var rec = new Reconciler(cmd, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        rec.Update(new Group
        {
            Anchor = RectangleAnchor.TopLeft,
            Children = ImmutableArray.Create<Element>(new QtRect { Size = new Vector2(1, 1), Anchor = RectangleAnchor.TopLeft, Fill = new Color4(1, 0, 0, 1) }),
        }, SpaceMapping.Default);
        s.Check(Native.Apply(w, cmd.EndFrame()) == 0, "apply");
        s.Pump(10);
        var hwnd = FindWindow(null, title);
        s.Check(hwnd != IntPtr.Zero, "window handle found");

        // Grows the window as a drag step does (WM_PAINT for the new area) and dispatches the Win32 messages outside the
        // pump; returns the frames rendered meanwhile (outside the pump) and in the next pump.
        var width = 600;
        (uint Outside, int InPump) StepThenPump()
        {
            width += 40;
            var before = NativeTest.vlqt_test_frames_outside_pump();
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, width, 400, SwpNoMove | SwpNoZOrder | SwpNoActivate);
            UpdateWindow(hwnd);
            while (PeekMessage(out var m, IntPtr.Zero, 0, 0, 1))
            {
                TranslateMessage(ref m);
                DispatchMessage(ref m);
            }
            var outside = NativeTest.vlqt_test_frames_outside_pump() - before;
            s.Pump(1);
            Native.vlqt_scene_get_perf_sample(w, out var sample);
            return (outside, sample.swaps);
        }

        // Outside the loop the Expose renders in the window procedure.
        var direct = StepThenPump();
        s.Check(direct.Outside >= 1, $"outside the size loop the Expose renders directly ({direct.Outside} frame(s) outside the pump)");

        SendMessage(hwnd, WmEnterSizeMove, IntPtr.Zero, IntPtr.Zero);
        for (int i = 1; i <= 3; i++)
        {
            var step = StepThenPump();
            s.Check(step.Outside == 0 && step.InPump >= 1,
                $"size loop step {i}: the Expose renders in the next pump ({step.Outside} frame(s) outside, {step.InPump} in the pump)");
        }
        SendMessage(hwnd, WmExitSizeMove, IntPtr.Zero, IntPtr.Zero);

        var after = StepThenPump();
        s.Check(after.Outside >= 1, $"after the size loop the Expose renders directly again ({after.Outside} frame(s) outside the pump)");

        // The press is taken out of the queue again before the host would dispatch it: with the button up the size loop
        // would end at once, but nothing of it is needed here.
        PostMessage(hwnd, WmNcLButtonDown, HtBottomRight, IntPtr.Zero);
        s.Pump(1);
        var held = PeekMessage(out var press, hwnd, WmNcLButtonDown, WmNcLButtonDown, PmRemove);
        s.Check(held && press.wParam == HtBottomRight, "a press on the border inside the pump is posted again after the pump");
        // A host that dispatches only in the pump: the posted press passes in the next pump. It starts Windows' size loop,
        // which waits for the next mouse message even with the button up (the test hung until the mouse moved); the
        // posted button release behind the press ends the loop at once.
        PostMessage(hwnd, WmNcLButtonDown, HtBottomRight, IntPtr.Zero);
        PostMessage(hwnd, WmLButtonUp, IntPtr.Zero, IntPtr.Zero);
        s.Pump(1);
        s.Check(!PeekMessage(out _, hwnd, WmNcLButtonDown, WmNcLButtonDown, PmRemove), "the posted press passes in the next pump");

        Native.vlqt_scene_destroy(w);
        s.Pump(3);
    }
}
