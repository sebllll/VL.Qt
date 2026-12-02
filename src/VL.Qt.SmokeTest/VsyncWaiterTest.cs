using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using VL.Qt;
using VL.Qt.Interop;
using VL.Qt.Wire;

// X11 with OpenGL: each VSync window's swap waits a whole refresh, one window after the other, so QtNative lets only one
// VSync window per pump wait (swap interval 1 in the driver right before the swap) and the others present with
// interval 0 (app/render_gate.h). The role moves to another VSync window when the waiter is hidden, destroyed or stops
// rendering. Elsewhere QtNative sets no interval (-1 everywhere). The waiting itself (fps per window) is measured with
// the tearing scenario on a real X server.
[TestFixture, NonParallelizable]
public static class VsyncWaiterTest
{
    /// <summary>One waiting VSync window per pump on X11, handed over on hide, destroy and an idle waiter.</summary>
    [Test, Category("vsync-waiter")]
    public static void VsyncWaiter() => Scenario.Run(Run);

    private static void Run(Scenario s)
    {
        var platform = Environment.GetEnvironmentVariable("QT_QPA_PLATFORM");
        // Only where the platform is known to be xcb (set, or WSLg's default); a Linux desktop without it may be Wayland.
        bool? expectWaiter = OperatingSystem.IsWindows() || QtHost.QuickSoftware || platform is not (null or "xcb") ? false
            : platform == "xcb" || QtHost.WslgXcb ? true : null;
        var vsync = new List<SceneHandle>();
        var cmd = new CommandWriter();
        try
        {
            for (int i = 0; i < 3; i++)
                vsync.Add(CreateShown(s, cmd, $"VL.Qt vsync waiter {i}", 1, 10 + i * 330));
            var free = CreateShown(s, cmd, "VL.Qt vsync waiter free", 0, 10 + 3 * 330);
            vsync.Add(free);
            var frame = 0;
            void PumpAnimated(IEnumerable<SceneHandle> animated, int frames)
            {
                for (int f = 0; f < frames; f++, frame++)
                {
                    foreach (var w in animated)
                    {
                        cmd.Clear();
                        cmd.SetPlace(1, frame % 200, 0, 40, 40);
                        Native.Apply(w, cmd.EndFrame());
                    }
                    s.Pump(1);
                }
            }
            int[] Intervals(IEnumerable<SceneHandle> windows) => windows.Select(NativeTest.vlqt_test_window_swap_interval).ToArray();

            PumpAnimated(vsync, 10);
            s.Check(NativeTest.vlqt_test_window_swap_interval(free) == -1, "a window without VSync gets no swap interval from QtNative");
            vsync.Remove(free);
            var all = Intervals(vsync);
            // WSLg's GLX (Mesa without DRI) has no swap control: QtNative logs that once and sets nothing (no swap waits there).
            var noSwapControl = QtHost.Log.Contains("cannot be set (no GLX swap control)");
            if (expectWaiter == false || all.All(v => v == -1))
            {
                s.Check(expectWaiter != true || noSwapControl,
                    $"xcb with OpenGL: one VSync window waits, the others not, unless GLX has no swap control (intervals {string.Join(", ", all)})");
                if (noSwapControl)
                    s.Info("GLX without swap control (WSLg): QtNative leaves the swap intervals to the driver");
                s.Check(all.All(v => v == -1), $"not X11 with OpenGL: QtNative sets no swap interval (intervals {string.Join(", ", all)})");
                if (expectWaiter == null)
                    s.Info("platform not known to be xcb (QT_QPA_PLATFORM unset outside WSLg): one-waiter checks skipped");
                return;
            }
            CheckOneWaiter(s, vsync, "3 animated VSync windows");

            // Hidden waiter: the next VSync window that renders takes the role at once.
            var hidden = vsync.Single(w => NativeTest.vlqt_test_window_swap_interval(w) == 1);
            Native.vlqt_window_hide(hidden);
            var shown = vsync.Where(w => w != hidden).ToList();
            PumpAnimated(shown, 3);
            CheckOneWaiter(s, shown, "waiter hidden");

            // Idle waiter (its scene does not change, it does not render): a VSync window that rendered takes the role.
            var idle = shown.Single(w => NativeTest.vlqt_test_window_swap_interval(w) == 1);
            var busy = shown.Single(w => w != idle);
            PumpAnimated(new[] { busy }, 3);
            s.Check(NativeTest.vlqt_test_window_swap_interval(busy) == 1,
                $"idle waiter: the rendering window waits (interval {NativeTest.vlqt_test_window_swap_interval(busy)})");
            PumpAnimated(shown, 2);
            CheckOneWaiter(s, shown, "after the idle waiter rendered again");

            // Destroyed waiter: the remaining window takes the role at its next frame.
            var destroyed = shown.Single(w => NativeTest.vlqt_test_window_swap_interval(w) == 1);
            Native.vlqt_scene_destroy(destroyed);
            vsync.Remove(destroyed);
            shown.Remove(destroyed);
            PumpAnimated(shown, 2);
            s.Check(NativeTest.vlqt_test_window_swap_interval(shown[0]) == 1, "waiter destroyed: the remaining VSync window waits");

            // The hidden one shown again presents without waiting while another waiter renders.
            Native.vlqt_window_show(hidden);
            s.ShowExposed(hidden);
            PumpAnimated(vsync, 3);
            CheckOneWaiter(s, vsync, "hidden window shown again");
        }
        finally
        {
            foreach (var w in vsync)
                Native.vlqt_scene_destroy(w);
            s.Pump(3);
        }
    }

    private static SceneHandle CreateShown(Scenario s, CommandWriter cmd, string title, int interval, float x)
    {
        var w = Native.vlqt_window_create(x, 60, 320, 200, title, interval);
        s.Check(w != SceneHandle.Null, $"window_create {title}");
        // Starts the probe's read-back of the driver's interval right before each swap, before the first frame: a reset by
        // Qt after QtNative set the interval shows there.
        NativeTest.vlqt_test_window_swap_interval(w);
        cmd.Clear();
        cmd.ClearColor(0.06f, 0.06f, 0.06f, 1);
        cmd.Create(1, Protocol.ElementType.Rectangle);
        cmd.SetColor(1, Protocol.PropertyId.Color, 1, 1, 1, 1);
        cmd.Reparent(1, 0, 0);
        s.Check(Native.Apply(w, cmd.EndFrame()) == 0, $"apply {title}");
        Native.vlqt_window_show(w);
        s.ShowExposed(w);
        return w;
    }

    private static void CheckOneWaiter(Scenario s, List<SceneHandle> windows, string what)
    {
        var intervals = windows.Select(NativeTest.vlqt_test_window_swap_interval).ToArray();
        s.Check(intervals.Count(v => v == 1) == 1 && intervals.Count(v => v == 0) == intervals.Length - 1,
            $"{what}: one VSync window waits, the others present with interval 0 (intervals {string.Join(", ", intervals)})");
    }
}
