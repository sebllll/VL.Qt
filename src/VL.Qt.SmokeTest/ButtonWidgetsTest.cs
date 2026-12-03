using NUnit.Framework;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Drawing;
using VL.Qt;
using VL.Qt.Interop;
using VL.Qt.Wire;
using static Pixels;

// RadioButton, RoundButton, ToolButton and DelayButton: raw protocol against QtNative with the base style, like
// ButtonTest. Created and drawn (pixels of the grab), clicks as EVENT_CLICK, the radio does not toggle itself (the checked
// state comes from VALUE only), the round frame is round, the tool frame shows only on hover and press, the delay button
// activates once per hold (EVENT_CLICK, EVENT_VALUE progress 0..1), runs back after the release and does not latch.
// Mouse input comes from the TEST export vlqt_test_send_mouse (see InteractionTest). The animation driver of the pump runs
// per frame (1/60 s), not per wall time: a hold is a number of frames. Grabs go to build/smoke/.
[TestFixture, NonParallelizable]
public static class ButtonWidgetsTest
{
    /// <summary>RadioButton: dot at VALUE true, click without toggling, state from VALUE only.</summary>
    [Test, Category("radio-button")]
    public static void RadioButton() => Scenario.Run(RunRadio);

    /// <summary>RoundButton: round frame, click.</summary>
    [Test, Category("round-button")]
    public static void RoundButton() => Scenario.Run(RunRound);

    /// <summary>ToolButton: no frame at rest, frame on hover and press, click.</summary>
    [Test, Category("tool-button")]
    public static void ToolButton() => Scenario.Run(RunTool);

    /// <summary>DelayButton: hold activates once, progress to 1 and back, no latching, early release gives no click.</summary>
    [Test, Category("delay-button")]
    public static void DelayButton() => Scenario.Run(RunDelay);

    private readonly record struct Rec(ushort Event, uint Handle, byte[] Payload)
    {
        public float F(int i) => BinaryPrimitives.ReadSingleLittleEndian(Payload.AsSpan(4 * i));
        // EVENT_VALUE: u16 type tag, then the value (f32 at offset 4).
        public float F32 => BinaryPrimitives.ReadSingleLittleEndian(Payload.AsSpan(4));
        public uint U32 => BinaryPrimitives.ReadUInt32LittleEndian(Payload);
    }

    private static List<Rec> Parse(ReadOnlySpan<byte> b)
    {
        var list = new List<Rec>();
        int off = 0;
        while (off + 12 <= b.Length)
        {
            ushort ev = BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(off));
            int len = (int)BinaryPrimitives.ReadUInt32LittleEndian(b.Slice(off + 4));
            if (len < 4 || off + 8 + len > b.Length)
                break;
            list.Add(new Rec(ev, BinaryPrimitives.ReadUInt32LittleEndian(b.Slice(off + 8)), b.Slice(off + 12, len - 4).ToArray()));
            off += (8 + len + 3) & ~3;
        }
        return list;
    }

    private static uint Clicks(List<Rec> recs, uint handle)
    {
        uint c = 0;
        foreach (var r in recs)
            if (r.Event == Protocol.EventId.Click && r.Handle == handle) c += r.U32;
        return c;
    }

    private static string S(List<Rec> recs) => string.Join("; ", recs.ConvertAll(r => $"ev{r.Event} h{r.Handle} [{string.Join(",", r.Payload)}]"));

    private static bool IsRgb(Color c, uint rgb) => Near(c, (int)(rgb >> 16) & 0xFF, (int)(rgb >> 8) & 0xFF, (int)rgb & 0xFF);

    private static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    /// <summary>Window, command writer and the apply/poll/mouse helpers every scenario of the file uses.</summary>
    private sealed class Rig
    {
        private readonly Scenario _s;
        private readonly byte[] _buf = new byte[1 << 16];
        public readonly SceneHandle W;
        public readonly CommandWriter Cmd = new();

        public Rig(Scenario s, string title)
        {
            _s = s;
            W = NativeCalls.CreateWindow(800, 600, title);
            s.Check(W != SceneHandle.Null, "window_create");
            Native.vlqt_window_show(W);
            Cmd.Clear();
            Cmd.ClearColor(Bg / 255f, Bg / 255f, Bg / 255f, 1);
        }

        public void Apply(string what)
        {
            var rc = Native.Apply(W, Cmd.EndFrame());
            _s.Check(rc == 0, $"{what} ({rc}) {(rc != 0 ? Native.LastError() : "")}");
            Cmd.Clear();
        }

        /// <summary>Creates a widget of <paramref name="type"/> with the base style, fixed bounds and a handle.</summary>
        public void Widget(uint id, ushort type, uint handle, float x, float y, float w, float h, string text, uint order)
        {
            Cmd.Create(id, type);
            VL.Qt.Styles.BaseStyle.Write(Cmd, id); // like the Reconciler
            Cmd.SetBool(id, Protocol.PropertyId.AutoSize, false);
            Cmd.SetPlace(id, x, y, w, h);
            Cmd.SetString(id, Protocol.PropertyId.Text, text);
            Cmd.Reparent(id, 0, order);
            Cmd.Bind(id, handle);
        }

        /// <summary>One pump and the events since the last poll.</summary>
        public List<Rec> Frame(int frames = 1)
        {
            _s.Pump(frames);
            int n = NativeCalls.Poll(W, _buf);
            _s.Check(n >= 0, $"poll ({n})");
            return Parse(_buf.AsSpan(0, Math.Max(n, 0)));
        }

        public void Mouse(int type, float x, float y)
            => _s.Check(NativeTest.vlqt_test_send_mouse(W, type, x, y) == 0, $"test_send_mouse {type}");

        public void Away()
        {
            Mouse(TestProtocol.Mouse.Move, 790, 590);
            _s.Pump(3);
            Frame();
        }

        public void Click(float x, float y)
        {
            Mouse(TestProtocol.Mouse.Move, x, y);
            Mouse(TestProtocol.Mouse.Press, x, y);
            Mouse(TestProtocol.Mouse.Release, x, y);
        }

        public void Finish()
        {
            Native.vlqt_scene_destroy(W);
            _s.Pump(1);
        }
    }

    private static void RunRadio(Scenario s)
    {
        const uint R1 = 1, R2 = 2, H1 = 41, H2 = 42;
        var r = new Rig(s, "VL.Qt radio button test");
        // Two radios of one group, 200 x 40: the circle (14) sits left at x = 8, centred vertically; the dot is half of it.
        r.Widget(R1, Protocol.ElementType.RadioButton, H1, 100, 100, 200, 40, "A", 0);
        r.Widget(R2, Protocol.ElementType.RadioButton, H2, 100, 200, 200, 40, "B", 1);
        r.Cmd.SetBool(R1, Protocol.PropertyId.Value, true);
        r.Cmd.SetBool(R2, Protocol.PropertyId.Value, false);
        r.Apply("radio create");
        r.Away();

        s.Check(NativeTest.vlqt_test_handler_count(r.W, R1) == 0, "no Interactive handlers needed for clicks");
        using (var a = s.Grab(r.W, "radio-button0.png"))
        {
            s.Check(IsRgb(Px(a, 250, 110), 0x383838), $"radio frame drawn ({Hex(Px(a, 250, 110))})");
            s.Check(IsRgb(Px(a, 115, 120), 0xE0E0E0), $"VALUE true: dot drawn ({Hex(Px(a, 115, 120))})");
            s.Check(IsRgb(Px(a, 115, 220), 0x2A2A2A), $"VALUE false: circle without dot ({Hex(Px(a, 115, 220))})");
        }

        // A click reports EVENT_CLICK and does not toggle: the radio at VALUE false stays unchecked, the other stays checked.
        r.Click(110, 220);
        var recs = r.Frame();
        s.Check(Clicks(recs, H2) == 1 && Clicks(recs, H1) == 0, $"click on R2 -> CLICK 1 for R2 only ({S(recs)})");
        r.Away();
        using (var a = s.Grab(r.W, "radio-button1.png"))
        {
            s.Check(IsRgb(Px(a, 115, 220), 0x2A2A2A), $"click does not check R2 ({Hex(Px(a, 115, 220))})");
            s.Check(IsRgb(Px(a, 115, 120), 0xE0E0E0), $"click leaves R1 checked ({Hex(Px(a, 115, 120))})");
        }
        recs = r.Frame();
        s.Check(Clicks(recs, H2) == 0, $"click is sent once ({S(recs)})");

        // The group switches over VALUE only.
        r.Cmd.SetBool(R1, Protocol.PropertyId.Value, false);
        r.Cmd.SetBool(R2, Protocol.PropertyId.Value, true);
        r.Apply("radio switch");
        r.Frame(3);
        using (var a = s.Grab(r.W, "radio-button2.png"))
        {
            s.Check(IsRgb(Px(a, 115, 120), 0x2A2A2A), $"VALUE false -> dot gone ({Hex(Px(a, 115, 120))})");
            s.Check(IsRgb(Px(a, 115, 220), 0xE0E0E0), $"VALUE true -> dot drawn ({Hex(Px(a, 115, 220))})");
        }

        // Clicking the checked radio does not uncheck it either.
        r.Click(110, 220);
        recs = r.Frame();
        s.Check(Clicks(recs, H2) == 1, $"click on the checked radio -> CLICK 1 ({S(recs)})");
        r.Away();
        using (var a = s.Grab(r.W, "radio-button3.png"))
            s.Check(IsRgb(Px(a, 115, 220), 0xE0E0E0), $"click does not uncheck ({Hex(Px(a, 115, 220))})");

        // Disabled -> no click.
        r.Cmd.SetBool(R2, Protocol.PropertyId.Enabled, false);
        r.Apply("radio disabled");
        r.Click(110, 220);
        recs = r.Frame();
        s.Check(Clicks(recs, H2) == 0, $"disabled -> no click ({S(recs)})");

        r.Cmd.Destroy(R1);
        r.Cmd.Destroy(R2);
        r.Apply("radio destroy");
        r.Finish();
    }

    private static void RunRound(Scenario s)
    {
        const uint B = 1, H = 51;
        var r = new Rig(s, "VL.Qt round button test");
        // 100 x 100: radius = half the shorter side, a circle around (150, 150).
        r.Widget(B, Protocol.ElementType.RoundButton, H, 100, 100, 100, 100, "", 0);
        r.Apply("round create");
        r.Away();

        s.Check(NativeTest.vlqt_test_handler_count(r.W, B) == 0, "no Interactive handlers needed for clicks");
        using (var a = s.Grab(r.W, "round-button0.png"))
        {
            s.Check(IsRgb(Px(a, 150, 110), 0x383838), $"face drawn inside the circle ({Hex(Px(a, 150, 110))})");
            s.Check(IsRgb(Px(a, 110, 150), 0x383838), $"face drawn inside the circle, left ({Hex(Px(a, 110, 150))})");
            s.Check(IsBg(Px(a, 102, 102)), $"corner of the bounds is background ({Hex(Px(a, 102, 102))})");
            s.Check(IsBg(Px(a, 198, 198)), $"opposite corner is background ({Hex(Px(a, 198, 198))})");
            s.Check(IsBg(Px(a, 110, 110)), $"circle, not a rounded rectangle: (110, 110) is outside ({Hex(Px(a, 110, 110))})");
        }

        r.Mouse(TestProtocol.Mouse.Move, 150, 150);
        r.Mouse(TestProtocol.Mouse.Press, 150, 150);
        var recs = r.Frame();
        s.Check(Clicks(recs, H) == 0, $"press alone -> no click ({S(recs)})");
        r.Mouse(TestProtocol.Mouse.Release, 150, 150);
        recs = r.Frame();
        s.Check(Clicks(recs, H) == 1, $"release over the button -> CLICK 1 ({S(recs)})");
        recs = r.Frame();
        s.Check(Clicks(recs, H) == 0, $"click is sent once ({S(recs)})");

        // Release outside -> no click.
        r.Mouse(TestProtocol.Mouse.Press, 150, 150);
        r.Mouse(TestProtocol.Mouse.Move, 700, 500);
        r.Mouse(TestProtocol.Mouse.Release, 700, 500);
        recs = r.Frame();
        s.Check(Clicks(recs, H) == 0, $"release outside -> no click ({S(recs)})");

        r.Cmd.SetBool(B, Protocol.PropertyId.Enabled, false);
        r.Apply("round disabled");
        r.Click(150, 150);
        recs = r.Frame();
        s.Check(Clicks(recs, H) == 0, $"disabled -> no click ({S(recs)})");

        r.Cmd.Destroy(B);
        r.Apply("round destroy");
        r.Finish();
    }

    private static void RunTool(Scenario s)
    {
        const uint B = 1, H = 61;
        var r = new Rig(s, "VL.Qt tool button test");
        r.Widget(B, Protocol.ElementType.ToolButton, H, 100, 100, 120, 40, "Tool", 0);
        r.Apply("tool create");
        r.Away();

        // At rest: flat, nothing of the frame; the label is drawn.
        using (var a = s.Grab(r.W, "tool-button0.png"))
        {
            s.Check(IsBg(Px(a, 102, 102)), $"rest: no frame at the corner ({Hex(Px(a, 102, 102))})");
            s.Check(IsBg(Px(a, 105, 120)), $"rest: no frame at the side ({Hex(Px(a, 105, 120))})");
            s.Check(IsBg(Px(a, 160, 105)), $"rest: no frame at the top ({Hex(Px(a, 160, 105))})");
            bool text = false;
            for (int y = 110; y < 130 && !text; y++)
                for (int x = 130; x < 190 && !text; x++)
                    text = Px(a, x, y).R > 0xA0;
            s.Check(text, "rest: label drawn");
        }

        // Hover shows the frame, press darkens it.
        r.Mouse(TestProtocol.Mouse.Move, 110, 105);
        r.Frame(3);
        using (var a = s.Grab(r.W, "tool-button1.png"))
            s.Check(IsRgb(Px(a, 105, 120), 0x454545), $"hover: frame shown ({Hex(Px(a, 105, 120))})");
        r.Mouse(TestProtocol.Mouse.Press, 110, 105);
        r.Frame(3);
        using (var a = s.Grab(r.W, "tool-button2.png"))
            s.Check(IsRgb(Px(a, 105, 120), 0x2A2A2A), $"press: frame pressed ({Hex(Px(a, 105, 120))})");
        r.Mouse(TestProtocol.Mouse.Release, 110, 105);
        var recs = r.Frame();
        s.Check(Clicks(recs, H) == 1, $"release over the button -> CLICK 1 ({S(recs)})");
        r.Away();
        using (var a = s.Grab(r.W, "tool-button3.png"))
            s.Check(IsBg(Px(a, 105, 120)), $"mouse away: frame gone again ({Hex(Px(a, 105, 120))})");
        recs = r.Frame();
        s.Check(Clicks(recs, H) == 0, $"click is sent once ({S(recs)})");

        // Release outside -> no click.
        r.Mouse(TestProtocol.Mouse.Press, 110, 105);
        r.Mouse(TestProtocol.Mouse.Move, 700, 500);
        r.Mouse(TestProtocol.Mouse.Release, 700, 500);
        recs = r.Frame();
        s.Check(Clicks(recs, H) == 0, $"release outside -> no click ({S(recs)})");

        r.Cmd.SetBool(B, Protocol.PropertyId.Enabled, false);
        r.Apply("tool disabled");
        r.Click(110, 105);
        recs = r.Frame();
        s.Check(Clicks(recs, H) == 0, $"disabled -> no click ({S(recs)})");

        r.Cmd.Destroy(B);
        r.Apply("tool destroy");
        r.Finish();
    }

    private static void RunDelay(Scenario s)
    {
        const uint B = 1, H = 71;
        const int hold = 60; // frames of 1/60 s: 1 s, well above the default delay of 0.3 s
        var r = new Rig(s, "VL.Qt delay button test");
        r.Widget(B, Protocol.ElementType.DelayButton, H, 100, 100, 200, 60, "Hold", 0);
        r.Apply("delay create");
        r.Away();

        // The progress is the last EVENT_VALUE of the handle in the poll, -1 for none.
        static float Progress(List<Rec> recs)
        {
            float p = -1;
            foreach (var x in recs)
                if (x.Event == Protocol.EventId.Value && x.Handle == H) p = x.F32;
            return p;
        }

        using (var a = s.Grab(r.W, "delay-button0.png"))
        {
            s.Check(IsRgb(Px(a, 110, 110), 0x383838), $"rest: face drawn, no fill ({Hex(Px(a, 110, 110))})");
            bool text = false;
            for (int y = 115; y < 145 && !text; y++)
                for (int x = 160; x < 240 && !text; x++)
                    text = Px(a, x, y).R > 0xA0;
            s.Check(text, "rest: label drawn");
        }

        // Hold: exactly one CLICK, progress reaches 1, the fill is drawn, held on without a second click.
        r.Mouse(TestProtocol.Mouse.Move, 110, 110);
        r.Mouse(TestProtocol.Mouse.Press, 110, 110);
        uint clicks = 0;
        float max = 0, last = -1;
        bool rising = true;
        for (int i = 0; i < hold; i++)
        {
            var recs = r.Frame();
            clicks += Clicks(recs, H);
            float p = Progress(recs);
            if (p >= 0)
            {
                if (last >= 0 && p < last && max < 1)
                    rising = false;
                last = p;
                max = Math.Max(max, p);
            }
        }
        s.Check(clicks == 1, $"hold -> exactly one CLICK ({clicks})");
        s.Check(max >= 0.999f, $"hold -> progress reaches 1 ({max})");
        s.Check(rising, "progress rises while held");
        s.Check(last >= 0.999f, $"progress stays at 1 while held ({last})");
        using (var a = s.Grab(r.W, "delay-button1.png"))
        {
            var c = Px(a, 110, 110);
            s.Check(c.B - c.R > 40, $"full progress: fill drawn across the button ({Hex(c)})");
        }

        // Release: no further click, progress runs back to 0 (monotonically falling), no latching.
        r.Mouse(TestProtocol.Mouse.Release, 110, 110);
        clicks = 0;
        last = 1;
        bool falling = true;
        for (int i = 0; i < hold; i++)
        {
            var recs = r.Frame();
            clicks += Clicks(recs, H);
            float p = Progress(recs);
            if (p >= 0)
            {
                if (p > last + 1e-4f)
                    falling = false;
                last = p;
            }
        }
        s.Check(clicks == 0, $"release -> no further CLICK ({clicks})");
        s.Check(falling, "progress falls after the release");
        s.Check(last <= 0.001f, $"progress back at 0 ({last})");
        r.Away();
        using (var a = s.Grab(r.W, "delay-button2.png"))
            s.Check(IsRgb(Px(a, 110, 110), 0x383838), $"after the release: face without fill, not latched ({Hex(Px(a, 110, 110))})");

        // Not latching: a second hold activates again, once.
        r.Mouse(TestProtocol.Mouse.Move, 110, 110);
        r.Mouse(TestProtocol.Mouse.Press, 110, 110);
        clicks = 0;
        for (int i = 0; i < hold; i++)
            clicks += Clicks(r.Frame(), H);
        r.Mouse(TestProtocol.Mouse.Release, 110, 110);
        clicks += Clicks(r.Frame(hold), H);
        s.Check(clicks == 1, $"second hold -> one CLICK again ({clicks})");

        // Early release (3 frames of the 18 of the delay): no click, progress back at 0.
        r.Mouse(TestProtocol.Mouse.Press, 110, 110);
        clicks = 0;
        max = 0;
        for (int i = 0; i < 3; i++)
        {
            var recs = r.Frame();
            clicks += Clicks(recs, H);
            max = Math.Max(max, Progress(recs));
        }
        s.Check(max > 0 && max < 1, $"early release: progress in between ({max})");
        r.Mouse(TestProtocol.Mouse.Release, 110, 110);
        last = -1;
        for (int i = 0; i < hold; i++)
        {
            var recs = r.Frame();
            clicks += Clicks(recs, H);
            float p = Progress(recs);
            if (p >= 0)
                last = p;
        }
        s.Check(clicks == 0, $"early release -> no CLICK ({clicks})");
        s.Check(last >= 0 && last <= 0.001f, $"early release: progress back at 0 ({last})");

        // DELAY pin: a longer delay needs a longer hold (1 s: 18 frames are not enough, 90 are).
        r.Cmd.SetF32(B, Protocol.PropertyId.Delay, 1.0f);
        r.Apply("delay 1 s");
        r.Mouse(TestProtocol.Mouse.Press, 110, 110);
        clicks = 0;
        for (int i = 0; i < 30; i++)
            clicks += Clicks(r.Frame(), H);
        s.Check(clicks == 0, $"Delay 1 s: no activation after 0.5 s ({clicks})");
        for (int i = 0; i < 60; i++)
            clicks += Clicks(r.Frame(), H);
        s.Check(clicks == 1, $"Delay 1 s: activated after 1.5 s ({clicks})");
        r.Mouse(TestProtocol.Mouse.Release, 110, 110);
        r.Frame(hold);

        // Disabled -> no activation.
        r.Cmd.SetBool(B, Protocol.PropertyId.Enabled, false);
        r.Apply("delay disabled");
        r.Mouse(TestProtocol.Mouse.Press, 110, 110);
        clicks = 0;
        for (int i = 0; i < 120; i++)
            clicks += Clicks(r.Frame(), H);
        r.Mouse(TestProtocol.Mouse.Release, 110, 110);
        s.Check(clicks == 0, $"disabled -> no activation ({clicks})");

        r.Cmd.Destroy(B);
        r.Apply("delay destroy");
        r.Finish();
    }
}
