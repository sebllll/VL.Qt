using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using VL.Qt;
using VL.Qt.Interop;
using VL.Qt.Wire;
using Rec = WidgetRec;
using Rig = WidgetRig;

// The system dialogs (protocol.md "System dialogs") against QtNative on Windows: which of them is the platform's own dialog (a top-level window of
// the Win32 dialog class in this process) and which one Qt Quick draws itself, that the frames go on while the dialog is open (a pump
// returns at once; a dialog run with exec() would block the call that opens it), and what the host sees when the user closes it (WM_CLOSE:
// rejected, then the value) or SET VALUE false closes it (no events). The accepting close is not driven here: neither a native dialog nor Qt's
// own window takes injected clicks.
[TestFixture, NonParallelizable]
public static class SystemDialogsNativeTest
{
    /// <summary>FileDialog and FolderDialog are the Win32 dialogs; frames go on while a dialog is open; close by the user and by SET VALUE false.</summary>
    [Test, Category("system-dialogs-native")]
    public static void NativeAndFrames() => Scenario.Run(Run);

    private const uint WmClose = 0x0010;
    private const int ButtonOk = 0x400, ButtonCancel = 0x400000;
    private const string Win32DialogClass = "#" + "32770";

    private delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr hwnd, StringBuilder text, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(IntPtr hwnd, StringBuilder text, int max);
    [DllImport("user32.dll")] private static extern bool PostMessageW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);


    private sealed record Win(IntPtr Handle, string Class, string Title);

    private static List<Win> Windows()
    {
        var list = new List<Win>();
        uint self = (uint)Environment.ProcessId;
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out uint pid);
            if (pid != self || !IsWindowVisible(h))
                return true;
            var cls = new StringBuilder(256);
            var title = new StringBuilder(256);
            GetClassNameW(h, cls, cls.Capacity);
            GetWindowTextW(h, title, title.Capacity);
            list.Add(new Win(h, cls.ToString(), title.ToString()));
            return true;
        }, IntPtr.Zero);
        return list;
    }

    private static string Seq(IEnumerable<Rec> recs, uint handle)
    {
        var parts = new List<string>();
        foreach (var e in recs)
        {
            if (e.Handle != handle)
                continue;
            if (e.Event == Protocol.EventId.DialogSelection)
                parts.Add("S");
            else if (e.Event == Protocol.EventId.Dialog)
                parts.Add($"D({e.U32:X},{System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(e.Payload.AsSpan(4))})");
            else if (e.Event == Protocol.EventId.Value)
                parts.Add($"V({(e.Bool ? 1 : 0)})");
        }
        return string.Join(" ", parts);
    }

    private static void Run(Scenario s)
    {
        if (!OperatingSystem.IsWindows())
        {
            s.Skip("native dialogs: Windows only");
            return;
        }
        var r = new Rig(s, "VL.Qt system dialogs native");
        (ushort Type, string Name, bool Native)[] types =
        {
            (Protocol.ElementType.MessageDialog, "MessageDialog", false), (Protocol.ElementType.FileDialog, "FileDialog", true),
            (Protocol.ElementType.FolderDialog, "FolderDialog", true), (Protocol.ElementType.ColorDialog, "ColorDialog", false),
            (Protocol.ElementType.FontDialog, "FontDialog", false),
        };
        uint id = 1;
        foreach (var (type, name, native) in types)
        {
            uint handle = 100 + id;
            r.Cmd.Create(id, type);
            r.Cmd.Reparent(id, 0, 0);
            r.Cmd.Bind(id, handle);
            if (type == Protocol.ElementType.MessageDialog)
            {
                r.Cmd.SetString(id, Protocol.PropertyId.Text, "Native?");
                r.Cmd.SetI32(id, Protocol.PropertyId.StandardButtons, ButtonOk | ButtonCancel);
            }
            r.Apply($"{name} create");
            r.Frame(3);
            var before = Windows();
            List<Win> New() => Windows().FindAll(w => !before.Exists(b => b.Handle == w.Handle));

            r.Cmd.SetBool(id, Protocol.PropertyId.Value, true);
            var sw = Stopwatch.StartNew();
            r.Apply($"{name} open");
            s.Check(sw.ElapsedMilliseconds < 2000, $"{name}: opening returns at once ({sw.ElapsedMilliseconds} ms)");

            // The frames go on: each pump returns promptly while the dialog is up.
            double maxPump = 0;
            int pumps = 0;
            List<Win> added = new();
            var open = Stopwatch.StartNew();
            while (open.ElapsedMilliseconds < 3000 && (added.Count == 0 || open.ElapsedMilliseconds < 700))
            {
                var one = Stopwatch.StartNew();
                r.Frame(1);
                maxPump = Math.Max(maxPump, one.Elapsed.TotalMilliseconds);
                pumps++;
                added = New();
            }
            s.Info($"{name}: {pumps} pumps in {open.ElapsedMilliseconds} ms while open, longest {maxPump:0.0} ms; new windows: "
                + (added.Count == 0 ? "none" : string.Join(", ", added.ConvertAll(w => $"'{w.Class}' \"{w.Title}\""))));
            s.Check(added.Count > 0, $"{name}: a window appears");
            s.Check(maxPump < 500, $"{name}: a pump never waits for the open dialog (longest {maxPump:0.0} ms)");
            s.Check(added.Exists(w => w.Class == Win32DialogClass) == native,
                $"{name}: {(native ? "the platform's own dialog" : "Qt's own dialog")} (windows: {string.Join(", ", added.ConvertAll(w => w.Class))})");

            // The user closes it: rejected, then the value; no selection.
            var events = new List<Rec>();
            foreach (var w in added)
                PostMessageW(w.Handle, WmClose, IntPtr.Zero, IntPtr.Zero);
            var wait = Stopwatch.StartNew();
            while (wait.ElapsedMilliseconds < 3000 && !Seq(events, handle).Contains("V("))
                events.AddRange(r.Frame(1));
            events.AddRange(r.Frame(5));
            s.Check(Seq(events, handle) == "D(0,2) V(0)", $"{name}: the user closes it: rejected, then value false ({Seq(events, handle)})");
            s.Check(New().Count == 0, $"{name}: the window is gone after the close");

            // It opens again after a close by the user (the host sets its channel back to false first).
            r.Cmd.SetBool(id, Protocol.PropertyId.Value, false);
            r.Apply($"{name} value false");
            r.Frame(3);
            r.Cmd.SetBool(id, Protocol.PropertyId.Value, true);
            r.Apply($"{name} reopen");
            var again = Stopwatch.StartNew();
            while (again.ElapsedMilliseconds < 3000 && New().Count == 0)
                r.Frame(1);
            s.Check(New().Count > 0, $"{name}: opens again");

            // SET VALUE false closes without events.
            events.Clear();
            r.Cmd.SetBool(id, Protocol.PropertyId.Value, false);
            r.Apply($"{name} close");
            var closing = Stopwatch.StartNew();
            while (closing.ElapsedMilliseconds < 3000 && New().Count > 0)
                events.AddRange(r.Frame(1));
            events.AddRange(r.Frame(10));
            s.Check(Seq(events, handle).Length == 0, $"{name}: SET VALUE false closes without events ({Seq(events, handle)})");
            s.Check(New().Count == 0, $"{name}: the window is gone after SET VALUE false");
            id++;
        }
        r.Finish();
    }
}
