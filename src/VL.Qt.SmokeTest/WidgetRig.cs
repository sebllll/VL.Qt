using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using VL.Qt;
using VL.Qt.Interop;
using VL.Qt.Wire;
using static Pixels;

/// <summary>Window, command writer and the apply/poll/mouse helpers the widget scenarios share (ButtonWidgetsTest, InputWidgetsTest).</summary>
internal sealed class WidgetRig
{
    private readonly Scenario _s;
    private readonly byte[] _buf = new byte[1 << 16];
    public readonly SceneHandle W;
    private readonly Dictionary<uint, (float W, float H)> _measured = new();
    public readonly CommandWriter Cmd = new();

    public WidgetRig(Scenario s, string title)
    {
        _s = s;
        W = NativeCalls.CreateWindow(800, 600, title);
        s.Check(W != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(W);
        Cmd.Clear();
        Cmd.ClearColor(Bg / 255f, Bg / 255f, Bg / 255f, 1);
    }

    public static List<WidgetRec> Parse(ReadOnlySpan<byte> b)
    {
        var list = new List<WidgetRec>();
        int off = 0;
        while (off + 12 <= b.Length)
        {
            ushort ev = BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(off));
            int len = (int)BinaryPrimitives.ReadUInt32LittleEndian(b.Slice(off + 4));
            if (len < 4 || off + 8 + len > b.Length)
                break;
            list.Add(new WidgetRec(ev, BinaryPrimitives.ReadUInt32LittleEndian(b.Slice(off + 8)), b.Slice(off + 12, len - 4).ToArray()));
            off += (8 + len + 3) & ~3;
        }
        return list;
    }

    public void Apply(string what)
    {
        var rc = Native.Apply(W, Cmd.EndFrame());
        _s.Check(rc == 0, $"{what} ({rc}) {(rc != 0 ? Native.LastError() : "")}");
        Cmd.Clear();
    }

    /// <summary>Creates a widget of <paramref name="type"/> with the base style, fixed bounds and a handle; <paramref name="text"/> null = no TEXT.</summary>
    public void Widget(uint id, ushort type, uint handle, float x, float y, float w, float h, string? text, uint order)
    {
        Cmd.Create(id, type);
        VL.Qt.Styles.BaseStyle.Write(Cmd, id); // like the Reconciler
        Cmd.SetBool(id, Protocol.PropertyId.AutoSize, false);
        Cmd.SetPlace(id, x, y, w, h);
        if (text != null)
            Cmd.SetString(id, Protocol.PropertyId.Text, text);
        Cmd.Reparent(id, 0, order);
        Cmd.Bind(id, handle);
    }

    /// <summary>One pump and the events since the last poll.</summary>
    public List<WidgetRec> Frame(int frames = 1)
    {
        _s.Pump(frames);
        int n = NativeCalls.Poll(W, _buf);
        _s.Check(n >= 0, $"poll ({n})");
        var recs = Parse(_buf.AsSpan(0, Math.Max(n, 0)));
        foreach (var rec in recs)
            if (rec.Event == Protocol.EventId.Measured)
                _measured[rec.Handle] = (rec.F(0), rec.F(1));
        return recs;
    }

    /// <summary>The last size (EVENT_MEASURED) the element with <paramref name="handle"/> reported, null if none yet.</summary>
    public (float W, float H)? Measured(uint handle) => _measured.TryGetValue(handle, out var size) ? size : null;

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

    public void Key(int key, string? text = null, int modifiers = 0)
        => _s.Check(NativeTest.vlqt_test_send_key_text(W, key, modifiers, text) == 0, $"send_key_text {key}");

    public void Wheel(float x, float y, int dy)
        => _s.Check(NativeTest.vlqt_test_send_wheel(W, x, y, 0, dy) == 0, "test_send_wheel");

    /// <summary>
    /// Fills the command buffer with 'z' and clears it again without applying: the next commands are written into a reused,
    /// dirty buffer, like after a longer frame. Everything the writer leaves unwritten (reserved fields, padding) shows then.
    /// The length 70000 puts a non-zero u16 where a list has its reserved field.
    /// </summary>
    public void DirtyBuffer()
    {
        Cmd.SetString(1, Protocol.PropertyId.Text, new string('z', 70_000));
        Cmd.Clear();
    }

    public void Finish()
    {
        Native.vlqt_scene_destroy(W);
        _s.Pump(1);
    }
}
