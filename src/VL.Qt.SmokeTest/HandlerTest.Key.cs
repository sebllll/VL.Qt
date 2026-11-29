using NUnit.Framework;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using VL.Qt.Interop;
using VL.Qt.Wire;
using VL.Qt;

// Key handler (scenario key-handler): press-to-focus (FOCUS_ON_PRESS) and TAKE_FOCUS, EVENT_KEY press / release /
// auto-repeat with modifiers, the limit of 256 records per poll, EVENT_FOCUS, Esc as an ordinary key, focus lost by a
// press outside, a change of the feedback, DESTROY. The same sequence runs in a window (input through the vlqt_test_send_*
// exports; whether the window is the focus window depends on the desktop, so FOCUS is checked only if it got one)
// and in an offscreen scene (vlqt_offscreen_send_*, scene focus; auto-repeat is only possible there).
public static partial class HandlerTest
{
    /// <summary>Key handler: focus rules and key records, window and offscreen scene.</summary>
    [Test, Category("key-handler")]
    public static void KeyHandler() => Scenario.Run(RunKeyHandler);

    private const int KeyCodeA = 0x41, KeyCodeS = 0x53, KeyCodeEscape = 0x01000000, ControlModifier = 0x04000000;

    // The input of one kind of scene.
    private sealed class KeyInput
    {
        public required string Tag;
        public required SceneHandle W;
        public required Action<float, float> Click;
        public required Action<int, int> Tap; // key, modifiers: press and release
        public Action<int>? Repeat;           // key: auto-repeated press (scene only)
        public Action<bool>? SceneFocus;      // scene only: the host gives or takes the scene focus
        public required float OutsideX, OutsideY;
        public bool WindowFocusKnown = true;  // false: a window that may not be the focus window, FOCUS is checked only if it is
    }

    private readonly record struct KeyRec(int Key, uint Modifiers, uint Flags);

    private static List<KeyRec> Keys(List<Rec> recs, uint h) => recs
        .Where(r => r.Event == Protocol.EventId.Key && r.Handle == h && r.Payload.Length == 12)
        .Select(r => new KeyRec(BinaryPrimitives.ReadInt32LittleEndian(r.Payload), BinaryPrimitives.ReadUInt32LittleEndian(r.Payload.AsSpan(4)),
            BinaryPrimitives.ReadUInt32LittleEndian(r.Payload.AsSpan(8)))).ToList();

    private static List<bool> Focuses(List<Rec> recs, uint h) => recs.Where(r => r.Event == Protocol.EventId.Focus && r.Handle == h)
        .Select(r => r.Payload.Length == 1 && r.Payload[0] != 0).ToList();

    private static string KeyDump(List<KeyRec> keys) => string.Join(" ", keys.Select(k => $"{k.Key:X}/{k.Modifiers:X}/{k.Flags}"));

    private static void RunKeyHandler(Scenario s)
    {
        // A window.
        {
            using var h = new Harness("key-handler window", s);
            RunKeyBody(s, new KeyInput
            {
                Tag = "window",
                W = h.W,
                Click = (x, y) => h.Click(x, y),
                Tap = (key, mods) => s.Check(NativeTest.vlqt_test_send_key_text(h.W, key, mods, "") == 0, "key-handler window: test_send_key_text"),
                OutsideX = 700,
                OutsideY = 500,
                WindowFocusKnown = false,
            }, h.Cmd);
        }
        // An offscreen scene, not bound: input, apply and poll do not need a texture, but creating one needs Direct3D 11.
        if (!OperatingSystem.IsWindows() || s.QuickSoftware)
        {
            s.Skip("key-handler scene: offscreen scenes need Direct3D 11");
            return;
        }
        var scene = Native.vlqt_offscreen_create(400, 300);
        s.Check(scene != SceneHandle.Null, "key-handler scene: create");
        if (scene == SceneHandle.Null)
            return;
        try
        {
            RunKeyBody(s, new KeyInput
            {
                Tag = "scene",
                W = scene,
                Click = (x, y) =>
                {
                    s.Check(Native.vlqt_offscreen_send_pointer(scene, Protocol.PointerDevice.Mouse, Protocol.Pointer.Press, 0, x, y, 1, 0) == Native.Result.Ok, "key-handler scene: press");
                    s.Check(Native.vlqt_offscreen_send_pointer(scene, Protocol.PointerDevice.Mouse, Protocol.Pointer.Release, 0, x, y, 0, 0) == Native.Result.Ok, "key-handler scene: release");
                },
                Tap = (key, mods) =>
                {
                    s.Check(Native.vlqt_offscreen_send_key(scene, Protocol.KeyEvent.Press, key, mods, 0) == Native.Result.Ok, "key-handler scene: key press");
                    s.Check(Native.vlqt_offscreen_send_key(scene, Protocol.KeyEvent.Release, key, mods, 0) == Native.Result.Ok, "key-handler scene: key release");
                },
                Repeat = key => s.Check(Native.vlqt_offscreen_send_key(scene, Protocol.KeyEvent.Press, key, 0, 1) == Native.Result.Ok, "key-handler scene: key repeat"),
                SceneFocus = on => s.Check(Native.vlqt_offscreen_set_focus(scene, on ? 1 : 0) == Native.Result.Ok, "key-handler scene: set_focus"),
                OutsideX = 350,
                OutsideY = 250,
            }, new CommandWriter());
        }
        finally
        {
            Native.vlqt_scene_destroy(scene);
            s.Pump(2);
        }
    }

    private static void RunKeyBody(Scenario s, KeyInput io, CommandWriter cmd)
    {
        const uint A = 1, B = 2, KA = 10, KB = 11, TA = 12;
        const uint FA = 41, FB = 42, FT = 43, FA2 = 44;
        var tag = $"key-handler {io.Tag}";
        var buf = new byte[1 << 16];
        List<Rec> Frame()
        {
            s.Pump(1);
            int n = NativeCalls.Poll(io.W, buf);
            s.Check(n >= 0, $"{tag}: poll ({n})");
            return Parse(buf.AsSpan(0, Math.Max(n, 0)), s);
        }
        void Apply(string what)
        {
            var rc = Native.Apply(io.W, cmd.EndFrame());
            s.Check(rc == 0, $"{tag}: {what} ({rc}) {(rc != 0 ? Native.LastError() : "")}");
            cmd.Clear();
        }
        void Element(uint id, float x, float y, int index)
        {
            cmd.Create(id, Protocol.ElementType.Rectangle);
            cmd.SetPlace(id, x, y, 100, 100);
            cmd.Reparent(id, 0, (uint)index);
        }
        void Handler(uint id, ushort type, uint owner, uint feedback)
        {
            cmd.Create(id, type);
            cmd.Reparent(id, owner, 0);
            cmd.Bind(id, feedback);
        }

        cmd.Clear();
        Element(A, 20, 20, 0);
        Element(B, 200, 20, 1);
        Handler(KA, Protocol.ElementType.KeyHandler, A, FA);
        Handler(KB, Protocol.ElementType.KeyHandler, B, FB);
        cmd.SetBool(KB, Protocol.PropertyId.FocusOnPress, false);
        Handler(TA, Protocol.ElementType.TapHandler, A, FT);
        Apply("scene");
        var recs = Frame();
        s.Check(Keys(recs, FA).Count == 0 && Focuses(recs, FA).Count == 0 && Focuses(recs, FB).Count == 0, $"{tag}: nothing sent before any focus ({Dump(recs)})");

        // Property errors: the properties are Key handler properties only.
        cmd.SetI32(KA, Protocol.PropertyId.FocusOnPress, 1);
        s.Check(Native.Apply(io.W, cmd.EndFrame()) == Native.Result.BadArgument, $"{tag}: FOCUS_ON_PRESS as i32 -> BadArgument");
        cmd.Clear();
        cmd.SetBool(TA, Protocol.PropertyId.TakeFocus, true);
        s.Check(Native.Apply(io.W, cmd.EndFrame()) == Native.Result.UnknownProperty, $"{tag}: TAKE_FOCUS on a Tap handler -> UnknownProperty");
        cmd.Clear();

        // Keys without focus go nowhere.
        io.Tap(KeyCodeA, 0);
        recs = Frame();
        s.Check(Keys(recs, FA).Count == 0 && Keys(recs, FB).Count == 0, $"{tag}: key without focus -> no record ({Dump(recs)})");

        // Press inside A: A gets the focus before the press is delivered, so Click (Tap handler) still sees it.
        io.Click(60, 60);
        recs = Frame();
        var focus = Focuses(recs, FA);
        s.Check(recs.Exists(r => r.Handle == FT && r.Event == Protocol.EventId.Click), $"{tag}: press-to-focus leaves the click to the Tap handler ({Dump(recs)})");
        bool windowFocused = focus.Count == 1 && focus[0];
        if (io.WindowFocusKnown)
            s.Check(windowFocused, $"{tag}: press inside A -> FOCUS 1 ({Dump(recs)})");
        else if (!windowFocused)
            s.Warn($"{tag}: the window is not the focus window on this desktop: FOCUS is not checked ({Dump(recs)})");
        else
            s.Check(true, $"{tag}: press inside A -> FOCUS 1");
        bool checkFocus = io.WindowFocusKnown || windowFocused;

        // Keys: press and release, modifiers, Esc as an ordinary key, the focus stays.
        io.Tap(KeyCodeA, 0);
        io.Tap(KeyCodeS, ControlModifier);
        io.Tap(KeyCodeEscape, 0);
        recs = Frame();
        var keys = Keys(recs, FA);
        s.Check(keys.SequenceEqual(new[]
            {
                new KeyRec(KeyCodeA, 0, 0), new KeyRec(KeyCodeA, 0, 1),
                new KeyRec(KeyCodeS, (uint)ControlModifier, 0), new KeyRec(KeyCodeS, (uint)ControlModifier, 1),
                new KeyRec(KeyCodeEscape, 0, 0), new KeyRec(KeyCodeEscape, 0, 1),
            }), $"{tag}: A, Ctrl+S, Esc as press and release records ({KeyDump(keys)})");
        s.Check(Keys(recs, FB).Count == 0, $"{tag}: no record at B");
        s.Check(Focuses(recs, FA).Count == 0, $"{tag}: Esc keeps the focus (no FOCUS change; {Dump(recs)})");
        io.Tap(KeyCodeA, 0);
        recs = Frame();
        s.Check(Keys(recs, FA).Count == 2, $"{tag}: a key after Esc still arrives ({KeyDump(Keys(recs, FA))})");

        // Auto-repeat (scene only: the window test export cannot flag it).
        if (io.Repeat != null)
        {
            io.Repeat(KeyCodeA);
            io.Repeat(KeyCodeA);
            recs = Frame();
            keys = Keys(recs, FA);
            s.Check(keys.Count == 2 && keys.All(k => k.Key == KeyCodeA && k.Flags == 2), $"{tag}: auto-repeat presses carry the flag ({KeyDump(keys)})");
        }

        // At most 256 records per poll.
        for (int i = 0; i < 300; ++i)
            io.Tap(KeyCodeA, 0);
        recs = Frame();
        s.Check(Keys(recs, FA).Count == 256, $"{tag}: 600 key events -> 256 records ({Keys(recs, FA).Count})");

        // A press outside releases the focus (a scene keeps its own focus: the press is inside it).
        io.Click(io.OutsideX, io.OutsideY);
        recs = Frame();
        if (checkFocus)
            s.Check(Focuses(recs, FA) is [false], $"{tag}: press outside -> FOCUS 0 ({Dump(recs)})");
        io.Tap(KeyCodeA, 0);
        recs = Frame();
        s.Check(Keys(recs, FA).Count == 0 && Keys(recs, FB).Count == 0, $"{tag}: key after the press outside -> no record ({Dump(recs)})");

        // FOCUS_ON_PRESS off: a press inside B gives no focus.
        io.Click(250, 60);
        io.Tap(KeyCodeA, 0);
        recs = Frame();
        s.Check(Keys(recs, FB).Count == 0 && Focuses(recs, FB).Count == 0, $"{tag}: press inside B with FOCUS_ON_PRESS off -> no focus ({Dump(recs)})");

        // TAKE_FOCUS: the rising edge gives B the focus without a press.
        cmd.SetBool(KB, Protocol.PropertyId.TakeFocus, true);
        Apply("TAKE_FOCUS true");
        io.Tap(KeyCodeA, 0);
        recs = Frame();
        keys = Keys(recs, FB);
        s.Check(keys.Count == 2 && keys[0].Key == KeyCodeA && Keys(recs, FA).Count == 0, $"{tag}: TAKE_FOCUS -> keys reach B only ({KeyDump(keys)})");
        if (checkFocus)
            s.Check(Focuses(recs, FB) is [true], $"{tag}: TAKE_FOCUS -> FOCUS 1 at B ({Dump(recs)})");
        // Not an edge: true again changes nothing; false resets the request.
        cmd.SetBool(KB, Protocol.PropertyId.TakeFocus, true);
        Apply("TAKE_FOCUS true again");
        cmd.SetBool(KB, Protocol.PropertyId.TakeFocus, false);
        Apply("TAKE_FOCUS false");

        // A press inside A moves the focus from B to A.
        io.Click(60, 60);
        recs = Frame();
        if (checkFocus)
            s.Check(Focuses(recs, FB) is [false] && Focuses(recs, FA) is [true], $"{tag}: press inside A -> B loses, A gets the focus ({Dump(recs)})");
        io.Tap(KeyCodeA, 0);
        recs = Frame();
        s.Check(Keys(recs, FA).Count == 2 && Keys(recs, FB).Count == 0, $"{tag}: keys reach A, not B ({Dump(recs)})");

        // Feedback change: unpolled records are dropped, the old feedback gets FOCUS 0, the new one the current state.
        io.Tap(KeyCodeA, 0);
        cmd.Bind(KA, FA2);
        Apply("bind KA to another feedback");
        recs = Frame();
        s.Check(Keys(recs, FA).Count == 0 && Keys(recs, FA2).Count == 0, $"{tag}: feedback change drops the unpolled records ({Dump(recs)})");
        if (checkFocus)
            s.Check(Focuses(recs, FA) is [false] && Focuses(recs, FA2) is [true], $"{tag}: feedback change -> old FOCUS 0, new FOCUS 1 ({Dump(recs)})");
        io.Tap(KeyCodeS, 0);
        recs = Frame();
        s.Check(Keys(recs, FA2).Count == 2 && Keys(recs, FA).Count == 0, $"{tag}: records go to the new feedback ({Dump(recs)})");

        // A scene that loses the host focus releases the focus item (so a running edit commits) and reports 0; a Key element
        // gets the focus back with the scene, like a window keeps its active focus item.
        if (io.SceneFocus != null)
        {
            io.SceneFocus(false);
            recs = Frame();
            s.Check(Focuses(recs, FA2) is [false], $"{tag}: scene focus lost -> FOCUS 0 ({Dump(recs)})");
            io.Tap(KeyCodeA, 0);
            recs = Frame();
            s.Check(Keys(recs, FA2).Count == 0, $"{tag}: keys of an unfocused scene are dropped ({Dump(recs)})");
            io.SceneFocus(true);
            io.Tap(KeyCodeS, 0);
            recs = Frame();
            s.Check(Focuses(recs, FA2) is [true] && Keys(recs, FA2).Count == 2, $"{tag}: scene focus given back -> FOCUS 1 and keys again ({Dump(recs)})");
            // After a press outside the focus is gone for good: a scene focus change brings nothing back.
            io.Click(io.OutsideX, io.OutsideY);
            io.SceneFocus(false);
            io.SceneFocus(true);
            recs = Frame();
            s.Check(Focuses(recs, FA2) is [false], $"{tag}: released by a press outside -> not restored by the scene focus ({Dump(recs)})");
            io.Click(60, 60);
            recs = Frame();
            s.Check(Focuses(recs, FA2) is [true], $"{tag}: press inside A -> FOCUS 1 again ({Dump(recs)})");
        }

        // DESTROY of the handler releases the focus: the old feedback gets FOCUS 0, and nobody eats the keys.
        cmd.Destroy(KA);
        Apply("destroy KA");
        recs = Frame();
        if (checkFocus)
            s.Check(Focuses(recs, FA2) is [false], $"{tag}: DESTROY -> FOCUS 0 ({Dump(recs)})");
        io.Tap(KeyCodeA, 0);
        recs = Frame();
        s.Check(Keys(recs, FA2).Count == 0 && Keys(recs, FB).Count == 0, $"{tag}: no record after DESTROY ({Dump(recs)})");
    }
}
