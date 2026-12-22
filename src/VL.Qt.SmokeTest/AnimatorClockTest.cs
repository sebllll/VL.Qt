using System;
using System.IO;
using System.Threading;
using NUnit.Framework;
using VL.Qt;
using VL.Qt.Elements;
using VL.Qt.Interop;
using VL.Qt.Wire;

// The Animator types of QML run where the scene renders, with the animation timer of that thread. In an offscreen scene
// on a render thread they must follow the frame clock like every other animation (docs/design/timing.md, "Render threads").
// A QmlElement fades a red rectangle from opaque to nothing in 10 s with an OpacityAnimator. The clock is held for 1 s of
// real time (the alpha stays), then advanced by 5 s in a few fast frames (the alpha falls to about half), then past the end
// (the alpha is 0). Read from the pixels: an Animator writes the item property back only when it stops. With 1 render
// thread, on the main thread, and on the render thread again.
[TestFixture, NonParallelizable]
public static class AnimatorClockTest
{
    /// <summary>An OpacityAnimator in an offscreen scene follows the frame clock, on a render thread and on the main thread.</summary>
    [Test, Category("animator-clock")]
    public static void AnimatorClock() => Scenario.Run(Run);

    private const uint Q = 10, Tick = 11;
    private const int Width = 64, Height = 48;
    private const int B8G8R8A8Typeless = 90, B8G8R8A8Unorm = 87;

    private const string Qml =
        "import QtQuick\n\n" +
        "Item {\n" +
        "    implicitWidth: 32\n" +
        "    implicitHeight: 48\n" +
        "    Rectangle {\n" +
        "        id: box\n" +
        "        anchors.fill: parent\n" +
        "        color: \"red\"\n" +
        "        OpacityAnimator { target: box; from: 1; to: 0; duration: 10000; running: true }\n" +
        "    }\n" +
        "}\n";

    private static void Run(Scenario s)
    {
        if (!OperatingSystem.IsWindows())
        {
            s.Skip("animator-clock: offscreen scenes are D3D11 only");
            return;
        }
        var dir = Path.Combine(s.OutDir, "animator-clock");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, "Fade.qml");
        File.WriteAllText(file, Qml);

        if (NativeTest.CreateDevice(0, out var device, out var context) != 0)
        {
            s.Check(false, "create test device " + Native.LastError());
            return;
        }
        try
        {
            // The pool size only applies to scenes created afterwards, so both modes run in this process. The render thread
            // runs twice: the second scene renders after the first one was destroyed with its animator running.
            foreach (var threads in new[] { 1, 0, 1 })
            {
                s.Check(Native.vlqt_offscreen_set_render_threads(threads) == 0, $"set_render_threads({threads})");
                Fade(s, file, threads == 0 ? "main thread" : "render thread", device, context);
            }
        }
        finally
        {
            Native.vlqt_offscreen_set_render_threads(SmokeParameters.RenderThreads ?? 1);
            NativeTest.vlqt_test_d3d11_release_device(device, context);
        }
    }

    private static void Fade(Scenario s, string file, string mode, IntPtr device, IntPtr context)
    {
        var scene = Native.vlqt_offscreen_create(Width, Height);
        if (scene == SceneHandle.Null)
        {
            s.Check(false, $"{mode}: offscreen_create {Native.LastError()}");
            return;
        }
        var rc = (int)NativeTest.vlqt_test_d3d11_create_shared_texture(device, Width, Height, B8G8R8A8Typeless,
            out var texture, out var handle);
        if (rc == 0)
            rc = (int)Native.vlqt_offscreen_bind(scene, device, handle, Width, Height, B8G8R8A8Unorm, 1, out _);
        s.Check(rc == 0, $"{mode}: shared texture bound ({rc}) {(rc != 0 ? Native.LastError() : "")}");

        var cmd = new CommandWriter();
        cmd.Clear();
        cmd.ClearColor(0, 0, 0, 0);
        cmd.Create(Q, Protocol.ElementType.Qml);
        cmd.SetString(Q, Protocol.PropertyId.QmlSource, file);
        cmd.SetI32(Q, Protocol.PropertyId.Anchor, GeometryExtensions.AlignTopLeft);
        cmd.Reparent(Q, 0, 0);
        // Right of the faded box: its colour changes every frame, so every frame renders whatever the animator asks for.
        cmd.Create(Tick, Protocol.ElementType.Rectangle);
        cmd.SetPlace(Tick, 48, 0, 16, 16);
        cmd.Reparent(Tick, 0, 0);
        rc = (int)Native.Apply(scene, cmd.EndFrame());
        s.Check(rc == 0, $"{mode}: create QmlElement and rectangle ({rc}) {(rc != 0 ? Native.LastError() : "")}");

        var time = QtHost.Time;
        var pixels = new byte[Width * Height * 4];
        var scenes = new[] { scene };
        var frames = 0;
        var rendered = 0;
        // One frame at the given frame clock time; returns the alpha in the middle of the faded box (255 = opaque).
        int Frame(double t)
        {
            cmd.SetColor(Tick, Protocol.PropertyId.Color, 0, ++frames % 2, 1, 1);
            Native.Apply(scene, cmd.EndFrame());
            rendered += Math.Max(0, Native.OffscreenRenderBatch(context, scenes, t));
            Native.vlqt_app_process_events_for(null, 0);
            NativeCalls.ReadTexture(texture, pixels, out _, out _, out _);
            return pixels[(Height / 2 * Width + 16) * 4 + 3];
        }

        // Starts the animator (the first frame creates its job) and lets it run 10 frames of the clock.
        var first = Frame(time);
        for (var i = 0; i < 10; i++)
            Frame(time += 1.0 / 60);
        var start = Frame(time);
        s.Check(first > 250 && start > 230, $"{mode}: the box starts opaque ({first}, after 10 frames {start})");

        var held = start;
        for (var i = 0; i < 20; i++)
        {
            Thread.Sleep(50);
            held = Frame(time);
        }
        s.Check(Math.Abs(held - start) <= 2, $"{mode}: 1 s of real time with the clock held does not fade ({start} -> {held})");

        var advanced = held;
        for (var i = 0; i < 5; i++)
            advanced = Frame(time += 1);
        // 5 of 10 s: half of 255.
        s.Check(Math.Abs(held - advanced - 128) <= 20, $"{mode}: 5 s of the frame clock fade by half ({held} -> {advanced})");
        for (var i = 0; i < 6; i++)
            advanced = Frame(time += 1);
        s.Check(advanced == 0, $"{mode}: past its duration the animator is at its end value ({advanced})");
        s.Check(rendered == frames, $"{mode}: every frame rendered ({rendered} of {frames})");

        Native.vlqt_offscreen_unbind(scene);
        Native.vlqt_scene_destroy(scene);
        NativeTest.vlqt_test_close_handle(handle);
        NativeTest.vlqt_test_com_release(texture);
        QtHost.Time = time;
    }
}
