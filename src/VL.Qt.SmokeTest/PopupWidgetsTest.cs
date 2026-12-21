using NUnit.Framework;
using Stride.Core.Mathematics;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Qt;
using VL.Qt.Interop;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Wire;
using static Pixels;
using ClosePolicy = VL.Qt.Elements.ClosePolicy;
using Color = System.Drawing.Color;
using DialogButton = VL.Qt.Elements.DialogButton;
using Element = VL.Qt.Elements.Element;
using IElement = VL.Qt.Elements.IElement;
using QtDialogResult = VL.Qt.Elements.DialogResult;
using Rec = WidgetRec;
using Rig = WidgetRig;

// Popup, Dialog and the ToolTip handler: raw protocol against QtNative with the base style (protocol.md "Popup"), and the three C# nodes
// with channels against the same QtNative. What Qt does is read from the pixels and the events: Escape and a press outside close a popup
// or dialog according to CLOSE_POLICY and send EVENT_VALUE false, SET VALUE opens and closes and never echoes, a modal popup dims the window
// and blocks the item below, the popup follows its host and stays inside the window, the Dialog is centered, its standard buttons make the
// footer and every click is an EVENT_DIALOG record, the ToolTip shows after DELAY on hover and hides again. Animations run per frame
// (1/60 s) in the pump; the delay and timeout of the tooltip are timers on the wall clock. Grabs go to build/smoke/.
[TestFixture, NonParallelizable]
public static class PopupWidgetsTest
{
    /// <summary>Popup: SET VALUE, Escape and press outside by CLOSE_POLICY, follows its host, kept in the window, MODAL, children, ENABLED.</summary>
    [Test, Category("popup")]
    public static void Popup() => Scenario.Run(RunPopup);

    /// <summary>Dialog: centered, standard buttons and the footer, EVENT_DIALOG per click and close, CLOSE_POLICY, TITLE, MODAL, ENABLED.</summary>
    [Test, Category("dialog")]
    public static void Dialog() => Scenario.Run(RunDialog);

    /// <summary>ToolTip handler: shows after DELAY on hover, hides on leave and after TIMEOUT, EVENT_VALUE, SET VALUE does not echo, TEXT.</summary>
    [Test, Category("tooltip-handler")]
    public static void ToolTip() => Scenario.Run(RunToolTip);

    /// <summary>The C# nodes Popup, Dialog and ToolTip with channels against QtNative: Open (author Qt), Result and Clicked Button of every click.</summary>
    [Test, Category("popup-nodes")]
    public static void Nodes() => Scenario.Run(RunNodes);

    private const int KeyEscape = 0x01000000;
    private const int PolicyEscape = 0x10, PolicyPress = 0x01;
    private const int ButtonOk = 0x400, ButtonCancel = 0x400000, ButtonApply = 0x2000000;
    private const int DoubleClickGapMs = 600;

    private static readonly (int R, int G, int B)[] Colors =
    {
        (0xE0, 0x40, 0x40), (0x40, 0xC0, 0x40), (0x40, 0x60, 0xE0),
    };

    // The panel is the Frame colour 0x383838, the dimming of a modal popup the Track colour 0x2A2A2A, the border 0x505050.
    private static bool IsPanel(Color c) => Near(c, 0x38, 0x38, 0x38, 5);
    private static bool IsDim(Color c) => Near(c, 0x2A, 0x2A, 0x2A, 4);
    private static bool NotBg(Color c) => !IsBg(c);
    private static bool NotDim(Color c) => !IsDim(c);

    private static string S(IEnumerable<Rec> recs) => string.Join("; ", System.Linq.Enumerable.Select(recs, r => r.Describe()));

    private static List<Rec> Values(IEnumerable<Rec> recs, uint handle)
        => System.Linq.Enumerable.ToList(System.Linq.Enumerable.Where(recs, r => r.Event == Protocol.EventId.Value && r.Handle == handle));

    private static int Clicks(IEnumerable<Rec> recs, uint handle)
    {
        int n = 0;
        foreach (var r in recs)
            if (r.Event == Protocol.EventId.Click && r.Handle == handle)
                n += (int)r.U32;
        return n;
    }

    /// <summary>The Dialog and Value records of one element in order, one token each: <c>D(button hex,result)</c> and <c>V(0|1)</c>.</summary>
    private static string Seq(IEnumerable<Rec> recs, uint handle)
    {
        var parts = new List<string>();
        foreach (var e in recs)
        {
            if (e.Handle != handle)
                continue;
            if (e.Event == Protocol.EventId.Dialog)
                parts.Add($"D({e.U32:X},{BinaryPrimitives.ReadUInt32LittleEndian(e.Payload.AsSpan(4))})");
            else if (e.Event == Protocol.EventId.Value)
                parts.Add($"V({(e.Bool ? 1 : 0)})");
        }
        return string.Join(" ", parts);
    }

    private static int FirstX(Bitmap a, int y, Func<Color, bool> hit)
    {
        for (int x = 0; x < Width; x++)
            if (hit(Px(a, x, y)))
                return x;
        return -1;
    }

    private static int LastX(Bitmap a, int y, Func<Color, bool> hit)
    {
        for (int x = Width - 1; x >= 0; x--)
            if (hit(Px(a, x, y)))
                return x;
        return -1;
    }

    private static int FirstY(Bitmap a, int x, Func<Color, bool> hit)
    {
        for (int y = 0; y < Height; y++)
            if (hit(Px(a, x, y)))
                return y;
        return -1;
    }

    private static int LastY(Bitmap a, int x, Func<Color, bool> hit)
    {
        for (int y = Height - 1; y >= 0; y--)
            if (hit(Px(a, x, y)))
                return y;
        return -1;
    }

    /// <summary>Count of pixels of a region that are not the window background (text and tip shapes).</summary>
    private static int Lit(Bitmap a, int x0, int y0, int x1, int y1)
    {
        int n = 0;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (NotBg(Px(a, x, y)))
                    n++;
        return n;
    }

    /// <summary>Count of light pixels (the 0xE0E0E0 text colour) of a region.</summary>
    private static int Bright(Bitmap a, int x0, int y0, int x1, int y1)
    {
        int n = 0;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var c = Px(a, x, y);
                if (c.R > 0xB0 && c.G > 0xB0 && c.B > 0xB0)
                    n++;
            }
        return n;
    }

    /// <summary>
    /// The centres of the footer buttons of a dialog, left to right: a button has a 1 px border (0x505050, lighter than the panel) at its left
    /// and right edge that is as high as the button, so the columns with a long run of non-panel colour in the lower part of the dialog are
    /// the edges, in pairs (text strokes are shorter; the grab is scaled, so an edge may be blended and only lighter than the panel).
    /// </summary>
    private static List<(int X, int Y)> FindButtons(Bitmap a, int left, int right, int bottom)
    {
        var lines = new List<(int X, int Y)>();
        for (int x = left; x <= right; x++)
        {
            int n = 0, sumY = 0;
            for (int y = bottom - 60; y <= bottom; y++)
            {
                var c = Px(a, x, y);
                if (Math.Abs(c.R - 0x38) >= 8 && Math.Abs(c.G - c.R) <= 4)
                {
                    n++;
                    sumY += y;
                }
            }
            if (n >= 18)
                lines.Add((x, sumY / n));
        }
        var edges = new List<(int X, int Y)>();
        foreach (var l in lines)
            if (edges.Count == 0 || l.X - edges[edges.Count - 1].X > 2)
                edges.Add(l);
        var centres = new List<(int X, int Y)>();
        for (int i = 0; i + 1 < edges.Count; i += 2)
            centres.Add(((edges[i].X + edges[i + 1].X) / 2, edges[i].Y));
        return centres;
    }

    // --- building blocks ---

    /// <summary>A host (Popup, Dialog, Drawer) with the base style, a handle and a place; <paramref name="autoSize"/> off: w x h is its size.</summary>
    private static void Host(Rig r, uint id, ushort type, uint handle, float x, float y, float w, float h, uint parent, uint order, bool autoSize)
    {
        r.Cmd.Create(id, type);
        VL.Qt.Styles.BaseStyle.Write(r.Cmd, id); // like the Reconciler
        r.Cmd.SetBool(id, Protocol.PropertyId.AutoSize, autoSize);
        r.Cmd.SetPlace(id, x, y, w, h);
        r.Cmd.Reparent(id, parent, order);
        r.Cmd.Bind(id, handle);
    }

    /// <summary>A Rectangle of <see cref="Colors"/>[<paramref name="color"/>] at (x, y) of its host.</summary>
    private static void Box(Rig r, uint id, uint parent, uint index, float x, float y, float w, float h, int color)
    {
        r.Cmd.Create(id, Protocol.ElementType.Rectangle);
        r.Cmd.SetPlace(id, x, y, w, h);
        var c = Colors[color];
        r.Cmd.SetColor(id, Protocol.PropertyId.Color, c.R / 255f, c.G / 255f, c.B / 255f, 1);
        r.Cmd.Reparent(id, parent, index);
    }

    /// <summary>A Button inside a host, with a handle for its clicks.</summary>
    private static void ChildButton(Rig r, uint id, uint parent, uint index, uint handle, float x, float y, float w, float h, string text)
    {
        r.Cmd.Create(id, Protocol.ElementType.Button);
        VL.Qt.Styles.BaseStyle.Write(r.Cmd, id);
        r.Cmd.SetBool(id, Protocol.PropertyId.AutoSize, false);
        r.Cmd.SetPlace(id, x, y, w, h);
        r.Cmd.SetString(id, Protocol.PropertyId.Text, text);
        r.Cmd.Reparent(id, parent, index);
        r.Cmd.Bind(id, handle);
    }

    private static void Orange(Rig r, uint id, float x, float y, float w, float h)
    {
        r.Cmd.Create(id, Protocol.ElementType.Rectangle);
        r.Cmd.SetPlace(id, x, y, w, h);
        r.Cmd.SetColor(id, Protocol.PropertyId.Color, 1, 0.6f, 0, 1);
        r.Cmd.Reparent(id, 0, 0);
    }

    // --- Popup ---

    // Popup at (100, 100), 200 x 120 (AutoSize off); padding 8 / 4, so the content starts at (108, 104): a green box (10, 10, 60, 40) and a
    // button (10, 60, 100, 30). The free interior is at (hostX + 160, hostY + 30). An orange block at (300, 400, 200, 150) shows the dimming
    // and a button at (550, 100, 120, 40) lies behind a modal popup.
    private static void RunPopup(Scenario s)
    {
        const uint P = 1, Back = 2, Btn = 3, Kid = 4, KidBtn = 5, G = 6, P2 = 7, HP = 300, HBtn = 301, HKid = 302, HP2 = 303;
        var r = new Rig(s, "VL.Qt popup test");
        Orange(r, Back, 300, 400, 200, 150);
        r.Widget(Btn, Protocol.ElementType.Button, HBtn, 550, 100, 120, 40, "Behind", 1);
        Host(r, P, Protocol.ElementType.Popup, HP, 100, 100, 200, 120, 0, 2, false);
        Box(r, Kid, P, 0, 10, 10, 60, 40, 1);
        ChildButton(r, KidBtn, P, 1, HKid, 10, 60, 100, 30, "Inner");
        r.Apply("popup create");
        r.Away();
        var events = new List<Rec>();
        events.AddRange(r.Frame(5));

        Bitmap Grab() => s.Grab(r.W, "popup.png");
        bool PanelAt(int x, int y)
        {
            using var a = Grab();
            return IsPanel(Px(a, x, y));
        }
        // The popup at the host (hx, hy) shows: its free interior is panel colour.
        bool Shown(int hx, int hy) => PanelAt(hx + 160, hy + 30);
        void Set(bool open)
        {
            r.Cmd.SetBool(P, Protocol.PropertyId.Value, open);
            r.Apply($"popup value {open}");
            events.AddRange(r.Frame(10));
        }
        void Policy(int bits)
        {
            r.Cmd.SetI32(P, Protocol.PropertyId.ClosePolicy, bits);
            r.Apply($"popup close policy {bits:X}");
        }
        void Key()
        {
            r.Key(KeyEscape);
            events.AddRange(r.Frame(10));
        }
        void Press(float x, float y)
        {
            r.Click(x, y);
            events.AddRange(r.Frame(10));
        }
        string Closed() => Seq(events, HP);

        s.Check(!Shown(100, 100) && Seq(events, HP) == "", $"start: VALUE false, nothing shown, no event ({S(events)})");

        // SET VALUE opens (the content is in it) and closes, and never echoes.
        events.Clear();
        Set(true);
        using (var a = Grab())
        {
            s.Check(IsPanel(Px(a, 260, 130)), $"SET VALUE true: the popup shows at its host ({Px(a, 260, 130)})");
            s.Check(Near(Px(a, 148, 134), 0x40, 0xC0, 0x40), $"the content is in the popup: the green box ({Px(a, 148, 134)})");
            s.Check(IsBg(Px(a, 400, 300)) && IsOrange(Px(a, 400, 475)), "a popup is not modal by default: no dimming");
        }
        var m = r.Measured(HP);
        s.Check(m is { } size && Math.Abs(size.W - 200) < 1 && Math.Abs(size.H - 120) < 1, $"EVENT_MEASURED is the size of the popup ({m})");
        Set(false);
        s.Check(!Shown(100, 100), "SET VALUE false: closed");
        s.Check(Closed() == "", $"SET VALUE does not echo ({S(events)})");

        // Escape and a press outside close it by the default policy and send false; SET VALUE true opens it again afterwards.
        events.Clear();
        Set(true);
        Key();
        s.Check(Closed() == "V(0)" && !Shown(100, 100), $"Escape closes the popup and sends false ({S(events)})");
        events.Clear();
        Set(true);
        s.Check(Shown(100, 100), "SET VALUE true after a user close opens it again");
        events.Clear();
        Press(600, 400);
        s.Check(Closed() == "V(0)" && !Shown(100, 100), $"a press outside closes the popup and sends false ({S(events)})");
        events.Clear();

        // CLOSE_POLICY: none closes by itself, Escape only, press outside only. Only SET VALUE closes with none.
        Policy(0);
        Set(true);
        events.Clear();
        Key();
        Press(600, 400);
        s.Check(Closed() == "" && Shown(100, 100), $"CLOSE_POLICY none: Escape and a press outside close nothing ({S(events)})");
        Set(false);
        s.Check(!Shown(100, 100) && Closed() == "", $"CLOSE_POLICY none: SET VALUE false closes without an event ({S(events)})");
        events.Clear();
        Policy(PolicyEscape);
        Set(true);
        events.Clear();
        Press(600, 400);
        s.Check(Closed() == "" && Shown(100, 100), $"CLOSE_POLICY Escape only: a press outside closes nothing ({S(events)})");
        Key();
        s.Check(Closed() == "V(0)" && !Shown(100, 100), $"CLOSE_POLICY Escape only: Escape closes it ({S(events)})");
        events.Clear();
        Policy(PolicyPress);
        Set(true);
        events.Clear();
        Key();
        s.Check(Closed() == "" && Shown(100, 100), $"CLOSE_POLICY press outside only: Escape closes nothing ({S(events)})");
        Press(600, 400);
        s.Check(Closed() == "V(0)" && !Shown(100, 100), $"CLOSE_POLICY press outside only: a press outside closes it ({S(events)})");
        events.Clear();
        Policy(0x11);
        r.Cmd.SetI32(P, Protocol.PropertyId.ClosePolicy, 0x100);
        var rc = Native.Apply(r.W, r.Cmd.EndFrame());
        r.Cmd.Clear();
        s.Check(rc != 0, "CLOSE_POLICY with another bit (0x100) is refused");

        // Children: a press on the button inside the popup reaches it and does not close the popup.
        Set(true);
        events.Clear();
        Press(168, 179);
        s.Check(Clicks(events, HKid) == 1 && Seq(events, HP) == "" && Shown(100, 100), $"a button in the popup is clickable and the popup stays open ({S(events)})");
        events.Clear();

        // The popup follows the host: its top left lies at the host's top left, after a move of the host and in the same frame count.
        foreach (var (hx, hy) in new[] { (300, 250), (50, 300), (100, 100) })
        {
            r.Cmd.SetPlace(P, hx, hy, 200, 120);
            r.Apply($"popup host to {hx},{hy}");
            events.AddRange(r.Frame(2));
            using var a = Grab();
            int left = FirstX(a, hy + 110, NotBg), top = FirstY(a, hx + 160, NotBg);
            s.Check(Math.Abs(left - hx) <= 1 && Math.Abs(top - hy) <= 1, $"the popup follows its host to ({hx}, {hy}): top left at ({left}, {top})");
        }

        // The popup stays inside the window: a host at the bottom right corner moves it to 600..800 x 480..600, and the host's own place returns.
        r.Cmd.SetPlace(P, 700, 500, 200, 120);
        r.Apply("popup host at the corner");
        events.AddRange(r.Frame(3));
        using (var a = Grab())
        {
            int left = FirstX(a, 590, NotBg), top = FirstY(a, 780, NotBg), right = LastX(a, 590, NotBg), bottom = LastY(a, 780, NotBg);
            s.Check(Math.Abs(left - 600) <= 1 && Math.Abs(top - 480) <= 1 && right >= 797 && bottom >= 597,
                $"the popup is kept inside the window: x {left}..{right}, y {top}..{bottom} (expected 600..800, 480..600)");
        }
        r.Cmd.SetPlace(P, 100, 100, 200, 120);
        r.Apply("popup host back");
        events.AddRange(r.Frame(3));
        using (var a = Grab())
        {
            int left = FirstX(a, 210, NotBg);
            s.Check(Math.Abs(left - 100) <= 1, $"after the corner the popup is at its host again ({left})");
        }
        s.Check(Seq(events, HP) == "", $"moving the host sends no event ({S(events)})");
        events.Clear();

        // MODAL: modeless (default) does not dim, a press outside goes on to the button below; modal dims, the press does not reach the button.
        Set(false);
        Set(true);
        using (var a = Grab())
            s.Check(IsOrange(Px(a, 400, 475)) && IsBg(Px(a, 610, 80)), "MODAL off: the window is not dimmed");
        events.Clear();
        Press(610, 120);
        s.Check(Clicks(events, HBtn) == 1 && Closed() == "V(0)" && !Shown(100, 100), $"MODAL off: the press outside closes it and clicks the button below ({S(events)})");
        events.Clear();
        r.Cmd.SetBool(P, Protocol.PropertyId.Modal, true);
        r.Apply("popup modal");
        Set(true);
        using (var a = Grab())
            s.Check(IsDim(Px(a, 400, 475)) && IsDim(Px(a, 610, 80)), $"MODAL on: the window is dimmed ({Px(a, 400, 475)}, {Px(a, 610, 80)})");
        events.Clear();
        Press(610, 120);
        s.Check(Clicks(events, HBtn) == 0 && Closed() == "V(0)" && !Shown(100, 100), $"MODAL on: the press closes it, the button below does not get it ({S(events)})");
        using (var a = Grab())
            s.Check(IsOrange(Px(a, 400, 475)), "MODAL on: the dimming is gone with the popup");
        events.Clear();
        Press(610, 120);
        s.Check(Clicks(events, HBtn) == 1, $"after the modal popup closed the button works again ({S(events)})");
        events.Clear();
        Set(true);
        events.Clear();
        Press(168, 179);
        s.Check(Clicks(events, HKid) == 1 && Shown(100, 100), $"MODAL on: the button inside the popup is clickable ({S(events)})");
        events.Clear();
        r.Cmd.SetBool(P, Protocol.PropertyId.Modal, false);
        r.Apply("popup not modal");
        events.AddRange(r.Frame(3));

        // ENABLED off: the content takes no input.
        r.Cmd.SetBool(P, Protocol.PropertyId.Enabled, false);
        r.Apply("popup disabled");
        events.AddRange(r.Frame(3));
        events.Clear();
        Press(168, 179);
        s.Check(Clicks(events, HKid) == 0, $"ENABLED off: the button in the popup does not react ({S(events)})");
        r.Cmd.SetBool(P, Protocol.PropertyId.Enabled, true);
        r.Apply("popup enabled");
        events.Clear();
        Set(false);
        Set(true);

        // SET VALUE true while the popup is closing (the frame after Escape): it is open at the end, and the user's close was reported once.
        events.Clear();
        r.Key(KeyEscape);
        events.AddRange(r.Frame(1));
        r.Cmd.SetBool(P, Protocol.PropertyId.Value, true);
        r.Apply("popup value true while closing");
        events.AddRange(r.Frame(40));
        s.Check(Shown(100, 100), "SET VALUE true during the closing: open at the end");
        s.Check(Closed() == "V(0)", $"the close by Escape was reported once ({S(events)})");
        events.Clear();

        // DESTROY of an open popup: gone, no event.
        r.Cmd.Destroy(P);
        r.Apply("popup destroy");
        events.AddRange(r.Frame(10));
        s.Check(!Shown(100, 100) && Closed() == "", $"DESTROY of an open popup: gone without an event ({S(events)})");

        // In a Group: the popup follows the group when it moves, a hidden group does not close it, DESTROY of the group removes it.
        r.Cmd.Create(G, Protocol.ElementType.Group);
        r.Cmd.SetPlace(G, 0, 0, 0, 0);
        r.Cmd.Reparent(G, 0, 3);
        Host(r, P2, Protocol.ElementType.Popup, HP2, 200, 50, 100, 60, G, 0, false);
        r.Cmd.SetBool(P2, Protocol.PropertyId.Value, true);
        r.Apply("group with a popup");
        events.AddRange(r.Frame(10));
        s.Check(PanelAt(250, 80), "a popup in a Group shows at the place the group gives it");
        r.Cmd.SetPlace(G, 150, 200, 0, 0);
        r.Apply("group moves");
        events.AddRange(r.Frame(2));
        using (var a = Grab())
        {
            int left = FirstX(a, 280, NotBg), top = FirstY(a, 400, NotBg);
            s.Check(Math.Abs(left - 350) <= 1 && Math.Abs(top - 250) <= 1 && IsBg(Px(a, 250, 80)),
                $"the popup follows the moved group: top left at ({left}, {top}), expected (350, 250)");
        }
        r.Cmd.SetBool(G, Protocol.PropertyId.Visible, false);
        r.Apply("group hidden");
        events.AddRange(r.Frame(5));
        s.Check(Seq(events, HP2) == "", $"a hidden group does not close the popup ({S(events)})");
        s.Check(PanelAt(400, 280), "the popup of a hidden group stays as VALUE says");
        r.Cmd.Destroy(G);
        r.Apply("group destroy");
        events.AddRange(r.Frame(10));
        s.Check(!PanelAt(400, 280) && Seq(events, HP2) == "", $"DESTROY of the group removes its open popup without an event ({S(events)})");

        // RESET with an open popup.
        Host(r, P, Protocol.ElementType.Popup, HP, 100, 100, 200, 120, 0, 2, false);
        r.Cmd.SetBool(P, Protocol.PropertyId.Value, true);
        r.Apply("popup again");
        events.AddRange(r.Frame(10));
        r.Cmd.ResetScene();
        r.Apply("popup reset");
        events.AddRange(r.Frame(10));
        s.Check(!Shown(100, 100) && Seq(events, HP) == "", $"RESET removes an open popup without an event ({S(events)})");

        // In a Column at (20, 420): a red box 300 x 30, the popup (200 x 120) and a green box 300 x 30. The host takes no space, so the green
        // box lies right below the red one (y 450), also while the popup is open; the popup stands at the host's origin (20, 450).
        const uint Col = 8, Above = 9, P3 = 10, Below = 11, P4 = 12, HP3 = 304, HP4 = 305;
        r.Cmd.Create(Col, Protocol.ElementType.Column);
        r.Cmd.SetPlace(Col, 20, 420, 0, 0);
        r.Cmd.Reparent(Col, 0, 0);
        Box(r, Above, Col, 0, 0, 0, 300, 30, 0);
        Host(r, P3, Protocol.ElementType.Popup, HP3, 0, 0, 200, 120, Col, 1, false);
        Box(r, Below, Col, 2, 0, 0, 300, 30, 1);
        r.Apply("popup in a column");
        events.AddRange(r.Frame(5));
        bool IsGreen(Color c) => Near(c, 0x40, 0xC0, 0x40);
        int BelowTop()
        {
            using var a = Grab();
            return FirstY(a, 290, IsGreen);
        }
        int closedTop = BelowTop();
        s.Check(Math.Abs(closedTop - 450) <= 1, $"a closed popup in a Column takes no space: the next sibling at y {closedTop} (expected 450)");
        r.Cmd.SetBool(P3, Protocol.PropertyId.Value, true);
        r.Apply("popup in a column opens");
        events.AddRange(r.Frame(10));
        int openTop = BelowTop();
        s.Check(openTop == closedTop, $"opening the popup moves no sibling in the Column: y {openTop} (was {closedTop})");
        using (var a = Grab())
        {
            // The first panel-coloured pixel lies inside the border (up to 2 px).
            int left = FirstX(a, 520, IsPanel), top = FirstY(a, 120, IsPanel);
            s.Check(left >= 20 && left <= 23 && top >= 450 && top <= 453, $"the popup stands at its slot in the Column: top left at ({left}, {top}), expected (20, 450)");
        }

        // ANCHOR Center: the popup's centre lies at the host's origin (400, 300), so its top left at (300, 240).
        Host(r, P4, Protocol.ElementType.Popup, HP4, 400, 300, 200, 120, 0, 1, false);
        r.Cmd.SetI32(P4, Protocol.PropertyId.Anchor, 0x84);
        r.Cmd.SetBool(P4, Protocol.PropertyId.Value, true);
        r.Apply("popup anchored at its centre");
        events.AddRange(r.Frame(10));
        using (var a = Grab())
        {
            int left = FirstX(a, 300, NotBg), top = FirstY(a, 400, NotBg);
            s.Check(Math.Abs(left - 300) <= 1 && Math.Abs(top - 240) <= 1, $"ANCHOR Center: the popup's top left at ({left}, {top}), expected (300, 240)");
        }
        r.Finish();
    }

    // --- Dialog ---

    // Dialog 300 x 180 (AutoSize off), centered in the 800 x 600 window: x 250..550, y 210..390. Content (padding 8 / 4): a green box
    // (10, 10, 60, 40). The footer is Qt's DialogButtonBox, its buttons are found by their borders.
    private static void RunDialog(Scenario s)
    {
        const uint D = 1, Back = 2, Btn = 3, Kid = 4, HD = 400, HBtn = 401;
        var r = new Rig(s, "VL.Qt dialog test");
        Orange(r, Back, 300, 400, 200, 150);
        r.Widget(Btn, Protocol.ElementType.Button, HBtn, 550, 100, 120, 40, "Behind", 1);
        Host(r, D, Protocol.ElementType.Dialog, HD, 0, 0, 300, 180, 0, 2, false);
        Box(r, Kid, D, 0, 10, 10, 60, 40, 1);
        r.Apply("dialog create");
        r.Away();
        var events = new List<Rec>();
        events.AddRange(r.Frame(5));

        Bitmap Grab() => s.Grab(r.W, "dialog.png");
        bool DimmedAt(int x, int y)
        {
            using var a = Grab();
            return IsDim(Px(a, x, y));
        }
        bool Shown() => DimmedAt(100, 100);
        void Set(bool open)
        {
            r.Cmd.SetBool(D, Protocol.PropertyId.Value, open);
            r.Apply($"dialog value {open}");
            events.AddRange(r.Frame(10));
        }
        void Policy(int bits)
        {
            r.Cmd.SetI32(D, Protocol.PropertyId.ClosePolicy, bits);
            r.Apply($"dialog close policy {bits:X}");
        }
        void Buttons(int bits)
        {
            r.Cmd.SetI32(D, Protocol.PropertyId.StandardButtons, bits);
            r.Apply($"dialog standard buttons {bits:X}");
            events.AddRange(r.Frame(10));
        }
        void Key()
        {
            r.Key(KeyEscape);
            events.AddRange(r.Frame(10));
        }
        void Press(float x, float y)
        {
            r.Click(x, y);
            events.AddRange(r.Frame(10));
        }
        // The buttons of the footer left to right, found on the grab of the 300 x 180 dialog (or at the measured size).
        List<(int X, int Y)> Bar(float w = 300, float h = 180)
        {
            r.Away();
            using var a = s.Grab(r.W, "dialog-bar.png");
            return FindButtons(a, (int)(400 - w / 2) + 3, (int)(400 + w / 2) - 3, (int)(300 + h / 2) - 2);
        }
        string Got() => Seq(events, HD);

        s.Check(!Shown() && Got() == "", "start: VALUE false, nothing shown, no event");

        // Open: centered, modal (dims the window), the content in it, the default buttons Ok and Cancel in the footer.
        Set(true);
        using (var a = Grab())
        {
            int left = FirstX(a, 300, NotDim), right = LastX(a, 300, NotDim), top = FirstY(a, 256, NotDim), bottom = LastY(a, 256, NotDim);
            s.Check(Math.Abs((left + right) / 2 - 400) <= 2 && Math.Abs((top + bottom) / 2 - 300) <= 2,
                $"the dialog is centered in the window: x {left}..{right}, y {top}..{bottom}");
            s.Check(Math.Abs(right - left + 1 - 300) <= 2 && Math.Abs(bottom - top + 1 - 180) <= 2, $"SIZE is the whole dialog: {right - left + 1} x {bottom - top + 1}");
            s.Check(IsDim(Px(a, 100, 100)) && IsDim(Px(a, 400, 475)), $"MODAL (default true): the window is dimmed ({Px(a, 100, 100)}, {Px(a, 400, 475)})");
            s.Check(Near(Px(a, 298, 244), 0x40, 0xC0, 0x40), $"the content is in the dialog ({Px(a, 298, 244)})");
        }
        s.Check(Got() == "", $"SET VALUE does not echo ({S(events)})");
        var bar = Bar();
        s.Check(bar.Count == 2, $"the default Ok | Cancel makes a footer with two buttons ({bar.Count})");

        // Which button is left depends on the platform; a click on each tells, and gives Ok -> Accepted and Cancel -> Rejected.
        // Every closing click is followed by false.
        events.Clear();
        if (bar.Count == 2)
        {
            Press(bar[0].X, bar[0].Y);
            var first = Got();
            bool leftIsOk = first == "D(400,1) V(0)";
            s.Check(leftIsOk || first == "D(400000,2) V(0)", $"the left button: Ok -> accepted or Cancel -> rejected, then false ({first})");
            s.Check(!Shown(), "a closing button closes the dialog");
            events.Clear();
            Set(true);
            events.Clear();
            bar = Bar();
            Press(bar[1].X, bar[1].Y);
            s.Check(Got() == (leftIsOk ? "D(400000,2) V(0)" : "D(400,1) V(0)"), $"the right button is the other one of Ok and Cancel ({Got()})");
        }
        events.Clear();

        // ENABLED off: the buttons take no input.
        Set(true);
        events.Clear();
        bar = Bar();
        r.Cmd.SetBool(D, Protocol.PropertyId.Enabled, false);
        r.Apply("dialog disabled");
        events.AddRange(r.Frame(5));
        if (bar.Count == 2)
            Press(bar[0].X, bar[0].Y);
        bool stillThere;
        using (var a = Grab())
            stillThere = !IsBg(Px(a, 400, 300)); // a disabled dialog is drawn with the Disabled colours (panel 0x2E2E2E, dimming 0x262626)
        s.Check(Got() == "" && stillThere, $"ENABLED off: a click on a button does nothing ({S(events)})");
        r.Cmd.SetBool(D, Protocol.PropertyId.Enabled, true);
        r.Apply("dialog enabled");
        events.AddRange(r.Frame(5));
        events.Clear();

        // Apply keeps the dialog open and is a record each time, also the same button twice in a row (in one poll and in two).
        Buttons(ButtonApply);
        bar = Bar();
        s.Check(bar.Count == 1, $"Apply alone: one button ({bar.Count})");
        if (bar.Count == 1)
        {
            events.Clear();
            r.Click(bar[0].X, bar[0].Y);
            Thread.Sleep(DoubleClickGapMs);
            r.Click(bar[0].X, bar[0].Y);
            events.AddRange(r.Frame(10));
            s.Check(Got() == "D(2000000,0) D(2000000,0)" && Shown(), $"Apply twice before one poll: two records, the dialog stays open ({Got()})");
            events.Clear();
            Press(bar[0].X, bar[0].Y);
            Thread.Sleep(DoubleClickGapMs);
            Press(bar[0].X, bar[0].Y);
            s.Check(Got() == "D(2000000,0) D(2000000,0)" && Shown(), $"Apply twice in two polls: two records ({Got()})");
        }
        events.Clear();

        // Ok | Apply | Cancel: Apply leaves it open, Ok and Cancel close it with their result. Each button once, found by its record.
        Buttons(ButtonOk | ButtonApply | ButtonCancel);
        bar = Bar();
        s.Check(bar.Count == 3, $"Ok | Apply | Cancel: three buttons ({bar.Count})");
        var seen = new HashSet<string>();
        for (int i = 0; i < bar.Count; i++)
        {
            events.Clear();
            Press(bar[i].X, bar[i].Y);
            var q = Got();
            seen.Add(q);
            if (q.EndsWith("V(0)"))
            {
                events.Clear();
                Set(true);
                events.Clear();
                bar = Bar();
            }
        }
        s.Check(seen.SetEquals(new[] { "D(400,1) V(0)", "D(400000,2) V(0)", "D(2000000,0)" }),
            $"Ok -> (Ok, accepted) then false, Cancel -> (Cancel, rejected) then false, Apply -> (Apply, none) and no close ({string.Join(" | ", seen)})");
        s.Check(Shown(), "the dialog is open after Apply and the reopen");
        events.Clear();

        // Escape and a press outside: (none, rejected), then false.
        Key();
        s.Check(Got() == "D(0,2) V(0)" && !Shown(), $"Escape: a record (no button, rejected) and false ({Got()})");
        events.Clear();
        Set(true);
        events.Clear();
        Press(100, 100);
        s.Check(Got() == "D(0,2) V(0)" && !Shown(), $"a press outside: a record (no button, rejected) and false ({Got()})");
        events.Clear();

        // CLOSE_POLICY: none, Escape only, press outside only.
        Policy(0);
        Set(true);
        events.Clear();
        Key();
        Press(100, 100);
        s.Check(Got() == "" && Shown(), $"CLOSE_POLICY none: Escape and a press outside close nothing ({S(events)})");
        Set(false);
        s.Check(Got() == "" && !Shown(), $"CLOSE_POLICY none: SET VALUE false closes without an event ({S(events)})");
        events.Clear();
        Policy(PolicyEscape);
        Set(true);
        events.Clear();
        Press(100, 100);
        s.Check(Got() == "" && Shown(), $"CLOSE_POLICY Escape only: a press outside closes nothing ({S(events)})");
        Key();
        s.Check(Got() == "D(0,2) V(0)", $"CLOSE_POLICY Escape only: Escape rejects ({Got()})");
        events.Clear();
        Policy(PolicyPress);
        Set(true);
        events.Clear();
        Key();
        s.Check(Got() == "" && Shown(), $"CLOSE_POLICY press outside only: Escape closes nothing ({S(events)})");
        Press(100, 100);
        s.Check(Got() == "D(0,2) V(0)", $"CLOSE_POLICY press outside only: a press outside rejects ({Got()})");
        events.Clear();
        Policy(0x11);

        // SET VALUE false closes without accept or reject: no record, no event.
        Set(true);
        events.Clear();
        Set(false);
        s.Check(Got() == "" && !Shown(), $"SET VALUE false: closed without a record or an event ({S(events)})");
        events.Clear();

        // TITLE and the footer change the size (AutoSize on = Qt's implicit size): a title adds a header, no buttons remove the footer.
        Buttons(ButtonOk | ButtonCancel);
        r.Cmd.SetBool(D, Protocol.PropertyId.AutoSize, true);
        r.Apply("dialog auto size");
        Set(true);
        var measured = r.Measured(HD);
        s.Check(measured is { } m0 && m0.W > 60 && m0.H > 60, $"AutoSize on: the dialog takes the size of its content ({measured})");
        float w0 = measured?.W ?? 300, h0 = measured?.H ?? 180;
        int HeaderLit(float w, float h)
        {
            r.Away();
            using var a = Grab();
            int left = (int)(400 - w / 2), top = (int)(300 - h / 2);
            return Bright(a, left + 10, top + 5, left + 110, top + 22);
        }
        s.Check(HeaderLit(w0, h0) == 0, "TITLE empty: no title text");
        r.Cmd.SetString(D, Protocol.PropertyId.Title, "Confirm");
        r.Apply("dialog title");
        events.AddRange(r.Frame(10));
        measured = r.Measured(HD);
        float w1 = measured?.W ?? 0, h1 = measured?.H ?? 0;
        s.Check(h1 > h0 + 8, $"a TITLE adds a header: height {h0} -> {h1}");
        int lit = HeaderLit(w1, h1);
        s.Check(lit >= 8, $"the title is drawn at the top of the dialog ({lit} light pixels)");
        Buttons(0);
        measured = r.Measured(HD);
        float w2 = measured?.W ?? 0, h2 = measured?.H ?? 0;
        s.Check(h2 < h1 - 8, $"STANDARD_BUTTONS none: the footer is gone, height {h1} -> {h2}");
        s.Check(Bar(w2, h2).Count == 0, "STANDARD_BUTTONS none: no button in the dialog");
        Buttons(ButtonOk | ButtonCancel);
        measured = r.Measured(HD);
        s.Check(measured is { } m3 && Math.Abs(m3.H - h1) < 1, $"Ok | Cancel again: the height is back ({measured})");
        r.Cmd.SetString(D, Protocol.PropertyId.Title, "");
        r.Apply("dialog title empty");
        events.AddRange(r.Frame(10));
        measured = r.Measured(HD);
        s.Check(measured is { } m4 && Math.Abs(m4.H - h0) < 1, $"TITLE empty again: no header, height {measured?.H} (was {h0})");
        s.Check(Got() == "", $"TITLE and STANDARD_BUTTONS send nothing ({S(events)})");
        events.Clear();

        // MODAL off: no dimming, a press outside on the button below closes it (rejected) and clicks the button; modal on blocks the button.
        r.Cmd.SetBool(D, Protocol.PropertyId.Modal, false);
        r.Apply("dialog not modal");
        events.AddRange(r.Frame(5));
        using (var a = Grab())
            s.Check(IsOrange(Px(a, 400, 475)) && IsBg(Px(a, 100, 100)), $"MODAL off: the window is not dimmed ({Px(a, 100, 100)})");
        events.Clear();
        Press(610, 120);
        s.Check(Clicks(events, HBtn) == 1 && Got() == "D(0,2) V(0)", $"MODAL off: the press outside rejects it and clicks the button below ({S(events)})");
        events.Clear();
        r.Cmd.SetBool(D, Protocol.PropertyId.Modal, true);
        r.Apply("dialog modal");
        Set(true);
        events.Clear();
        Press(610, 120);
        s.Check(Clicks(events, HBtn) == 0 && Got() == "D(0,2) V(0)", $"MODAL on: the press rejects it, the button below does not get it ({S(events)})");
        events.Clear();

        // The host of a dialog (and of a Drawer) is no part of a Group frame: a group with a 100 x 50 box and such a host measures the box only.
        const uint GF = 10, GFBox = 11, GFD = 12, HGF = 410, HGD = 411;
        r.Cmd.Create(GF, Protocol.ElementType.Group);
        r.Cmd.SetPlace(GF, 20, 420, 0, 0);
        r.Cmd.Reparent(GF, 0, 5);
        r.Cmd.Bind(GF, HGF);
        Box(r, GFBox, GF, 0, 0, 0, 100, 50, 2);
        Host(r, GFD, Protocol.ElementType.Dialog, HGD, 0, 0, 300, 180, GF, 1, false);
        Host(r, GFD + 1, Protocol.ElementType.Drawer, HGD + 1, 0, 0, 200, 150, GF, 2, false); // the Drawer's host is built the same way
        r.Apply("dialog and drawer in a group");
        events.AddRange(r.Frame(10));
        var frame = r.Measured(HGF);
        s.Check(frame is { } fm && Math.Abs(fm.W - 100) < 1 && Math.Abs(fm.H - 50) < 1, $"a Dialog and a Drawer are no part of the frame of their Group ({frame})");
        r.Cmd.Destroy(GF);
        r.Apply("group destroy");
        events.AddRange(r.Frame(5));
        events.Clear();

        // DESTROY of an open dialog and RESET: gone, no event.
        Set(true);
        events.Clear();
        r.Cmd.Destroy(D);
        r.Apply("dialog destroy");
        events.AddRange(r.Frame(10));
        s.Check(!Shown() && Got() == "", $"DESTROY of an open dialog: gone without an event ({S(events)})");
        Host(r, D, Protocol.ElementType.Dialog, HD, 0, 0, 300, 180, 0, 2, false);
        r.Cmd.SetBool(D, Protocol.PropertyId.Value, true);
        r.Apply("dialog again");
        events.AddRange(r.Frame(10));
        events.Clear();
        r.Cmd.ResetScene();
        r.Apply("dialog reset");
        events.AddRange(r.Frame(10));
        s.Check(!Shown() && Got() == "", $"RESET removes an open dialog without an event ({S(events)})");
        r.Finish();
    }

    // --- ToolTip handler ---

    // A Button at (100, 100, 200, 100) with the handler; the tip stands centered above it (y about 65..97).
    private static void RunToolTip(Scenario s)
    {
        const uint Owner = 1, Tip = 2, HOwner = 500, HTip = 501;
        var r = new Rig(s, "VL.Qt tooltip handler test");
        r.Widget(Owner, Protocol.ElementType.Button, HOwner, 100, 100, 200, 100, "Hover me", 0);
        r.Cmd.Create(Tip, Protocol.ElementType.ToolTipHandler);
        r.Cmd.SetString(Tip, Protocol.PropertyId.Text, "A tip for the button");
        r.Cmd.SetF32(Tip, Protocol.PropertyId.Delay, 0.15f);
        r.Cmd.Reparent(Tip, Owner, 0);
        r.Cmd.Bind(Tip, HTip);
        r.Apply("tooltip create");
        r.Away();
        var events = new List<Rec>();
        events.AddRange(r.Frame(3));

        Bitmap Grab() => s.Grab(r.W, "tooltip-handler.png");
        int TipLit()
        {
            using var a = Grab();
            return Lit(a, 40, 40, 360, 97);
        }
        bool TipShown() => TipLit() > 60;
        // Pumps until the condition holds (a timer of the wall clock), the events on the way are kept.
        bool Wait(Func<bool> done, double seconds = 3) => s.PumpUntil(done, seconds, () =>
        {
            events.AddRange(r.Frame(1));
            Thread.Sleep(2);
        });
        // Pumps for a while and shows that nothing came.
        void Idle(int ms)
        {
            var idle = Stopwatch.StartNew();
            while (idle.ElapsedMilliseconds < ms)
            {
                events.AddRange(r.Frame(1));
                Thread.Sleep(5);
            }
        }
        string Vals() => string.Join(",", System.Linq.Enumerable.Select(Values(events, HTip), v => v.Bool ? "1" : "0"));
        void Hover() => r.Mouse(TestProtocol.Mouse.Move, 200, 150);
        void Leave() => r.Mouse(TestProtocol.Mouse.Move, 790, 590);

        s.Check(!TipShown() && Vals() == "", "start: no tip, no event");

        // Hover: the tip is not there at once, comes after DELAY, and EVENT_VALUE true is sent.
        events.Clear();
        var clock = Stopwatch.StartNew();
        Hover();
        events.AddRange(r.Frame(2));
        s.Check(!TipShown(), "hover: the tip does not show before the delay");
        bool came = Wait(() => Vals() == "1");
        long shownAfter = clock.ElapsedMilliseconds;
        s.Check(came && shownAfter >= 100, $"hover: after DELAY (0.15 s) EVENT_VALUE true ({Vals()} after {shownAfter} ms)");
        Wait(TipShown, 2);
        s.Check(TipShown(), "hover: the tip is drawn above the item");
        using (var a = Grab())
        {
            int left = FirstX(a, 80, NotBg), right = LastX(a, 80, NotBg);
            s.Info($"tip row 80: x {left}..{right}");
        }
        // The tip does not take the click: the button under it gets it.
        events.Clear();
        r.Click(200, 150);
        events.AddRange(r.Frame(5));
        s.Check(Clicks(events, HOwner) == 1, $"the handler takes no press: the button is clicked ({S(events)})");

        // Hover ends: the tip goes, EVENT_VALUE false.
        events.Clear();
        Leave();
        bool gone = Wait(() => Vals() == "0");
        s.Check(gone, $"the hover ends: EVENT_VALUE false ({Vals()})");
        Wait(() => !TipShown(), 2);
        s.Check(!TipShown(), "the hover ends: the tip is gone");

        // The pointer leaves before the delay is over: no tip, no event.
        events.Clear();
        Hover();
        Idle(60);
        Leave();
        Idle(500);
        s.Check(Vals() == "" && !TipShown(), $"leaving before the delay: the tip never shows ({Vals()})");

        // TIMEOUT: the tip hides itself after the time while the hover lasts, and shows again after a new hover.
        r.Cmd.SetF32(Tip, Protocol.PropertyId.Timeout, 0.3f);
        r.Apply("tooltip timeout");
        events.Clear();
        Hover();
        Wait(() => Vals() == "1");
        bool timedOut = Wait(() => Vals() == "1,0", 3);
        s.Check(timedOut, $"TIMEOUT 0.3 s: the tip shows, then hides itself while the pointer stays ({Vals()}, expected 1,0)");
        Wait(() => !TipShown(), 2);
        s.Check(!TipShown(), "TIMEOUT: the tip is gone");
        Leave();
        Idle(300);
        events.Clear();
        Hover();
        s.Check(Wait(() => Vals() == "1"), $"TIMEOUT: a new hover shows it again ({Vals()})");
        Leave();
        Wait(() => !TipShown(), 3);
        r.Cmd.SetF32(Tip, Protocol.PropertyId.Timeout, 0);
        r.Apply("tooltip timeout 0");
        Idle(200);

        // SET VALUE true shows it at once, also without hover, and does not echo; false hides it, also without echo.
        events.Clear();
        r.Cmd.SetBool(Tip, Protocol.PropertyId.Value, true);
        r.Apply("tooltip value true");
        Wait(TipShown, 2);
        Idle(300);
        s.Check(TipShown() && Vals() == "", $"SET VALUE true: the tip shows at once without hover, no echo ({Vals()})");
        // TEXT of an open tip updates it (the longer text makes a wider tip).
        int width0;
        using (var a = Grab())
            width0 = LastX(a, 80, NotBg) - FirstX(a, 80, NotBg);
        r.Cmd.SetString(Tip, Protocol.PropertyId.Text, "A much longer text for the very same tip, to see the tip grow");
        r.Apply("tooltip longer text");
        Idle(200);
        int width1;
        using (var a = Grab())
            width1 = LastX(a, 80, NotBg) - FirstX(a, 80, NotBg);
        s.Check(width1 > width0 + 40, $"TEXT of an open tip updates it: width {width0} -> {width1}");
        r.Cmd.SetString(Tip, Protocol.PropertyId.Text, "A tip for the button");
        r.Cmd.SetBool(Tip, Protocol.PropertyId.Value, false);
        r.Apply("tooltip value false");
        Wait(() => !TipShown(), 2);
        Idle(300);
        s.Check(!TipShown() && Vals() == "", $"SET VALUE false: the tip is gone, no echo ({Vals()})");

        // SET VALUE true with a hover going on, then the hover ends: the tip goes and false is sent (the hover rules go on).
        events.Clear();
        Hover();
        Wait(() => Vals() == "1");
        Wait(TipShown, 2);
        events.Clear();
        r.Cmd.SetBool(Tip, Protocol.PropertyId.Value, false);
        r.Apply("tooltip value false while hovering");
        Wait(() => !TipShown(), 2);
        Idle(200);
        s.Check(!TipShown() && Vals() == "", $"SET VALUE false while hovering: hidden without an event ({Vals()})");
        Leave();
        Idle(300);

        // Empty TEXT never shows; the hover with text shows again.
        r.Cmd.SetString(Tip, Protocol.PropertyId.Text, "");
        r.Apply("tooltip empty text");
        events.Clear();
        Hover();
        Idle(600);
        s.Check(!TipShown() && Vals() == "", $"empty TEXT: no tip on hover ({Vals()})");
        r.Cmd.SetString(Tip, Protocol.PropertyId.Text, "Back again");
        r.Apply("tooltip text again");
        Leave();
        Idle(100);
        events.Clear();
        Hover();
        s.Check(Wait(() => Vals() == "1"), $"TEXT set again: the tip shows on the next hover ({Vals()})");

        // DESTROY of the handler with the tip shown, and of the owner.
        r.Cmd.Destroy(Tip);
        r.Apply("tooltip destroy handler");
        Wait(() => !TipShown(), 2);
        s.Check(!TipShown(), "DESTROY of the handler removes the tip");
        r.Cmd.Destroy(Owner);
        r.Apply("tooltip destroy owner");
        events.AddRange(r.Frame(3));
        r.Finish();
    }

    // --- The nodes ---

    // Popup, Dialog and the ToolTip node in a Group of one tree, channels on the Open pins, as a patch has them. One vvvv frame = the nodes
    // update (pull what the last pump brought), the reconciler writes, QtNative pumps, the events go to the nodes.
    private static void RunNodes(Scenario s)
    {
        var w = NativeCalls.CreateWindow(800, 600, "VL.Qt popup nodes test");
        s.Check(w != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(w);
        var cmd = new CommandWriter();
        var rec = new Reconciler(cmd, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        var buf = new byte[1 << 16];
        var owner = new RectangleNode(new NodeLog().Errors);
        var popupKid = new RectangleNode(new NodeLog().Errors);
        var dialogKid = new RectangleNode(new NodeLog().Errors);
        var tip = new ToolTipNode(new NodeLog().Errors);
        var popup = new PopupNode(new NodeLog().Errors);
        var dialog = new DialogNode(new NodeLog().Errors);
        var group = new GroupNode(new NodeLog().Errors);

        var popupOpen = Channel.Create(false);
        var dialogOpen = Channel.Create(false);
        var dialogResult = Channel.Create(QtDialogResult.None);
        var dialogClicked = Channel.Create(DialogButton.None);
        var tipVisible = Channel.Create(false);
        var buttons = DialogButton.Apply;
        float popupX = 5, popupY = 3;
        bool popupValue = false, popupChanged = false, dialogValue = false, dialogChanged = false;
        var dialogOut = QtDialogResult.None;
        var clickedOut = DialogButton.None;
        Vector2 dialogSize = default;
        bool first = true;
        var clicks = new List<DialogButton>();
        var results = new List<QtDialogResult>();
        using var s1 = dialogClicked.Subscribe(b => clicks.Add(b));
        using var s2 = dialogResult.Subscribe(x => results.Add(x));
        clicks.Clear();
        results.Clear();

        void Frame()
        {
            var chain = tip.Update(null, "Node tip", 0.1f, 0f, tipVisible);
            // The owner of the tip at (1, 1) units = (100, 100) DIP, 2 x 1 units.
            var ownerEl = owner.Update(new Vector2(2, 1), Matrix.Translation(1, 1, 0), RectangleAnchor.TopLeft, new Color4(0.2f, 0.4f, 0.8f, 1), 0,
                new Color4(0, 0, 0, 1), 0, 1, false, false, chain, null, true, out _, out _);
            var pKid = popupKid.Update(new Vector2(0.6f, 0.4f), Matrix.Identity, RectangleAnchor.TopLeft, new Color4(0.25f, 0.75f, 0.25f, 1), 0,
                new Color4(0, 0, 0, 1), 0, 1, false, false, null, null, true, out _, out _);
            var dKid = dialogKid.Update(new Vector2(0.6f, 0.4f), Matrix.Identity, RectangleAnchor.TopLeft, new Color4(0.25f, 0.75f, 0.25f, 1), 0,
                new Color4(0, 0, 0, 1), 0, 1, false, false, null, null, true, out _, out _);
            var popupEl = popup.Update(Spread.Create<IElement?>(pKid), true, new Vector2(3, 2), Matrix.Translation(popupX, popupY, 0), RectangleAnchor.TopLeft,
                popupOpen, false, ClosePolicy.Escape | ClosePolicy.ClickOutside, true, 1, null, null, out bool pv, out bool pc, out _);
            var dialogEl = dialog.Update(Spread.Create<IElement?>(dKid), true, new Vector2(4, 3), dialogOpen, "Node dialog", buttons, true,
                ClosePolicy.Escape | ClosePolicy.ClickOutside, true, 1, null, null, dialogResult, dialogClicked,
                out bool dv, out var dr, out var db, out bool dc, out var ds);
            popupValue = pv;
            popupChanged |= pc;
            dialogValue = dv;
            dialogOut = dr;
            clickedOut = db;
            dialogChanged |= dc;
            dialogSize = ds;
            var root = (Element)group.Update(Spread.Create<IElement?>(ownerEl, popupEl, dialogEl), true, new Vector2(0, 0), Matrix.Identity, RectangleAnchor.TopLeft,
                1, false, false, null, null, null, true, out _, out _);
            cmd.Clear();
            if (first)
                cmd.ClearColor(Bg / 255f, Bg / 255f, Bg / 255f, 1);
            first = false;
            rec.Update(root, SpaceMapping.Default);
            if (cmd.Length > 0)
            {
                var rc = Native.Apply(w, cmd.EndFrame());
                s.Check(rc == 0, $"nodes: apply ({rc}) {(rc != 0 ? Native.LastError() : "")}");
            }
            s.Pump(1);
            int n = NativeCalls.Poll(w, buf);
            s.Check(n >= 0, $"nodes: poll ({n})");
            var res = rec.FeedbackRouter.Dispatch(buf.AsSpan(0, Math.Max(n, 0)));
            s.Check(res.Error is null, $"nodes: dispatch ({res.Error})");
        }
        void Frames(int count)
        {
            for (int i = 0; i < count; i++)
                Frame();
        }
        void Mouse(int type, float x, float y) => NativeTest.vlqt_test_send_mouse(w, type, x, y);
        void Click(float x, float y)
        {
            Mouse(TestProtocol.Mouse.Move, x, y);
            Mouse(TestProtocol.Mouse.Press, x, y);
            Mouse(TestProtocol.Mouse.Release, x, y);
        }
        void Key(int key) => NativeTest.vlqt_test_send_key_text(w, key, 0, null);
        Bitmap Grab() => s.Grab(w, "popup-nodes.png");
        // The popup at (popupX, popupY) units shows: the padding left of its content is panel colour.
        bool PopupShown()
        {
            using var a = Grab();
            return IsPanel(Px(a, (int)(popupX * 100) + 3, (int)(popupY * 100) + 20));
        }
        bool DialogShown()
        {
            using var a = Grab();
            return IsDim(Px(a, 20, 20));
        }
        int TipLit()
        {
            using var a = Grab();
            return Lit(a, 40, 40, 360, 97);
        }
        bool Wait(Func<bool> done, double seconds = 3) => s.PumpUntil(done, seconds, () =>
        {
            Frame();
            Thread.Sleep(2);
        });

        Mouse(TestProtocol.Mouse.Move, 790, 590);
        Frames(5);
        s.Check(!PopupShown() && !DialogShown() && TipLit() == 0, "start: nothing shown");

        // --- Popup node: the channel opens and closes it; Escape writes false with the author Qt; Has Changed reports it.
        popupOpen.Value = true;
        Frames(5);
        s.Check(popupValue && PopupShown(), $"Popup: Open true shows it at its place ({popupValue})");
        using (var a = Grab())
        {
            int left = FirstX(a, 320, NotBg);
            s.Check(Math.Abs(left - 500) <= 1, $"Popup: the Transform places it at (5, 3) units: left edge {left}");
        }
        s.Check(popupOpen.LatestAuthor != "Qt" && !popupChanged, $"Popup: a close from the patch side is no user change (author {popupOpen.LatestAuthor})");
        popupChanged = false;
        Key(KeyEscape);
        Frames(5);
        s.Check(!popupOpen.Value && popupOpen.LatestAuthor == "Qt" && !popupValue, $"Popup: Escape writes false into Open (author {popupOpen.LatestAuthor})");
        s.Check(popupChanged, "Popup: Has Changed reports the close");
        s.Check(!PopupShown(), "Popup: closed after Escape");
        popupOpen.Value = true;
        Frames(5);
        s.Check(popupValue && PopupShown(), "Popup: the channel opens it again");
        popupX = 6;
        popupY = 4;
        Frames(3);
        s.Check(PopupShown(), "Popup: a new Transform moves the open popup with it");
        Click(100, 500);
        Frames(5);
        s.Check(!popupOpen.Value && popupOpen.LatestAuthor == "Qt" && !PopupShown(), "Popup: a press outside writes false into Open");
        popupX = 5;
        popupY = 3;
        Frames(2);

        // --- Dialog node: Apply twice in a row reaches Clicked Button twice, the result stays None and the dialog open.
        dialogOpen.Value = true;
        Frames(5);
        s.Check(dialogValue && DialogShown(), $"Dialog: Open true shows it ({dialogValue})");
        s.Check(results.Count == 0 || results[results.Count - 1] == QtDialogResult.None, "Dialog: the result is None while it is open");
        List<(int X, int Y)> Bar()
        {
            Mouse(TestProtocol.Mouse.Move, 790, 590);
            Frames(2);
            using var a = Grab();
            float dw = dialogSize.X * 100, dh = dialogSize.Y * 100;
            return FindButtons(a, (int)(400 - dw / 2) + 3, (int)(400 + dw / 2) - 3, (int)(300 + dh / 2) - 2);
        }
        var bar = Bar();
        s.Check(bar.Count == 1, $"Dialog: the Apply button is in the footer ({bar.Count}, dialog {dialogSize})");
        if (bar.Count == 1)
        {
            clicks.Clear();
            dialogChanged = false;
            Click(bar[0].X, bar[0].Y);
            Frames(3);
            Thread.Sleep(DoubleClickGapMs);
            Click(bar[0].X, bar[0].Y);
            Frames(3);
            s.Check(clicks.Count == 2 && clicks.TrueForAll(b => b == DialogButton.Apply), $"Dialog: Clicked Button gets Apply twice ({string.Join(",", clicks)})");
            s.Check(dialogValue && dialogOpen.Value && dialogOut == QtDialogResult.None && clickedOut == DialogButton.Apply, "Dialog: Apply leaves it open, Result None, Clicked Button Apply");
            s.Check(dialogChanged, "Dialog: Has Changed reports the click");
            s.Check(results.TrueForAll(x => x == QtDialogResult.None), $"Dialog: Result stays None ({string.Join(",", results)})");
        }

        // Ok alone: Accepted into Result, Ok into Clicked Button, false into Open (author Qt); opening again clears the result.
        buttons = DialogButton.Ok;
        Frames(5);
        bar = Bar();
        s.Check(bar.Count == 1, $"Dialog: Ok alone: one button ({bar.Count})");
        if (bar.Count == 1)
        {
            clicks.Clear();
            results.Clear();
            Click(bar[0].X, bar[0].Y);
            Frames(5);
            s.Check(dialogResult.Value == QtDialogResult.Accepted && dialogResult.LatestAuthor == "Qt" && results.Count == 1, $"Dialog: Ok -> Result Accepted ({dialogResult.Value}, {results.Count} writes)");
            s.Check(clicks.Count == 1 && clicks[0] == DialogButton.Ok, $"Dialog: Ok -> Clicked Button Ok ({string.Join(",", clicks)})");
            s.Check(!dialogOpen.Value && dialogOpen.LatestAuthor == "Qt" && !dialogValue && !DialogShown(), "Dialog: Ok closes it: false in Open, author Qt");
            s.Check(dialogOut == QtDialogResult.Accepted && clickedOut == DialogButton.Ok, "Dialog: the outputs keep Accepted and Ok after the close");
            dialogOpen.Value = true;
            Frames(5);
            s.Check(dialogResult.Value == QtDialogResult.None && dialogOut == QtDialogResult.None && clickedOut == DialogButton.None && DialogShown(),
                $"Dialog: opening again resets Result and Clicked Button ({dialogResult.Value}, {dialogOut}, {clickedOut})");
        }

        // Cancel alone: Rejected. Escape: Rejected with no button.
        buttons = DialogButton.Cancel;
        Frames(5);
        bar = Bar();
        if (bar.Count == 1)
        {
            clicks.Clear();
            Click(bar[0].X, bar[0].Y);
            Frames(5);
            s.Check(dialogResult.Value == QtDialogResult.Rejected && clicks.Count == 1 && clicks[0] == DialogButton.Cancel && !dialogOpen.Value,
                $"Dialog: Cancel -> Rejected, Cancel, closed ({dialogResult.Value}, {string.Join(",", clicks)})");
        }
        else
            s.Check(false, $"Dialog: Cancel alone: one button ({bar.Count})");
        dialogOpen.Value = true;
        Frames(5);
        clicks.Clear();
        Key(KeyEscape);
        Frames(5);
        s.Check(dialogResult.Value == QtDialogResult.Rejected && clicks.Count == 1 && clicks[0] == DialogButton.None && !dialogOpen.Value && dialogOpen.LatestAuthor == "Qt",
            $"Dialog: Escape -> Rejected, Clicked Button None, false in Open ({dialogResult.Value}, {string.Join(",", clicks)})");
        s.Check(clickedOut == DialogButton.None && dialogOut == QtDialogResult.Rejected, "Dialog: the outputs show Rejected and None");
        dialogOpen.Value = true;
        Frames(5);
        clicks.Clear();
        Click(30, 30);
        Frames(5);
        s.Check(dialogResult.Value == QtDialogResult.Rejected && clicks.Count == 1 && clicks[0] == DialogButton.None && !dialogOpen.Value,
            $"Dialog: a click outside -> Rejected, None, false in Open ({dialogResult.Value}, {string.Join(",", clicks)})");

        // A close from the patch: no record, Result stays None.
        dialogOpen.Value = true;
        Frames(5);
        clicks.Clear();
        results.Clear();
        dialogOpen.Value = false;
        Frames(5);
        s.Check(!dialogValue && !DialogShown() && clicks.Count == 0 && dialogOpen.LatestAuthor != "Qt", $"Dialog: Open false from the patch closes it without a record ({string.Join(",", clicks)})");

        // --- ToolTip node: hover shows it and writes true (author Qt), leaving writes false; the patch can show and hide it.
        Mouse(TestProtocol.Mouse.Move, 200, 150);
        bool shown = Wait(() => tipVisible.Value);
        s.Check(shown && tipVisible.LatestAuthor == "Qt", $"ToolTip: hover writes true into Visible (author {tipVisible.LatestAuthor})");
        Wait(() => TipLit() > 60, 2);
        s.Check(TipLit() > 60, "ToolTip: the tip is drawn above the item");
        Mouse(TestProtocol.Mouse.Move, 790, 590);
        bool hidden = Wait(() => !tipVisible.Value);
        s.Check(hidden && tipVisible.LatestAuthor == "Qt", $"ToolTip: leaving writes false into Visible (author {tipVisible.LatestAuthor})");
        Wait(() => TipLit() == 0, 2);
        tipVisible.Value = true;
        Frames(3);
        Wait(() => TipLit() > 60, 2);
        s.Check(TipLit() > 60 && tipVisible.LatestAuthor != "Qt", $"ToolTip: Visible true from the patch shows it at once, no hover (author {tipVisible.LatestAuthor})");
        tipVisible.Value = false;
        Frames(3);
        Wait(() => TipLit() == 0, 2);
        s.Check(TipLit() == 0 && !tipVisible.Value && tipVisible.LatestAuthor != "Qt", "ToolTip: Visible false from the patch hides it");

        foreach (var n in new IDisposable[] { owner, popupKid, dialogKid, tip, popup, dialog, group })
            n.Dispose();
        cmd.Clear();
        rec.Update(null, SpaceMapping.Default);
        if (cmd.Length > 0)
            s.Check(Native.Apply(w, cmd.EndFrame()) == 0, "nodes: clear");
        Native.vlqt_scene_destroy(w);
        s.Pump(1);
    }
}
