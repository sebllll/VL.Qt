using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Qt;
using VL.Qt.Interop;
using VL.Qt.Wire;
using Rec = WidgetRec;
using Rig = WidgetRig;

// The user's closes of the system dialogs (protocol.md "System dialogs") against QtNative on Windows, accepting and rejecting, with the
// event order of the contract: EVENT_DIALOG_SELECTION (accepting close only, not MessageDialog), EVENT_DIALOG, EVENT_VALUE false; SET VALUE
// never echoes (no EVENT_VALUE true in the sequences); SET VALUE false and DESTROY close without events, also right after the open. The
// platform's own dialogs (FileDialog, FolderDialog) are driven through Win32 (the file name field, IDOK / IDCANCEL to the dialog window),
// the dialogs Qt Quick draws in a window of its own (ColorDialog, FontDialog, MessageDialog) through a click on their button
// (vlqt_test_dialog_click). SystemDialogsNativeTest checks which dialog is native, the frames while one is open and SET VALUE false.
[TestFixture, NonParallelizable]
public static class SystemDialogsTest
{
    /// <summary>Accept and reject of the five dialogs, the MessageDialog buttons, closes by SET VALUE false and DESTROY right after the open.</summary>
    [Test, Category("system-dialogs")]
    public static void AcceptAndReject() => Scenario.Run(Run);

    private const uint WmCommand = 0x0111, WmSetText = 0x000C, WmClose = 0x0010, WmQuit = 0x0012;
    private const int IdOk = 1, IdCancel = 2;
    private const int Ok = 0x400, Yes = 0x4000, No = 0x10000, Cancel = 0x400000;
    private const string WindowTitle = "VL.Qt system dialogs";
    private const string Win32DialogClass = "#" + "32770";
    // Qt's debug line (qt.qpa.dialogs, switched on in QtHost) at the end of the thread it runs a native dialog in.
    private const string DialogThreadEnd = "< QWindowsDialogThread::run";
    // Qt's debug line of a close() that came before the dialog had a window.
    private const string CloseWithoutWindow = "::close closing 0x0";

    private delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int GetDlgCtrlID(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr GetDlgItem(IntPtr hwnd, int id);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr hwnd, StringBuilder text, int max);
    [DllImport("user32.dll")] private static extern bool PostMessageW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageW(IntPtr hwnd, uint msg, IntPtr wParam, string lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(IntPtr hwnd, StringBuilder text, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowExW(uint exStyle, string cls, string title, uint style, int x, int y, int w, int h,
        IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hwnd, ref Int2 point);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Bounds rect);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(IntPtr dc, int x, int y);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
    [DllImport("user32.dll")] private static extern int GetMessageW(out Message msg, IntPtr hwnd, uint min, uint max);
    [DllImport("user32.dll")] private static extern IntPtr DispatchMessageW(in Message msg);

    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public IntPtr Hwnd;
        public uint Id;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int X;
        public int Y;
    }

    private static string Class(IntPtr h)
    {
        var cls = new StringBuilder(256);
        GetClassNameW(h, cls, cls.Capacity);
        return cls.ToString();
    }

    private static List<IntPtr> TopLevel()
    {
        var list = new List<IntPtr>();
        uint self = (uint)Environment.ProcessId;
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out uint pid);
            if (pid == self && IsWindowVisible(h))
                list.Add(h);
            return true;
        }, IntPtr.Zero);
        return list;
    }

    /// <summary>The file name field of a Win32 file dialog (edit control 1148 in the open dialog, 1001 in the save dialog).</summary>
    private static IntPtr FileNameEdit(IntPtr dialog)
    {
        var found = IntPtr.Zero;
        EnumChildWindows(dialog, (h, _) =>
        {
            if (Class(h) == "Edit" && GetDlgCtrlID(h) is 1148 or 1001)
            {
                found = h;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    /// <summary>Events of one element and the picked values, as text: S (selection), D(button,result), V(value).</summary>
    private sealed class Log
    {
        public readonly List<string> Parts = new();
        public readonly List<object> Selections = new();
        public double MaxPump;

        public string Seq => string.Join(" ", Parts);

        public void Add(IEnumerable<Rec> recs, uint handle)
        {
            foreach (var e in recs)
            {
                if (e.Handle != handle)
                    continue;
                if (e.Event == Protocol.EventId.DialogSelection)
                {
                    Parts.Add("S");
                    if (QmlEventDecoder.TryReadValue(e.Payload.AsSpan(4), e.ValueType, SpaceMapping.Default, out var v, out _))
                        Selections.Add(v);
                }
                else if (e.Event == Protocol.EventId.Dialog)
                    Parts.Add($"D({e.U32:X},{System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(e.Payload.AsSpan(4))})");
                else if (e.Event == Protocol.EventId.Value)
                    Parts.Add($"V({(e.Bool ? 1 : 0)})");
            }
        }
    }

    private sealed class Dialogs
    {
        public readonly Scenario S;
        public readonly Rig R;
        private uint _next = 1;

        public Dialogs(Scenario s)
        {
            S = s;
            R = new Rig(s, WindowTitle);
        }

        /// <summary>Creates an element of type with its setup commands; returns its id (handle = 100 + id).</summary>
        public uint Create(ushort type, Action<uint>? setup = null, bool dialog = true)
        {
            uint id = _next++;
            R.Cmd.Create(id, type);
            // Like the Reconciler: a system dialog takes the base style; a dialog Qt Quick draws follows it.
            if (dialog)
                VL.Qt.Styles.BaseStyle.Write(R.Cmd, id);
            setup?.Invoke(id);
            R.Cmd.Reparent(id, 0, 0);
            R.Cmd.Bind(id, 100 + id);
            R.Apply($"create {id}");
            R.Frame(3);
            return id;
        }

        public Log Frames(Log log, uint id, int frames)
        {
            for (int i = 0; i < frames; i++)
                Pump(log, id);
            return log;
        }

        private void Pump(Log log, uint id)
        {
            var sw = Stopwatch.StartNew();
            var recs = R.Frame(1);
            log.MaxPump = Math.Max(log.MaxPump, sw.Elapsed.TotalMilliseconds);
            log.Add(recs, 100 + id);
        }

        /// <summary>Opens the dialog and pumps until the platform's dialog window is there; returns it.</summary>
        public IntPtr OpenNative(uint id, Log log)
        {
            var before = TopLevel();
            R.Cmd.SetBool(id, Protocol.PropertyId.Value, true);
            R.Apply($"open {id}");
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 5000)
            {
                Pump(log, id);
                foreach (var h in TopLevel())
                    if (!before.Contains(h) && Class(h) == Win32DialogClass && GetDlgItem(h, IdOk) != IntPtr.Zero)
                    {
                        // The shell fills the dialog after it shows; a command before that is lost.
                        Frames(log, id, 20);
                        return h;
                    }
            }
            S.Check(false, $"element {id}: the platform's dialog appears");
            return IntPtr.Zero;
        }

        /// <summary>Opens the dialog and clicks its button once Qt Quick shows it; grabs the dialog window first into <paramref name="grab"/>
        /// (a PNG in the output folder) and returns its size in logical pixels.</summary>
        public Size2? OpenAndClick(uint id, int button, Log log, string? grab = null)
        {
            Size2? size = null;
            R.Cmd.SetBool(id, Protocol.PropertyId.Value, true);
            R.Apply($"open {id}");
            var sw = Stopwatch.StartNew();
            int rc = -1;
            int frames = 0;
            while (sw.ElapsedMilliseconds < 5000)
            {
                Pump(log, id);
                // A few frames more: the button is not where it ends up while the dialog's enter transition runs.
                if (++frames <= 20)
                    continue;
                if (grab != null && size == null
                    && NativeTest.vlqt_test_dialog_grab(R.W, Path.Combine(S.OutDir, grab), out int w, out int h, out int top, out float dpr) == 0)
                {
                    size = new Size2(w, h);
                    S.Info($"{grab}: {w} x {h} logical px, title bar {top} px, device pixel ratio {dpr}");
                }
                if ((rc = (int)NativeTest.vlqt_test_dialog_click(R.W, button)) == 0)
                    break;
            }
            // The hook clicks only a button the user sees: visible, inside the dialog window, not drawn transparent.
            S.Check(rc == 0, $"element {id}: button {button:X} of the dialog is visible and clicked ({rc}{(rc != 0 ? " " + Native.LastError() : "")})");
            return size;
        }

        /// <summary>Pumps until the close's EVENT_VALUE came, then a few frames more.</summary>
        public Log UntilClosed(uint id, Log log)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 5000 && !log.Seq.Contains("V("))
                Pump(log, id);
            return Frames(log, id, 5);
        }

        public void SetValueFalse(uint id)
        {
            // The host sets its channel back to false after a close by the user, as the node does.
            R.Cmd.SetBool(id, Protocol.PropertyId.Value, false);
            R.Apply($"value false {id}");
            R.Frame(3);
        }
    }

    private static string Paths(Log log)
        => string.Join(" | ", log.Selections.Select(o => o is Spread<string> sp ? string.Join(", ", sp) : o?.ToString()));

    private static bool SamePaths(Log log, params string[] expected)
        => log.Selections.Count == 1 && log.Selections[0] is Spread<string> sp && sp.Count == expected.Length
            && sp.Select(p => Path.GetFullPath(p)).SequenceEqual(expected.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);

    private static void Run(Scenario s)
    {
        if (!OperatingSystem.IsWindows())
        {
            // TODO: Linux (Qt's own dialogs in the window, no platform theme) is not driven yet.
            s.Skip("system dialogs: Windows only");
            return;
        }
        var dir = Path.Combine(Path.GetTempPath(), $"vlqt-dialogs-{Environment.ProcessId}");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "a.txt"), "a");
        File.WriteAllText(Path.Combine(dir, "b.txt"), "b");
        File.Delete(Path.Combine(dir, "saved.txt"));
        try
        {
            var d = new Dialogs(s);
            FileDialogs(d, dir);
            FolderDialog(d, dir);
            ColorDialog(d);
            FontDialog(d);
            MessageDialog(d);
            QuickChanges(d);
            ForeignDialogs(d);
            d.R.Finish();
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    private static void Platform(Dialogs d, uint id, string what, Action<IntPtr>? fill, int command, string expected, Func<Log, bool>? selection = null)
    {
        var log = new Log();
        var dlg = d.OpenNative(id, log);
        if (dlg == IntPtr.Zero)
            return;
        fill?.Invoke(dlg);
        PostMessageW(dlg, WmCommand, (IntPtr)command, GetDlgItem(dlg, command));
        d.UntilClosed(id, log);
        d.S.Check(log.Seq == expected, $"{what}: {expected} ({log.Seq})");
        if (selection != null)
            d.S.Check(selection(log), $"{what}: the selection ({Paths(log)})");
        d.S.Check(!IsWindow(dlg), $"{what}: the dialog window is gone");
        d.S.Check(log.MaxPump < 500, $"{what}: the frames go on while it is open (longest pump {log.MaxPump:0.0} ms)");
        d.SetValueFalse(id);
    }

    private static void FileDialogs(Dialogs d, string dir)
    {
        string a = Path.Combine(dir, "a.txt"), b = Path.Combine(dir, "b.txt"), saved = Path.Combine(dir, "saved.txt");
        // Save: the suggested name in the folder is taken as it is.
        uint save = d.Create(Protocol.ElementType.FileDialog, id =>
        {
            d.R.Cmd.SetI32(id, Protocol.PropertyId.FileMode, 2);
            d.R.Cmd.SetString(id, Protocol.PropertyId.CurrentFolder, dir);
            d.R.Cmd.SetString(id, Protocol.PropertyId.SelectedFile, "saved.txt");
        });
        Platform(d, save, "FileDialog save, accepted", null, IdOk, "S D(0,1) V(0)", log => SamePaths(log, saved));
        Platform(d, save, "FileDialog save, rejected", null, IdCancel, "D(0,2) V(0)");

        // Open: the file typed into the name field.
        uint open = d.Create(Protocol.ElementType.FileDialog, id => d.R.Cmd.SetString(id, Protocol.PropertyId.CurrentFolder, dir));
        Platform(d, open, "FileDialog open, accepted", dlg => SendMessageW(FileNameEdit(dlg), WmSetText, IntPtr.Zero, "a.txt"), IdOk,
            "S D(0,1) V(0)", log => SamePaths(log, a));
        Platform(d, open, "FileDialog open, rejected", dlg => SendMessageW(FileNameEdit(dlg), WmSetText, IntPtr.Zero, "b.txt"), IdCancel,
            "D(0,2) V(0)");

        // Open Multiple: two files in the name field.
        uint multi = d.Create(Protocol.ElementType.FileDialog, id =>
        {
            d.R.Cmd.SetI32(id, Protocol.PropertyId.FileMode, 1);
            d.R.Cmd.SetString(id, Protocol.PropertyId.CurrentFolder, dir);
        });
        Platform(d, multi, "FileDialog open multiple, accepted",
            dlg => SendMessageW(FileNameEdit(dlg), WmSetText, IntPtr.Zero, "\"a.txt\" \"b.txt\""), IdOk, "S D(0,1) V(0)",
            log => SamePaths(log, a, b));
    }

    private static void FolderDialog(Dialogs d, string dir)
    {
        uint id = d.Create(Protocol.ElementType.FolderDialog, i => d.R.Cmd.SetString(i, Protocol.PropertyId.CurrentFolder, dir));
        Platform(d, id, "FolderDialog, accepted", null, IdOk, "S D(0,1) V(0)", log => SamePaths(log, dir));
        Platform(d, id, "FolderDialog, rejected", null, IdCancel, "D(0,2) V(0)");
    }

    private static Size2? Quick(Dialogs d, uint id, string what, int button, string expected, Func<Log, bool>? selection = null, string? grab = null)
    {
        var log = new Log();
        var size = d.OpenAndClick(id, button, log, grab);
        d.UntilClosed(id, log);
        d.S.Check(log.Seq == expected, $"{what}: {expected} ({log.Seq})");
        if (selection != null)
            d.S.Check(selection(log), $"{what}: the selection ({string.Join(" | ", log.Selections)})");
        d.S.Check(NativeTest.vlqt_test_dialog_click(d.R.W, button) == Native.Result.NoData, $"{what}: the dialog window is gone");
        d.S.Check(log.MaxPump < 500, $"{what}: the frames go on while it is open (longest pump {log.MaxPump:0.0} ms)");
        d.SetValueFalse(id);
        return size;
    }

    private static void ColorDialog(Dialogs d)
    {
        var start = new Color4(0.25f, 0.5f, 0.75f, 1f);
        uint id = d.Create(Protocol.ElementType.ColorDialog, i => d.R.Cmd.SetColor(i, Protocol.PropertyId.Color, start.R, start.G, start.B, start.A));
        static bool Near(Color4 a, Color4 b) => Math.Abs(a.R - b.R) < 0.01f && Math.Abs(a.G - b.G) < 0.01f && Math.Abs(a.B - b.B) < 0.01f
            && Math.Abs(a.A - b.A) < 0.01f;
        Quick(d, id, "ColorDialog, accepted", Ok, "S D(0,1) V(0)", log => log.Selections.Count == 1 && log.Selections[0] is Color4 c && Near(c, start),
            "color-dialog.png");
        Quick(d, id, "ColorDialog, rejected", Cancel, "D(0,2) V(0)");
        EyeDropper(d, id);
    }

    /// <summary>The windows of any process that lie over the point of the screen (native pixels), from the top down to the one named last.</summary>
    private static string WindowsAt(Int2 point, IntPtr last)
    {
        const int dwmwaCloaked = 14;
        var list = new List<string>();
        EnumWindows((h, _) =>
        {
            GetWindowRect(h, out var r);
            if (IsWindowVisible(h) && point.X >= r.Left && point.X < r.Right && point.Y >= r.Top && point.Y < r.Bottom
                && !(DwmGetWindowAttribute(h, dwmwaCloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0))
            {
                GetWindowThreadProcessId(h, out uint pid);
                string process;
                try
                {
                    using var p = Process.GetProcessById((int)pid);
                    process = p.ProcessName;
                }
                catch (ArgumentException)
                {
                    process = "ended";
                }
                list.Add(h == last ? "the test window" : $"'{Class(h)}' of {process} ({r.Left}, {r.Top}, {r.Right}, {r.Bottom})");
            }
            return h != last;
        }, IntPtr.Zero);
        return string.Join(" > ", list);
    }

    private static Color4 ScreenColor(Int2 point)
    {
        var dc = GetDC(IntPtr.Zero);
        uint bgr = GetPixel(dc, point.X, point.Y);
        ReleaseDC(IntPtr.Zero, dc);
        return new Color4((bgr & 255) / 255f, (bgr >> 8 & 255) / 255f, (bgr >> 16 & 255) / 255f, 1);
    }

    /// <summary>
    /// The eye dropper of the ColorDialog (it works only because the dialog is not modal: a modal one blocked the events of the app's
    /// window, through which Qt's eye dropper takes the mouse): a red square in the corner of the app's window, clicked with the mouse
    /// of the window system after the eye dropper button; the color field takes the red the screen shows there. Cancel closes it.
    /// The eye dropper reads the screen, and a test run in the background opens its window behind the one the user works in: the test
    /// window lies on top of all others during the check, without taking the focus.
    /// </summary>
    private static void EyeDropper(Dialogs d, uint id)
    {
        const int at = 20;
        // SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE.
        const uint keepPlace = 0x13;
        IntPtr topmost = new(-1), notTopmost = new(-2);
        d.Create(Protocol.ElementType.Rectangle, i =>
        {
            d.R.Cmd.SetVec2(i, Protocol.PropertyId.Size, 2 * at, 2 * at);
            d.R.Cmd.SetColor(i, Protocol.PropertyId.Color, 1, 0, 0, 1);
        }, dialog: false);
        var window = TopLevel().Find(h => Title(h) == WindowTitle);
        var log = new Log();
        d.R.Cmd.SetBool(id, Protocol.PropertyId.Value, true);
        d.R.Apply("open for the eye dropper");
        d.Frames(log, id, 25);

        int pixels = (int)(at * GetDpiForWindow(window) / 96);
        var point = new Int2(pixels, pixels);
        ClientToScreen(window, ref point);
        static bool IsRed(float r, float g, float b) => Math.Abs(r - 1) < 0.02f && g < 0.02f && b < 0.02f;
        bool ScreenIsRed() => ScreenColor(point) is var c && IsRed(c.R, c.G, c.B);
        SetWindowPos(window, topmost, 0, 0, 0, 0, keepPlace);
        var sw = Stopwatch.StartNew();
        while (!ScreenIsRed() && sw.ElapsedMilliseconds < 5000)
            d.Frames(log, id, 1);
        var rgba = new float[8];
        string before = WindowsAt(point, window);
        var rc = NativeTest.vlqt_test_dialog_eyedropper(d.R.W, at, at, rgba);
        string after = WindowsAt(point, window);
        SetWindowPos(window, notTopmost, 0, 0, 0, 0, keepPlace);
        d.Frames(log, id, 3);
        string Rgb(int o) => string.Join(", ", rgba.Skip(o).Take(3).Select(v => v.ToString("0.00")));
        d.S.Check(rc == 0 && IsRed(rgba[0], rgba[1], rgba[2]) && IsRed(rgba[4], rgba[5], rgba[6]),
            $"ColorDialog: the eye dropper picks the red on the screen ({rc}, picked {Rgb(0)}, screen {Rgb(4)}; windows at the point before: {before}; "
            + $"after: {after})");
        d.S.Check(NativeTest.vlqt_test_dialog_click(d.R.W, Cancel) == 0, "ColorDialog: Cancel after the eye dropper");
        d.UntilClosed(id, log);
        d.SetValueFalse(id);
    }

    private static void FontDialog(Dialogs d)
    {
        uint id = d.Create(Protocol.ElementType.FontDialog, i =>
        {
            d.R.Cmd.SetString(i, Protocol.PropertyId.FontFamily, "Arial");
            d.R.Cmd.SetF32(i, Protocol.PropertyId.FontSize, 20);
        });
        Quick(d, id, "FontDialog, accepted", Ok, "S D(0,1) V(0)", log => log.Selections.Count == 1 && log.Selections[0] is VL.Qt.Elements.Font f
            && f.Family == "Arial" && Math.Abs(f.Size - 0.2f) < 0.005f, "font-dialog.png");
        Quick(d, id, "FontDialog, rejected", Cancel, "D(0,2) V(0)");
    }

    private static void MessageDialog(Dialogs d)
    {
        uint id = d.Create(Protocol.ElementType.MessageDialog, i =>
        {
            d.R.Cmd.SetString(i, Protocol.PropertyId.Text, "Accept?");
            d.R.Cmd.SetI32(i, Protocol.PropertyId.StandardButtons, Ok | Cancel);
        });
        Quick(d, id, "MessageDialog Ok", Ok, "D(400,1) V(0)", grab: "message-dialog.png");
        Quick(d, id, "MessageDialog Cancel", Cancel, "D(400000,2) V(0)");
        d.R.Cmd.SetI32(id, Protocol.PropertyId.StandardButtons, Yes | No);
        d.R.Apply("message yes/no");
        Quick(d, id, "MessageDialog Yes", Yes, "D(4000,1) V(0)");
        Quick(d, id, "MessageDialog No", No, "D(10000,2) V(0)");
    }

    /// <summary>
    /// SET VALUE false and DESTROY close an open dialog without events, also right after the open: in the same apply, in the next apply
    /// without a pump between, one pump and 30 pumps later. A native dialog closed before its window is visible closes once it is
    /// (type_system_dialogs.cpp: a close() before Qt had started the dialog's thread killed the process, a DESTROY after left the window
    /// open); the closes in the same apply and one pump after the open run DialogRounds times (default 2; VLQT_SMOKE_DIALOGROUNDS=20 for a
    /// thorough check). A native dialog comes up some hundred ms after the open, long after the close here, or never: no window right after
    /// the close says nothing. Each round waits until the thread Qt runs the dialog in has ended, so no dialog comes up in a later round.
    /// </summary>
    private static void QuickChanges(Dialogs d)
    {
        (ushort Type, string Name)[] types =
        {
            (Protocol.ElementType.FileDialog, "FileDialog"), (Protocol.ElementType.FolderDialog, "FolderDialog"),
            (Protocol.ElementType.ColorDialog, "ColorDialog"), (Protocol.ElementType.FontDialog, "FontDialog"),
            (Protocol.ElementType.MessageDialog, "MessageDialog"),
        };
        var before = TopLevel();
        bool Left() => TopLevel().Exists(h => !before.Contains(h));
        foreach (var (type, name) in types)
        {
            bool native = type is Protocol.ElementType.FileDialog or Protocol.ElementType.FolderDialog;
            foreach (bool destroy in new[] { false, true })
            {
                string how = destroy ? "DESTROY" : "SET VALUE false";
                foreach (int pumps in new[] { -1, 0, 1, 30 })
                {
                    int rounds = pumps is -1 or 1 ? SmokeParameters.DialogRounds : 1;
                    var failures = new List<string>();
                    for (int round = 0; round < rounds; round++)
                    {
                        uint id = d.Create(type);
                        var log = new Log();
                        int qtLog = QtHost.LogLength;
                        // Qt starts the thread in the first pump after the open; a DESTROY before that takes the start with it.
                        bool threadRuns = native && !(destroy && pumps < 1);
                        bool Closed() => !Left() && (!threadRuns || QtHost.LogSince(qtLog).Contains(DialogThreadEnd));
                        d.R.Cmd.SetBool(id, Protocol.PropertyId.Value, true);
                        if (pumps >= 0)
                        {
                            d.R.Apply($"{name} open");
                            d.Frames(log, id, pumps);
                        }
                        if (destroy)
                            d.R.Cmd.Destroy(id);
                        else
                            d.R.Cmd.SetBool(id, Protocol.PropertyId.Value, false);
                        d.R.Apply($"{name} {how}");
                        // Up to 5 s for a native dialog to come up and 5 s to close, as OpenNative and UntilClosed.
                        var sw = Stopwatch.StartNew();
                        d.Frames(log, id, 5);
                        bool closed;
                        while (!(closed = Closed()) && sw.ElapsedMilliseconds < (native ? 10000 : 5000))
                            d.Frames(log, id, 1);
                        if (log.Seq.Length != 0 || !closed)
                            failures.Add($"round {round}: events '{log.Seq}', closed {closed} after {sw.ElapsedMilliseconds} ms");
                        if (!destroy)
                        {
                            d.R.Cmd.Destroy(id);
                            d.R.Apply($"{name} destroy");
                        }
                    }
                    string when = pumps < 0 ? "in the apply that opens it" : $"{pumps} pumps after the open";
                    d.S.Check(failures.Count == 0,
                        $"{name}: {how} {when} ({rounds}x): no events, the window goes ({string.Join("; ", failures)})");
                }
            }
        }
    }

    /// <summary>
    /// A window of the Win32 dialog class that belongs to no element, on a thread of its own, as vvvv or another library shows one; it does
    /// not take the focus and stays open whatever is posted to it.
    /// </summary>
    private sealed class ForeignDialog : IDisposable
    {
        private readonly Thread _thread;
        private volatile int _closes;

        public ForeignDialog()
        {
            using var shown = new ManualResetEventSlim();
            _thread = new Thread(() =>
            {
                // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW; WS_POPUP | WS_VISIBLE | WS_CAPTION.
                Handle = CreateWindowExW(0x08000080, Win32DialogClass, "foreign dialog", 0x90C00000, 40, 40, 240, 80,
                    IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                shown.Set();
                while (GetMessageW(out var msg, IntPtr.Zero, 0, 0) > 0)
                {
                    if (msg.Id == WmClose)
                        _closes++;
                    else
                        DispatchMessageW(msg);
                }
                DestroyWindow(Handle);
            })
            { IsBackground = true, Name = "foreign dialog" };
            _thread.Start();
            shown.Wait();
        }

        public IntPtr Handle { get; private set; }

        /// <summary>How often the window was told to close (WM_CLOSE).</summary>
        public int Closes => _closes;

        public void Dispose()
        {
            PostMessageW(Handle, WmQuit, IntPtr.Zero, IntPtr.Zero);
            _thread.Join();
        }
    }

    private static string Title(IntPtr h)
    {
        var title = new StringBuilder(256);
        GetWindowTextW(h, title, title.Capacity);
        return title.ToString();
    }

    private static int DialogThreadEnds(int logStart) => QtHost.LogSince(logStart).Split(DialogThreadEnd).Length - 1;

    /// <summary>
    /// A native dialog closed before its window is visible closes its own window and no other dialog of the process: not one that belongs to
    /// no element and comes up in between, and not the dialog of another element of the same window.
    /// </summary>
    private static void ForeignDialogs(Dialogs d)
    {
        var before = TopLevel();
        List<IntPtr> New() => TopLevel().FindAll(h => !before.Contains(h) && Class(h) == Win32DialogClass);
        void Pump(Log log, uint id, Func<bool> until)
        {
            var sw = Stopwatch.StartNew();
            while (!until() && sw.ElapsedMilliseconds < 10000)
                d.Frames(log, id, 1);
            d.Frames(log, id, 10);
        }
        // What a failed check left open would fail the next one too.
        void CloseLeft(Log log, uint id)
        {
            New().ForEach(h => PostMessageW(h, WmClose, IntPtr.Zero, IntPtr.Zero));
            Pump(log, id, () => New().Count == 0);
        }

        foreach (var (type, name) in new[] { (Protocol.ElementType.FileDialog, "FileDialog"), (Protocol.ElementType.FolderDialog, "FolderDialog") })
        {
            foreach (bool destroy in new[] { false, true })
            {
                uint id = d.Create(type);
                var log = new Log();
                int qtLog = QtHost.LogLength;
                d.R.Cmd.SetBool(id, Protocol.PropertyId.Value, true);
                d.R.Apply($"{name} open");
                // SET VALUE false: the foreign dialog is up before the first poll after the open looks for the element's own window.
                // DESTROY: it comes up after that poll, before the own window (some hundred ms after the pump that starts its thread).
                if (destroy)
                    d.Frames(log, id, 1);
                using (var foreign = new ForeignDialog())
                {
                    if (!destroy)
                        d.Frames(log, id, 1);
                    if (destroy)
                        d.R.Cmd.Destroy(id);
                    else
                        d.R.Cmd.SetBool(id, Protocol.PropertyId.Value, false);
                    d.R.Apply($"{name} close beside a foreign dialog");
                    bool Own() => New().Exists(h => h != foreign.Handle);
                    Pump(log, id, () => DialogThreadEnds(qtLog) == 1 && !Own());
                    d.S.Check(IsWindowVisible(foreign.Handle) && foreign.Closes == 0 && DialogThreadEnds(qtLog) == 1 && !Own() && log.Seq.Length == 0,
                        $"{name}: {(destroy ? "DESTROY" : "SET VALUE false")} beside a foreign dialog closes its own window only "
                        + $"(foreign: {foreign.Closes} closes; own: thread ended {DialogThreadEnds(qtLog) == 1}, window left {Own()}; events '{log.Seq}')");
                    // The close waits for the own window: Qt's close() logs the window it closes, 0x0 before there is one.
                    if (!destroy)
                        d.S.Check(!QtHost.LogSince(qtLog).Contains(CloseWithoutWindow),
                            $"{name}: SET VALUE false does not take the foreign dialog for its own window");
                }
                CloseLeft(log, id);
                if (!destroy)
                {
                    d.R.Cmd.Destroy(id);
                    d.R.Apply($"{name} destroy");
                }
            }
        }

        foreach (bool destroyFirst in new[] { true, false })
        {
            uint a = d.Create(Protocol.ElementType.FileDialog, i => d.R.Cmd.SetString(i, Protocol.PropertyId.Title, "first"));
            uint b = d.Create(Protocol.ElementType.FileDialog, i => d.R.Cmd.SetString(i, Protocol.PropertyId.Title, "second"));
            var (gone, kept, keptTitle) = destroyFirst ? (a, b, "second") : (b, a, "first");
            var log = new Log();
            int qtLog = QtHost.LogLength;
            d.R.Cmd.SetBool(a, Protocol.PropertyId.Value, true);
            d.R.Cmd.SetBool(b, Protocol.PropertyId.Value, true);
            d.R.Apply("open two dialogs");
            d.Frames(log, kept, 1);
            d.R.Cmd.Destroy(gone);
            d.R.Apply("destroy one of two dialogs");
            Pump(log, kept, () => DialogThreadEnds(qtLog) == 1 && New().Count == 1);
            // The shell fills the dialog after it shows; a command before that is lost.
            d.Frames(log, kept, 20);
            var left = New();
            d.S.Check(left.Count == 1 && Title(left[0]) == keptTitle && log.Seq.Length == 0,
                $"two dialogs, DESTROY of the {(destroyFirst ? "first" : "second")}: the other one stays "
                + $"(left: {string.Join(", ", left.Select(Title))}; events '{log.Seq}')");
            foreach (var h in left)
                PostMessageW(h, WmCommand, (IntPtr)IdCancel, GetDlgItem(h, IdCancel));
            d.UntilClosed(kept, log);
            d.S.Check(log.Seq == "D(0,2) V(0)", $"two dialogs: the user closes the one that stays: D(0,2) V(0) ({log.Seq})");
            CloseLeft(log, kept);
            d.R.Cmd.Destroy(kept);
            d.R.Apply("destroy the other one");
        }
    }
}
