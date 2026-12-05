using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using VL.Qt;
using VL.Qt.Interop;
using VL.Qt.Wire;
using static Pixels;
using Rec = WidgetRec;
using Rig = WidgetRig;

// TabBar, TabButton, SwipeView, StackView and Drawer: raw protocol against QtNative with the base style, like InputWidgetsTest.
// What Qt does is read from the pixels and the events: a tap on a tab, a swipe of the SwipeView and an edge drag, a press outside
// or Escape of the Drawer are user changes that send EVENT_VALUE (i32 index, bool open); SET VALUE moves the widget and never
// echoes. The hosts take elements as children (TabBar: the tabs, SwipeView and StackView: the pages in page slots, Drawer: the
// content of the panel); children that come, go or move keep VALUE inside 0..children-1. Animations run per frame (1/60 s) in
// the pump, not per wall time. Grabs go to build/smoke/.
[TestFixture, NonParallelizable]
public static class NavigationWidgetsTest
{
    /// <summary>TabBar: a tap sends the index, SET VALUE does not echo, tabs inserted and removed keep the index in range.</summary>
    [Test, Category("tab-bar")]
    public static void TabBar() => Scenario.Run(RunTabBar);

    /// <summary>TabBar with AUTO_SIZE: the tabs are as wide as their labels (no elision), the current tab's label stays readable.</summary>
    [Test, Category("tab-bar-auto")]
    public static void TabBarAutoSize() => Scenario.Run(RunTabBarAutoSize);

    /// <summary>SwipeView: a swipe sends the index, INTERACTIVE off blocks it, a vertical view swipes vertically.</summary>
    [Test, Category("swipe-view")]
    public static void SwipeView() => Scenario.Run(RunSwipeView);

    /// <summary>StackView: VALUE pushes up to that depth and pops down to it, children keep the stack in order.</summary>
    [Test, Category("stack-view")]
    public static void StackView() => Scenario.Run(RunStackView);

    /// <summary>Drawer: edge drag, press outside and Escape send the open state, SET VALUE does not echo, all four edges, MODAL, INTERACTIVE, SIZE.</summary>
    [Test, Category("drawer")]
    public static void Drawer() => Scenario.Run(RunDrawer);

    /// <summary>A page moves between hosts, a host is destroyed with its children, RESET with all of them.</summary>
    [Test, Category("navigation-hosts")]
    public static void Hosts() => Scenario.Run(RunHosts);

    private const int KeyEscape = 0x01000000, DragStepMs = 12, SlowStepMs = 30;

    private static string S(IEnumerable<Rec> recs) => string.Join("; ", System.Linq.Enumerable.Select(recs, r => r.Describe()));

    /// <summary>True if no EVENT_VALUE is among the records (EVENT_MEASURED of a relayout is none of the user's business).</summary>
    private static bool NoValues(IEnumerable<Rec> recs) => !System.Linq.Enumerable.Any(recs, r => r.Event == Protocol.EventId.Value);

    /// <summary>The EVENT_VALUE records of one element.</summary>
    private static List<Rec> Values(IEnumerable<Rec> recs, uint handle)
        => System.Linq.Enumerable.ToList(System.Linq.Enumerable.Where(recs, r => r.Event == Protocol.EventId.Value && r.Handle == handle));

    private static readonly (int R, int G, int B)[] Colors =
    {
        (0xE0, 0x40, 0x40), (0x40, 0xC0, 0x40), (0x40, 0x60, 0xE0), (0xE0, 0xC0, 0x30), (0xC0, 0x40, 0xC0), (0x30, 0xC0, 0xC0),
    };

    private static bool Is(Color c, int color) => Near(c, Colors[color].R, Colors[color].G, Colors[color].B);

    /// <summary>Index of the page colour at the pixel, -1 if none (a background, a frame).</summary>
    private static int PageAt(Bitmap a, int x, int y)
    {
        var c = Px(a, x, y);
        for (int i = 0; i < Colors.Length; i++)
            if (Is(c, i))
                return i;
        return -1;
    }

    // --- building blocks ---

    /// <summary>A child of a host: <paramref name="type"/> with the base style and (for a widget) a text, at <paramref name="index"/> of the host.</summary>
    private static void Child(Rig r, uint id, ushort type, uint parent, uint index, string? text = null)
    {
        r.Cmd.Create(id, type);
        VL.Qt.Styles.BaseStyle.Write(r.Cmd, id); // like the Reconciler
        if (text != null)
            r.Cmd.SetString(id, Protocol.PropertyId.Text, text);
        r.Cmd.Reparent(id, parent, index);
    }

    /// <summary>A page: a Rectangle of <see cref="Colors"/>[<paramref name="color"/>] of the given size (its own origin is the slot's).</summary>
    private static void Page(Rig r, uint id, uint parent, uint index, int color, float w = 284, float h = 192)
    {
        r.Cmd.Create(id, Protocol.ElementType.Rectangle);
        r.Cmd.SetPlace(id, 0, 0, w, h);
        var c = Colors[color];
        r.Cmd.SetColor(id, Protocol.PropertyId.Color, c.R / 255f, c.G / 255f, c.B / 255f, 1);
        r.Cmd.Reparent(id, parent, index);
    }

    /// <summary>
    /// Press at the start, <paramref name="steps"/> moves with a frame each, release, then <paramref name="settle"/> frames. The events of all frames.
    /// Qt takes the speed of a drag from the wall time between the events (a fast one flings a SwipeView or opens a Drawer from a short drag),
    /// so each move waits a little, like a hand does.
    /// </summary>
    private static List<Rec> Drag(Rig r, float x0, float y0, float x1, float y1, int steps, int settle = 40, int releaseWaitMs = DragStepMs * 10,
        int stepMs = DragStepMs)
    {
        var recs = new List<Rec>();
        r.Mouse(TestProtocol.Mouse.Move, x0, y0);
        r.Mouse(TestProtocol.Mouse.Press, x0, y0);
        recs.AddRange(r.Frame(1));
        for (int i = 1; i <= steps; i++)
        {
            System.Threading.Thread.Sleep(stepMs);
            r.Mouse(TestProtocol.Mouse.Move, x0 + (x1 - x0) * i / steps, y0 + (y1 - y0) * i / steps);
            recs.AddRange(r.Frame(1));
        }
        r.Mouse(TestProtocol.Mouse.Release, x1, y1);
        // A Drawer that snaps back closes a moment of wall time after the release, not at once.
        System.Threading.Thread.Sleep(releaseWaitMs);
        recs.AddRange(r.Frame(settle));
        return recs;
    }

    // --- TabBar ---

    // 300 x 32 at (100, 50), base style: padding 8 / 4, the tabs share the 284 width and are 24 high (y 54..78); the mark of
    // the current tab is its Indicator colour (0xE0E0E0 only for the Checked tab), as high as the Track Thickness (4) at the
    // bottom of the tab: the label above it stays readable.
    private const int BarX = 100, BarY = 50, BarWidth = 300;

    private static bool IsMark(Color c) => c.R > 0xB0 && c.G > 0xB0 && c.B > 0xB0;

    /// <summary>The tab (of <paramref name="count"/>) whose mark is lit: -1 none, -2 more than one.</summary>
    private static int CurrentTab(Bitmap a, int count)
    {
        int found = -1;
        for (int i = 0; i < count; i++)
        {
            // Beside the label, near the left edge of the tab, in the bottom rows of the tab.
            var x = BarX + 8 + i * (BarWidth - 16) / count + 4;
            if (IsMark(Px(a, x, BarY + 4 + 22)))
                found = found == -1 ? i : -2;
        }
        return found;
    }

    private static float TabX(int i, int count) => BarX + 8 + (i + 0.5f) * (BarWidth - 16) / count;

    private static void RunTabBarAutoSize(Scenario s)
    {
        const uint Bar = 1, HBar = 120;
        var r = new Rig(s, "VL.Qt tab bar auto size test");
        r.Cmd.Create(Bar, Protocol.ElementType.TabBar);
        VL.Qt.Styles.BaseStyle.Write(r.Cmd, Bar); // like the Reconciler
        r.Cmd.SetPlace(Bar, BarX, BarY, 0, 0);
        r.Cmd.Reparent(Bar, 0, 0);
        r.Cmd.Bind(Bar, HBar);
        Child(r, 2, Protocol.ElementType.TabButton, Bar, 0, "Overview");
        Child(r, 3, Protocol.ElementType.TabButton, Bar, 1, "Details");
        Child(r, 4, Protocol.ElementType.TabButton, Bar, 2, "Settings");
        r.Cmd.Bind(2, 121);
        r.Cmd.Bind(3, 122);
        r.Cmd.Bind(4, 123);
        r.Cmd.SetI32(Bar, Protocol.PropertyId.Value, 1);
        r.Apply("auto-size tab bar create");
        r.Away();
        r.Frame(5);
        var bar = r.Measured(HBar);
        var tabs = new[] { r.Measured(121), r.Measured(122), r.Measured(123) };
        s.Check(bar != null && tabs.All(t => t != null), "the bar and its tabs report a size");
        if (bar is not { } b || tabs.Any(t => t == null))
            return;
        // The bar shares its width equally among the tabs, so it must hold 3 x the widest tab (else the widest label is elided).
        var widest = tabs.Max(t => t!.Value.W);
        s.Check(b.W >= 3 * widest + 16 - 0.5f, $"AUTO_SIZE: bar {b.W} wide holds 3 x widest tab {widest} + padding ({r.Measured(121)} {r.Measured(122)} {r.Measured(123)})");
        using var a = s.Grab(r.W, "tab-bar-auto.png");
        // The current tab (second): the mark sits at the bottom, the middle of the tab beside the label is the plain frame colour.
        var x1 = (int)(BarX + 8 + (b.W - 16) / 3 + 4);
        s.Check(IsMark(Px(a, x1, BarY + 4 + 22)), "the mark of the current tab is at its bottom");
        s.Check(!IsMark(Px(a, x1, BarY + 4 + 12)), "the mark does not reach up into the label");
        s.Check(!IsMark(Px(a, BarX + 8 + 4, BarY + 4 + 22)), "the first tab (not current) has no mark");
    }

    private static void RunTabBar(Scenario s)
    {
        const uint Bar = 1, HBar = 120;
        var r = new Rig(s, "VL.Qt tab bar test");
        r.Widget(Bar, Protocol.ElementType.TabBar, HBar, BarX, BarY, BarWidth, 32, null, 0);
        Child(r, 2, Protocol.ElementType.TabButton, Bar, 0, "One");
        Child(r, 3, Protocol.ElementType.TabButton, Bar, 1, "Two");
        Child(r, 4, Protocol.ElementType.TabButton, Bar, 2, "Three");
        r.Cmd.SetI32(Bar, Protocol.PropertyId.Value, 0); // like the C# node, after the children
        r.Apply("tab bar create");
        r.Away();
        var events = new List<Rec>();
        events.AddRange(r.Frame(3));

        int Current(int count, string tag)
        {
            r.Frame(2);
            using var a = s.Grab(r.W, "tab-bar.png");
            var c = CurrentTab(a, count);
            s.Info($"{tag}: current tab {c} of {count}");
            return c;
        }

        s.Check(Current(3, "start") == 0, "VALUE 0: the first tab is current");

        // A tap on another tab: Qt makes it current and the user change is reported once.
        r.Click(TabX(1, 3), 66);
        events.AddRange(r.Frame(3));
        var v = Values(events, HBar);
        s.Check(v.Count == 1 && v[0].ValueType == Protocol.ValueType.I32 && v[0].I32 == 1, $"a tap on the second tab sends index 1 ({S(events)})");
        s.Check(Current(3, "after tap") == 1, "the tapped tab is current");
        events.Clear();

        // A tap on the current tab changes nothing: no event.
        r.Away();
        r.Click(TabX(1, 3), 66);
        events.AddRange(r.Frame(3));
        s.Check(NoValues(events), $"a tap on the current tab sends nothing ({S(events)})");

        // SET VALUE moves the mark and never echoes; also out of range (clamped to the last tab).
        r.Away();
        r.Cmd.SetI32(Bar, Protocol.PropertyId.Value, 2);
        r.Apply("tab bar value 2");
        events.AddRange(r.Frame(3));
        s.Check(Current(3, "value 2") == 2, "SET VALUE 2: the third tab is current");
        r.Cmd.SetI32(Bar, Protocol.PropertyId.Value, 0);
        r.Apply("tab bar value 0");
        events.AddRange(r.Frame(3));
        s.Check(Current(3, "value 0") == 0, "SET VALUE 0: the first tab is current again");
        r.Cmd.SetI32(Bar, Protocol.PropertyId.Value, 9);
        r.Apply("tab bar value 9");
        events.AddRange(r.Frame(3));
        s.Check(Current(3, "value 9") == 2, "SET VALUE 9 is clamped to the last tab");
        s.Check(NoValues(events), $"SET VALUE does not echo ({S(events)})");

        // A tab inserted at the front: the index stays (clamped), so the same position is current, and nothing is reported.
        r.Cmd.SetI32(Bar, Protocol.PropertyId.Value, 1);
        r.Apply("tab bar value 1");
        Child(r, 5, Protocol.ElementType.TabButton, Bar, 0, "Zero");
        r.Apply("tab bar insert at 0");
        events.AddRange(r.Frame(3));
        s.Check(Current(4, "insert at 0") == 1, "a tab inserted at 0: VALUE 1 stays at index 1 of 4");
        s.Check(NoValues(events), $"inserting a tab sends nothing ({S(events)})");

        // C# sends VALUE after a change of the tabs (here index 3 = the last of four).
        r.Cmd.SetI32(Bar, Protocol.PropertyId.Value, 3);
        r.Apply("tab bar value 3");
        s.Check(Current(4, "value 3") == 3, "VALUE 3: the fourth tab is current");

        // Removing the current (last) tab: VALUE 3 is out of range now, the last tab left is current.
        r.Cmd.Destroy(4);
        r.Apply("tab bar remove current");
        events.AddRange(r.Frame(3));
        s.Check(Current(3, "remove last") == 2, "the current (last) tab removed: the new last tab is current");
        s.Check(NoValues(events), $"removing a tab sends nothing ({S(events)})");

        // Removing a tab before the current one: the index stays.
        r.Cmd.SetI32(Bar, Protocol.PropertyId.Value, 1);
        r.Apply("tab bar value 1 again");
        r.Cmd.Destroy(5);
        r.Apply("tab bar remove first");
        events.AddRange(r.Frame(3));
        s.Check(Current(2, "remove first") == 1, "a tab removed at the front: VALUE 1 stays at index 1 of 2");

        // A tab moved within the bar (REPARENT to the same host with another index).
        r.Cmd.Reparent(3, Bar, 0);
        r.Apply("tab bar move");
        events.AddRange(r.Frame(3));
        s.Check(Current(2, "move") == 1, "a tab moved within the bar: VALUE 1 stays at index 1");
        s.Check(NoValues(events), $"moving a tab sends nothing ({S(events)})");

        // All tabs gone and one new one: no crash, the new tab is current.
        r.Cmd.Destroy(2);
        r.Cmd.Destroy(3);
        r.Apply("tab bar remove all");
        events.AddRange(r.Frame(3));
        s.Check(Current(0, "no tabs") == -1, "no tabs: no mark");
        Child(r, 6, Protocol.ElementType.TabButton, Bar, 0, "Only");
        r.Cmd.SetI32(Bar, Protocol.PropertyId.Value, 0);
        r.Apply("tab bar add one");
        events.AddRange(r.Frame(3));
        s.Check(Current(1, "one tab") == 0, "the only tab is current");
        s.Check(NoValues(events), $"no event while the tabs came and went ({S(events)})");

        // ENABLED off on the bar: a tap does nothing.
        events.Clear();
        r.Cmd.SetBool(Bar, Protocol.PropertyId.Enabled, false);
        r.Apply("tab bar disabled");
        Child(r, 7, Protocol.ElementType.TabButton, Bar, 1, "Two");
        r.Apply("tab bar second tab");
        r.Frame(2);
        r.Click(TabX(1, 2), 66);
        events.AddRange(r.Frame(3));
        s.Check(Values(events, HBar).Count == 0, $"a disabled bar does not react to a tap ({S(events)})");

        r.Cmd.Destroy(Bar);
        r.Apply("tab bar destroy");
        r.Finish();
    }

    // --- SwipeView ---

    // 300 x 200 at (100, 100) (and a vertical one at (450, 100)), base style padding 8 / 4: the pages are 284 x 192.
    private static void RunSwipeView(Scenario s)
    {
        const uint V = 1, HV = 130, VV = 10, HVV = 131;
        var r = new Rig(s, "VL.Qt swipe view test");
        r.Widget(V, Protocol.ElementType.SwipeView, HV, 100, 100, 300, 200, null, 0);
        Page(r, 2, V, 0, 0);
        Page(r, 3, V, 1, 1);
        Page(r, 4, V, 2, 2);
        r.Cmd.SetI32(V, Protocol.PropertyId.Value, 0);
        r.Widget(VV, Protocol.ElementType.SwipeView, HVV, 450, 100, 300, 200, null, 1);
        r.Cmd.SetI32(VV, Protocol.PropertyId.Orientation, 2);
        Page(r, 11, VV, 0, 3);
        Page(r, 12, VV, 1, 4);
        r.Cmd.SetI32(VV, Protocol.PropertyId.Value, 0);
        r.Apply("swipe view create");
        r.Away();
        var events = new List<Rec>();
        events.AddRange(r.Frame(3));

        int Shown(int x, int y, string tag)
        {
            r.Frame(2);
            using var a = s.Grab(r.W, "swipe-view.png");
            var p = PageAt(a, x, y);
            s.Info($"{tag}: page colour {p} at ({x}, {y})");
            return p;
        }

        s.Check(Shown(250, 200, "start") == 0, "VALUE 0: the first page shows");

        // A swipe to the left ends on the next page: reported once, index 1.
        events.AddRange(Drag(r, 350, 200, 150, 200, 8));
        var v = Values(events, HV);
        s.Check(v.Count == 1 && v[0].ValueType == Protocol.ValueType.I32 && v[0].I32 == 1, $"a swipe to the next page sends index 1 ({S(events)})");
        s.Check(Shown(250, 200, "after swipe") == 1, "the second page shows after the swipe");
        events.Clear();

        // A swipe back to the right.
        events.AddRange(Drag(r, 150, 200, 350, 200, 8));
        v = Values(events, HV);
        s.Check(v.Count == 1 && v[0].I32 == 0, $"a swipe back sends index 0 ({S(events)})");
        s.Check(Shown(250, 200, "swipe back") == 0, "the first page shows again");
        events.Clear();

        // At the first page a swipe to the right finds no page: nothing happens.
        events.AddRange(Drag(r, 150, 200, 350, 200, 8));
        s.Check(Values(events, HV).Count == 0, $"a swipe past the first page sends nothing ({S(events)})");
        s.Check(Shown(250, 200, "past the first") == 0, "still the first page");
        events.Clear();

        // SET VALUE moves (animated) and never echoes; an index past the pages is clamped.
        r.Cmd.SetI32(V, Protocol.PropertyId.Value, 2);
        r.Apply("swipe value 2");
        events.AddRange(r.Frame(40));
        s.Check(Shown(250, 200, "value 2") == 2, "SET VALUE 2: the third page shows");
        r.Cmd.SetI32(V, Protocol.PropertyId.Value, 0);
        r.Apply("swipe value 0");
        events.AddRange(r.Frame(40));
        s.Check(Shown(250, 200, "value 0") == 0, "SET VALUE 0: the first page shows");
        r.Cmd.SetI32(V, Protocol.PropertyId.Value, 7);
        r.Apply("swipe value 7");
        events.AddRange(r.Frame(40));
        s.Check(Shown(250, 200, "value 7") == 2, "SET VALUE 7 is clamped to the last page");
        s.Check(NoValues(events), $"SET VALUE does not echo ({S(events)})");

        // Neighbours do not show: the view clips its pages (the next page would start 16 px to the right of the view's page area).
        r.Cmd.SetI32(V, Protocol.PropertyId.Value, 1);
        r.Apply("swipe value 1");
        r.Frame(40);
        using (var a = s.Grab(r.W, "swipe-view.png"))
            s.Check(PageAt(a, 404, 200) == -1 && PageAt(a, 96, 200) == -1,
                $"the neighbour pages do not show outside the view ({Px(a, 404, 200)} right, {Px(a, 96, 200)} left, {Px(a, 394, 200)} in the padding)");

        // INTERACTIVE off: a swipe does nothing, SET VALUE still moves.
        r.Cmd.SetBool(V, Protocol.PropertyId.Interactive, false);
        r.Apply("swipe not interactive");
        events.Clear();
        events.AddRange(Drag(r, 350, 200, 150, 200, 8));
        s.Check(NoValues(events), $"INTERACTIVE off: a swipe sends nothing ({S(events)})");
        s.Check(Shown(250, 200, "not interactive") == 1, "INTERACTIVE off: the page stays");
        r.Cmd.SetI32(V, Protocol.PropertyId.Value, 2);
        r.Apply("swipe value 2 not interactive");
        r.Frame(40);
        s.Check(Shown(250, 200, "value 2 not interactive") == 2, "INTERACTIVE off: SET VALUE still turns the page");
        r.Cmd.SetBool(V, Protocol.PropertyId.Interactive, true);
        r.Cmd.SetI32(V, Protocol.PropertyId.Value, 0);
        r.Apply("swipe interactive again");
        r.Frame(40);
        events.Clear();
        events.AddRange(Drag(r, 350, 200, 150, 200, 8));
        s.Check(Values(events, HV).Count == 1 && Values(events, HV)[0].I32 == 1, $"INTERACTIVE on again: the swipe works ({S(events)})");

        // Vertical: the pages lie one below the other, a swipe up goes to the next.
        events.Clear();
        s.Check(Shown(600, 200, "vertical start") == 3, "ORIENTATION vertical: the first page shows");
        events.AddRange(Drag(r, 600, 280, 600, 120, 8));
        v = Values(events, HVV);
        s.Check(v.Count == 1 && v[0].I32 == 1, $"a vertical swipe up sends index 1 ({S(events)})");
        s.Check(Shown(600, 200, "vertical after swipe") == 4, "the second page shows after the vertical swipe");
        events.Clear();
        // A horizontal swipe does not turn a vertical view.
        events.AddRange(Drag(r, 700, 200, 500, 200, 8));
        s.Check(NoValues(events), $"a horizontal swipe does not turn the vertical view ({S(events)})");
        s.Check(Shown(600, 200, "vertical horizontal swipe") == 4, "the vertical view stays on the second page");

        // Pages that come and go: the index stays inside the pages, and nothing is reported.
        events.Clear();
        r.Cmd.SetI32(V, Protocol.PropertyId.Value, 2);
        r.Apply("swipe value 2 again");
        r.Frame(40);
        r.Cmd.Destroy(4);
        r.Apply("swipe remove last page");
        events.AddRange(r.Frame(40));
        s.Check(Shown(250, 200, "remove last") == 1, "the current (last) page removed: the new last page shows");
        Page(r, 5, V, 0, 3);
        r.Cmd.SetI32(V, Protocol.PropertyId.Value, 1);
        r.Apply("swipe insert at front");
        events.AddRange(r.Frame(40));
        s.Check(Shown(250, 200, "insert at front") == 0, "a page inserted at 0 with VALUE 1: the old first page shows");
        s.Check(NoValues(events), $"pages that come and go send nothing ({S(events)})");

        r.Cmd.Destroy(V);
        r.Cmd.Destroy(VV);
        r.Apply("swipe view destroy");
        r.Finish();
    }

    // --- StackView ---

    // 300 x 200 at (100, 100), padding 8 / 4: the pages are 284 x 192. The pages slide in (400 ms = 24 frames).
    private static void RunStackView(Scenario s)
    {
        const uint V = 1, HV = 140, Wide = 20;
        var r = new Rig(s, "VL.Qt stack view test");
        r.Widget(V, Protocol.ElementType.StackView, HV, 100, 100, 300, 200, null, 0);
        Page(r, 2, V, 0, 0);
        Page(r, 3, V, 1, 1);
        Page(r, 4, V, 2, 2);
        r.Cmd.SetI32(V, Protocol.PropertyId.Value, 0);
        r.Apply("stack view create");
        r.Away();
        var events = new List<Rec>();
        events.AddRange(r.Frame(3));

        int Shown(string tag)
        {
            r.Frame(2);
            using var a = s.Grab(r.W, "stack-view.png");
            var p = PageAt(a, 250, 200);
            var corner = PageAt(a, 120, 120);
            s.Info($"{tag}: page colour {p} at the centre, {corner} at the corner");
            return p == corner ? p : -2;
        }

        void Value(int v, string tag)
        {
            r.Cmd.SetI32(V, Protocol.PropertyId.Value, v);
            r.Apply($"stack view value {v}");
            events.AddRange(r.Frame(40));
        }

        s.Check(Shown("start") == 0, "VALUE 0: the first page is on the stack alone");

        // One push to the depth: the pages in between are on the stack (pop shows them), the top shows.
        Value(2, "push to 2");
        s.Check(Shown("push to 2") == 2, "VALUE 2: the third page shows");
        Value(1, "pop to 1");
        s.Check(Shown("pop to 1") == 1, "VALUE 1: popped to the second page, it shows");
        Value(0, "pop to 0");
        s.Check(Shown("pop to 0") == 0, "VALUE 0: popped to the first page");
        Value(1, "push to 1");
        s.Check(Shown("push to 1") == 1, "VALUE 1: pushed the second page");
        Value(1, "same");
        s.Check(Shown("same") == 1, "the same VALUE again changes nothing");
        Value(9, "value 9");
        s.Check(Shown("value 9") == 2, "VALUE 9 is clamped to the last page");
        s.Check(NoValues(events), $"the StackView sends no events ({S(events)})");

        // VALUE changes while a transition runs (a user clicking faster than 400 ms): every step ends on the page of the last
        // VALUE, alone, without a page left half slid in or hidden.
        void Rapid(string tag, int expect, params int[] values)
        {
            foreach (int v in values)
            {
                r.Cmd.SetI32(V, Protocol.PropertyId.Value, v);
                r.Apply($"stack view rapid {v}");
                events.AddRange(r.Frame(4));
            }
            events.AddRange(r.Frame(60));
            s.Check(Shown(tag) == expect, $"rapid {tag}: page {expect} shows whole");
        }

        Value(0, "rapid start");
        Rapid("push push", 2, 1, 2);
        Rapid("pop pop", 0, 1, 0);
        Rapid("push pop", 0, 1, 0);
        Rapid("pop push", 2, 2, 1, 2);
        Rapid("back and forth", 1, 0, 1, 0, 1, 2, 1, 0, 1);
        Rapid("in the middle of each", 2, 2, 0, 2, 0, 2);

        // The VALUE that comes during a transition waits for its end: the running slide is never cut, the third page comes after.
        Value(0, "wait start");
        r.Cmd.SetI32(V, Protocol.PropertyId.Value, 1);
        r.Apply("stack view wait 1");
        events.AddRange(r.Frame(4));
        r.Cmd.SetI32(V, Protocol.PropertyId.Value, 2);
        r.Apply("stack view wait 2");
        var seen = new List<string>();
        bool early = false;
        for (int i = 0; i < 6; i++)
        {
            events.AddRange(r.Frame(3));
            using var a = s.Grab(r.W, "stack-view.png");
            int left = PageAt(a, 110, 200), centre = PageAt(a, 250, 200), right = PageAt(a, 390, 200);
            seen.Add($"{left}/{centre}/{right}");
            early |= left == 2 || centre == 2 || right == 2;
        }
        s.Check(!early, $"the third page waits until the second has slid in ({string.Join(" ", seen)})");
        events.AddRange(r.Frame(60));
        s.Check(Shown("wait end") == 2, "then the third page slides in");

        // Pages that change during a transition rebuild the stack at once; the next VALUE slides again.
        Value(0, "rebuild start");
        r.Cmd.SetI32(V, Protocol.PropertyId.Value, 1);
        r.Apply("stack view rebuild 1");
        events.AddRange(r.Frame(4));
        r.Cmd.Reparent(4, V, 1); // the third page to 1, below the waiting top 1
        r.Apply("stack view rebuild move");
        events.AddRange(r.Frame(4));
        s.Check(Shown("rebuild during transition") == 2, "a page moved during the transition: the page now at 1 is the top");
        Value(2, "after rebuild");
        s.Check(Shown("after rebuild") == 1, "the next VALUE after the rebuild pushes (the view is not stuck busy)");
        r.Cmd.Reparent(4, V, 2); // back to the order 0, 1, 2
        r.Apply("stack view rebuild back");
        events.AddRange(r.Frame(4));
        s.Check(Shown("order back") == 2, "the page order back: VALUE 2 shows the third page");

        // Children change: the stack is set again to the pages 0..VALUE without a transition.
        Value(1, "back to 1");
        Page(r, 5, V, 3, 3); // above the top: parked
        r.Apply("stack view add at the end");
        events.AddRange(r.Frame(3));
        s.Check(Shown("add at the end") == 1, "a page added above the top: the top stays");
        Value(3, "value 3");
        s.Check(Shown("value 3") == 3, "VALUE 3: the added page is reachable and shows");
        Value(1, "back to 1 again");
        Page(r, 6, V, 0, 4); // below the top: index 1 is now the old first page
        r.Apply("stack view add at the front");
        events.AddRange(r.Frame(3));
        s.Check(Shown("add at the front") == 0, "a page inserted at 0 with VALUE 1: the old first page is the top");
        Value(2, "value 2 after insert");
        s.Check(Shown("value 2 after insert") == 1, "VALUE 2 pushes the old second page");
        r.Cmd.Destroy(3); // the page on top (old second page)
        r.Apply("stack view remove the top");
        events.AddRange(r.Frame(40));
        s.Check(Shown("remove the top") == 2, "the page on top removed: VALUE 2 shows the page that took its place");
        r.Cmd.Reparent(4, V, 0);
        r.Apply("stack view move to the front");
        events.AddRange(r.Frame(40));
        s.Check(Shown("move to the front") == 0, "a page moved to 0: the stack is rebuilt, VALUE 2 shows the page now at index 2 (the old first page)");
        Value(-1, "value -1");
        s.Check(Shown("value -1") == 2, "VALUE -1 with pages is clamped to the first page (the moved one)");
        s.Check(NoValues(events), $"no events while the pages changed ({S(events)})");

        // No pages: nothing shows; a page that comes is the stack.
        foreach (uint id in new uint[] { 4, 6, 2, 5 })
            r.Cmd.Destroy(id);
        r.Apply("stack view remove all pages");
        events.AddRange(r.Frame(40));
        s.Check(Shown("no pages") == -1, "no pages: nothing shows");
        Page(r, 7, V, 0, 5);
        r.Cmd.SetI32(V, Protocol.PropertyId.Value, 0);
        r.Apply("stack view first page again");
        events.AddRange(r.Frame(40));
        s.Check(Shown("first page again") == 5, "the first page of an empty stack shows");

        // CLIP: the pages are not clipped by the view itself, the CLIP pin does it.
        r.Cmd.Destroy(V);
        r.Apply("stack view destroy");
        events.Clear();
        const uint V2 = 30;
        r.Widget(V2, Protocol.ElementType.StackView, HV + 1, 450, 350, 200, 100, null, 1);
        Page(r, Wide, V2, 0, 3, 300, 100);
        r.Cmd.SetI32(V2, Protocol.PropertyId.Value, 0);
        r.Apply("stack view wide page");
        r.Frame(5);
        using (var a = s.Grab(r.W, "stack-view.png"))
            s.Check(PageAt(a, 700, 400) == 3, "a page wider than the view shows beyond it (no clip by default)");
        r.Cmd.SetBool(V2, Protocol.PropertyId.Clip, true);
        r.Apply("stack view clip");
        r.Frame(3);
        using (var a = s.Grab(r.W, "stack-view.png"))
            s.Check(PageAt(a, 700, 400) == -1 && PageAt(a, 500, 400) == 3, "CLIP on: the page ends at the view");
        r.Cmd.SetBool(V2, Protocol.PropertyId.Clip, false);

        // The debug overlay draws the children of the host: the part of the page outside the frame is tinted.
        r.Cmd.SetBool(V2, Protocol.PropertyId.Debug, true);
        r.Apply("stack view debug");
        r.Frame(5);
        using (var a = s.Grab(r.W, "stack-view.png"))
            s.Check(PageAt(a, 700, 400) == -1 && !IsBg(Px(a, 700, 400)),
                $"DEBUG: the part of the page outside the frame is marked as overflow ({Px(a, 700, 400)})");

        r.Cmd.Destroy(V2);
        r.Apply("stack view 2 destroy");
        r.Finish();
    }

    // --- Drawer ---

    // 200 wide (left, right) or 150 high (top, bottom) in the 800 x 600 window; the dimming is 0x2A2A2A, the panel 0x383838.
    private static bool IsPanel(Color c) => Near(c, 0x38, 0x38, 0x38, 5);
    private static bool IsDim(Color c) => Near(c, 0x2A, 0x2A, 0x2A, 4);

    private static void RunDrawer(Scenario s)
    {
        const uint D = 1, HD = 150, Back = 2, Child1 = 3;
        var r = new Rig(s, "VL.Qt drawer test");
        // Something to dim: an orange rectangle in the middle of the window.
        r.Cmd.Create(Back, Protocol.ElementType.Rectangle);
        r.Cmd.SetPlace(Back, 300, 200, 200, 200);
        r.Cmd.SetColor(Back, Protocol.PropertyId.Color, 1, 0.6f, 0, 1);
        r.Cmd.Reparent(Back, 0, 0);
        r.Widget(D, Protocol.ElementType.Drawer, HD, 0, 0, 200, 150, null, 1);
        Page(r, Child1, D, 0, 1, 60, 60);
        r.Apply("drawer create");
        r.Away();
        var events = new List<Rec>();
        events.AddRange(r.Frame(5));

        Bitmap Grab() => s.Grab(r.W, "drawer.png");

        // Closed: the window shows the orange rectangle, nothing of the panel.
        using (var a = Grab())
            s.Check(IsOrange(Px(a, 400, 300)) && IsBg(Px(a, 100, 300)), $"closed: no panel, no dimming ({Px(a, 100, 300)})");

        // --- Edge Left (the default): an edge drag past the half opens it.
        events.AddRange(Drag(r, 3, 300, 150, 300, 10));
        var v = Values(events, HD);
        s.Check(v.Count == 1 && v[0].ValueType == Protocol.ValueType.Bool && v[0].Bool, $"an edge drag past the half sends open ({S(events)})");
        using (var a = Grab())
        {
            s.Check(IsPanel(Px(a, 150, 300)), $"open: the panel is at the left edge ({Px(a, 150, 300)})");
            s.Check(IsDim(Px(a, 400, 300)), $"open and modal: the window is dimmed ({Px(a, 400, 300)})");
            s.Check(Near(Px(a, 8 + 30, 4 + 30), 0x40, 0xC0, 0x40), $"open: the child sits in the panel ({Px(a, 38, 34)})");
        }
        events.Clear();

        // A press outside closes it (modal: on the dimmed window).
        r.Click(600, 300);
        events.AddRange(r.Frame(40));
        v = Values(events, HD);
        s.Check(v.Count == 1 && !v[0].Bool, $"a press outside sends closed ({S(events)})");
        using (var a = Grab())
            s.Check(IsOrange(Px(a, 400, 300)) && IsBg(Px(a, 100, 300)), $"closed again: no panel, no dimming ({Px(a, 100, 300)})");
        events.Clear();

        // An edge drag that does not reach the half snaps back: no event, still closed. A Qt Drawer also opens or closes on a drag faster
        // than 300 px/s, whatever its length: the short drags take 30 ms a step (about 120 px/s), the default 12 ms is at that threshold.
        events.AddRange(Drag(r, 3, 300, 40, 300, 10, stepMs: SlowStepMs));
        s.Check(Values(events, HD).Count == 0, $"a short edge drag sends nothing ({S(events)})");
        using (var a = Grab())
            s.Check(IsOrange(Px(a, 400, 300)) && IsBg(Px(a, 100, 300)), "a short edge drag: still closed");
        events.Clear();

        // SET VALUE opens and closes (animated), no echo. The Qt Drawer of the short drag may still be closing at this moment: its
        // animation ends a moment of wall time after its last step, so the frames alone do not show the opening.
        r.Cmd.SetBool(D, Protocol.PropertyId.Value, true);
        r.Apply("drawer open");
        s.PumpUntil(() => { using var a = Grab(); return IsPanel(Px(a, 150, 300)) && IsDim(Px(a, 400, 300)); }, 3,
            () => events.AddRange(r.Frame(1)));
        using (var a = Grab())
            s.Check(IsPanel(Px(a, 150, 300)) && IsDim(Px(a, 400, 300)), $"SET VALUE true right after a short edge drag: open ({Px(a, 150, 300)})");
        r.Cmd.SetBool(D, Protocol.PropertyId.Value, false);
        r.Apply("drawer close");
        events.AddRange(r.Frame(40));
        using (var a = Grab())
            s.Check(IsBg(Px(a, 100, 300)) && IsOrange(Px(a, 400, 300)), "SET VALUE false: closed");
        s.Check(NoValues(events), $"SET VALUE does not echo ({S(events)})");
        events.Clear();

        // The same with SET VALUE true at once after the release, while the Qt Drawer is still closing: it opens when it has closed.
        events.AddRange(Drag(r, 3, 300, 40, 300, 10, settle: 1, releaseWaitMs: 0, stepMs: SlowStepMs));
        r.Cmd.SetBool(D, Protocol.PropertyId.Value, true);
        r.Apply("drawer open at once after the short drag");
        // The opening starts when the closing has ended, so it takes a little wall time.
        s.PumpUntil(() => { using var a = Grab(); return IsPanel(Px(a, 150, 300)) && IsDim(Px(a, 400, 300)); }, 3);
        events.AddRange(r.Frame(1));
        using (var a = Grab())
            s.Check(IsPanel(Px(a, 150, 300)) && IsDim(Px(a, 400, 300)), $"SET VALUE true at once after a short edge drag: open ({Px(a, 150, 300)})");

        // A drag on the open panel that stays past the half snaps back open: no event, and SET VALUE false closes it.
        events.AddRange(Drag(r, 190, 300, 150, 300, 10, stepMs: SlowStepMs));
        s.Check(NoValues(events), $"a short drag to close sends nothing ({S(events)})");
        using (var a = Grab())
            s.Check(IsPanel(Px(a, 150, 300)) && IsDim(Px(a, 400, 300)), $"a short drag to close: still open ({Px(a, 150, 300)})");
        r.Cmd.SetBool(D, Protocol.PropertyId.Value, false);
        r.Apply("drawer close after the short drag to close");
        events.AddRange(r.Frame(40));
        using (var a = Grab())
            s.Check(IsBg(Px(a, 100, 300)) && IsOrange(Px(a, 400, 300)), "SET VALUE false after a short drag to close: closed");
        s.Check(NoValues(events), $"neither SET VALUE nor the snapped-back drags echo ({S(events)})");
        events.Clear();

        // Escape closes an open drawer.
        r.Cmd.SetBool(D, Protocol.PropertyId.Value, true);
        r.Apply("drawer open for escape");
        events.AddRange(r.Frame(40));
        r.Key(KeyEscape);
        events.AddRange(r.Frame(40));
        v = Values(events, HD);
        s.Check(v.Count == 1 && !v[0].Bool, $"Escape sends closed ({S(events)})");
        using (var a = Grab())
            s.Check(IsBg(Px(a, 100, 300)), "Escape: closed");
        events.Clear();

        // --- SIZE: the width counts for the left edge.
        r.Cmd.SetVec2(D, Protocol.PropertyId.Size, 300, 150);
        r.Cmd.SetBool(D, Protocol.PropertyId.Value, true);
        r.Apply("drawer size 300 open");
        events.AddRange(r.Frame(40));
        using (var a = Grab())
        {
            s.Check(IsPanel(Px(a, 250, 300)) && !IsPanel(Px(a, 320, 300)), $"SIZE 300: the panel is 300 wide (x 250 {Px(a, 250, 300)}, x 320 {Px(a, 320, 300)})");
            s.Check(IsPanel(Px(a, 100, 590)), "left edge: as high as the window");
        }
        r.Cmd.SetVec2(D, Protocol.PropertyId.Size, 200, 150);
        r.Apply("drawer size 200");
        events.AddRange(r.Frame(10));
        using (var a = Grab())
            s.Check(IsPanel(Px(a, 150, 300)) && !IsPanel(Px(a, 250, 300)), "SIZE 200: the panel is 200 wide again");

        // --- MODAL off: no dimming; a press outside still closes.
        r.Cmd.SetBool(D, Protocol.PropertyId.Modal, false);
        r.Apply("drawer not modal");
        events.AddRange(r.Frame(10));
        using (var a = Grab())
            s.Check(IsPanel(Px(a, 150, 300)) && IsOrange(Px(a, 400, 300)), $"MODAL off: open without dimming ({Px(a, 400, 300)})");
        events.Clear();
        r.Click(700, 500);
        events.AddRange(r.Frame(40));
        v = Values(events, HD);
        s.Check(v.Count == 1 && !v[0].Bool, $"MODAL off: a press outside closes it ({S(events)})");
        events.Clear();
        events.AddRange(Drag(r, 3, 300, 150, 300, 10));
        v = Values(events, HD);
        s.Check(v.Count == 1 && v[0].Bool, $"MODAL off: the edge drag opens it ({S(events)})");
        using (var a = Grab())
            s.Check(IsPanel(Px(a, 150, 300)) && IsOrange(Px(a, 400, 300)), "MODAL off: open without dimming after the drag");
        events.Clear();
        r.Cmd.SetBool(D, Protocol.PropertyId.Value, false);
        r.Cmd.SetBool(D, Protocol.PropertyId.Modal, true);
        r.Apply("drawer close, modal again");
        events.AddRange(r.Frame(40));
        s.Check(NoValues(events), $"SET VALUE does not echo ({S(events)})");

        // --- INTERACTIVE off: no drag, no press outside, no Escape; SET VALUE works.
        r.Cmd.SetBool(D, Protocol.PropertyId.Interactive, false);
        r.Apply("drawer not interactive");
        events.AddRange(Drag(r, 3, 300, 150, 300, 10));
        s.Check(NoValues(events), $"INTERACTIVE off: the edge drag sends nothing ({S(events)})");
        using (var a = Grab())
            s.Check(IsBg(Px(a, 100, 300)), "INTERACTIVE off: the edge drag does not open it");
        r.Cmd.SetBool(D, Protocol.PropertyId.Value, true);
        r.Apply("drawer open, not interactive");
        events.AddRange(r.Frame(40));
        r.Click(600, 300);
        events.AddRange(r.Frame(40));
        r.Key(KeyEscape);
        events.AddRange(r.Frame(40));
        s.Check(NoValues(events), $"INTERACTIVE off: a press outside and Escape send nothing ({S(events)})");
        using (var a = Grab())
            s.Check(IsPanel(Px(a, 150, 300)), "INTERACTIVE off: still open after a press outside and Escape");
        r.Cmd.SetBool(D, Protocol.PropertyId.Value, false);
        r.Cmd.SetBool(D, Protocol.PropertyId.Interactive, true);
        r.Apply("drawer close, interactive again");
        events.AddRange(r.Frame(40));
        s.Check(NoValues(events), $"SET VALUE does not echo ({S(events)})");

        // --- The other edges: Right (4), Top (1), Bottom (8). SIZE (200, 150): the width for left and right, the height for top and bottom.
        EdgeCase(r, s, D, HD, events, 4, "right", (797, 300, 600, 300), (700, 300), (150, 300));
        EdgeCase(r, s, D, HD, events, 1, "top", (400, 3, 400, 100), (400, 100), (400, 450));
        EdgeCase(r, s, D, HD, events, 8, "bottom", (400, 597, 400, 500), (400, 500), (400, 200));

        // An unknown edge is refused.
        r.Cmd.SetI32(D, Protocol.PropertyId.Edge, 3);
        var rc = Native.Apply(r.W, r.Cmd.EndFrame());
        r.Cmd.Clear();
        s.Check(rc != 0, "EDGE 3 (two edges) is refused");

        r.Cmd.Destroy(D);
        r.Apply("drawer destroy");
        r.Finish();
    }

    /// <summary>One edge: the drag opens it, the panel is where the edge is, a press outside closes it.</summary>
    private static void EdgeCase(Rig r, Scenario s, uint d, uint h, List<Rec> events, int edge, string name,
        (float X0, float Y0, float X1, float Y1) drag, (int X, int Y) inside, (int X, int Y) outside)
    {
        events.Clear();
        r.Cmd.SetI32(d, Protocol.PropertyId.Edge, edge);
        r.Apply($"drawer edge {name}");
        events.AddRange(r.Frame(10));
        s.Check(NoValues(events), $"{name}: EDGE does not send an event ({S(events)})");
        events.AddRange(Drag(r, drag.X0, drag.Y0, drag.X1, drag.Y1, 10));
        var v = Values(events, h);
        s.Check(v.Count == 1 && v[0].Bool, $"{name}: the edge drag opens it ({S(events)})");
        using (var a = s.Grab(r.W, "drawer.png"))
        {
            s.Check(IsPanel(Px(a, inside.X, inside.Y)), $"{name}: the panel is at the {name} edge ({Px(a, inside.X, inside.Y)})");
            s.Check(!IsPanel(Px(a, outside.X, outside.Y)), $"{name}: the panel does not reach the middle ({Px(a, outside.X, outside.Y)})");
            s.Check(IsDim(Px(a, 400, 300)) || IsDim(Px(a, outside.X, outside.Y)), $"{name}: the window is dimmed");
        }
        events.Clear();
        r.Click(outside.X, outside.Y);
        events.AddRange(r.Frame(40));
        v = Values(events, h);
        s.Check(v.Count == 1 && !v[0].Bool, $"{name}: a press outside closes it ({S(events)})");
        using (var a = s.Grab(r.W, "drawer.png"))
            s.Check(IsBg(Px(a, inside.X, inside.Y)) && IsOrange(Px(a, 400, 300)), $"{name}: closed ({Px(a, inside.X, inside.Y)})");
        events.Clear();
    }

    // --- Moving pages, destroying hosts ---

    private static void RunHosts(Scenario s)
    {
        const uint A = 1, B = 2, St = 3, Tabs = 4, Dr = 5;
        var r = new Rig(s, "VL.Qt navigation hosts test");
        r.Widget(A, Protocol.ElementType.SwipeView, 160, 20, 20, 300, 200, null, 0);
        r.Widget(B, Protocol.ElementType.SwipeView, 161, 340, 20, 300, 200, null, 1);
        r.Widget(St, Protocol.ElementType.StackView, 162, 20, 240, 300, 200, null, 2);
        r.Widget(Tabs, Protocol.ElementType.TabBar, 163, 340, 240, 300, 32, null, 3);
        r.Widget(Dr, Protocol.ElementType.Drawer, 164, 0, 0, 200, 150, null, 4);
        Page(r, 10, A, 0, 0);
        Page(r, 11, A, 1, 1);
        Page(r, 12, B, 0, 2);
        Page(r, 13, St, 0, 3);
        Page(r, 14, St, 1, 4);
        Child(r, 15, Protocol.ElementType.TabButton, Tabs, 0, "One");
        Child(r, 16, Protocol.ElementType.TabButton, Tabs, 1, "Two");
        Page(r, 17, Dr, 0, 5, 60, 60);
        r.Apply("hosts create");
        r.Away();
        var events = new List<Rec>();
        events.AddRange(r.Frame(40));

        int Shown(int x, int y)
        {
            r.Frame(2);
            using var a = s.Grab(r.W, "navigation-hosts.png");
            return PageAt(a, x, y);
        }

        s.Check(Shown(150, 100) == 0 && Shown(500, 100) == 2 && Shown(150, 300) == 3, "start: A shows page 10, B page 12, the stack page 13");

        // A page moves from one SwipeView to the other (index 1: after the page it has), the old host closes the gap.
        r.Cmd.Reparent(10, B, 1);
        r.Apply("hosts move page A -> B");
        r.Frame(40);
        s.Check(Shown(150, 100) == 1, "A has one page left, the page 11 shows");
        r.Cmd.SetI32(B, Protocol.PropertyId.Value, 1);
        r.Apply("hosts B value 1");
        r.Frame(40);
        s.Check(Shown(500, 100) == 0, "the moved page shows in B at index 1");

        // A page moves from a SwipeView into the StackView, one of the stack into a SwipeView.
        r.Cmd.Reparent(11, St, 2);
        r.Cmd.Reparent(14, A, 0);
        r.Apply("hosts move page to stack, from stack");
        r.Cmd.SetI32(St, Protocol.PropertyId.Value, 1);
        r.Cmd.SetI32(A, Protocol.PropertyId.Value, 0);
        r.Apply("hosts values");
        r.Frame(40);
        s.Check(Shown(150, 100) == 4, "the page of the stack shows in A");
        s.Check(Shown(150, 300) == 1, "the page of A is the second of the stack and shows (VALUE 1)");

        // A tab moves to another bar's place: out of the TabBar into the scene (a free element), and a page out of a host to the root.
        r.Cmd.Reparent(16, 0, 5);
        r.Cmd.Reparent(12, 0, 6);
        r.Cmd.SetPlace(12, 700, 500, 60, 60);
        r.Apply("hosts to the root");
        r.Frame(5);
        s.Check(Shown(730, 530) == 2, "a page taken out of its host is a free element at its own place");

        // A page back into a host.
        r.Cmd.Reparent(12, A, 1);
        r.Apply("hosts page back into a host");
        r.Frame(40);
        s.Check(Shown(730, 530) == -1, "the page back in a host leaves its place in the scene");

        // A host destroyed with its children: no crash, the rest still draws.
        r.Cmd.Destroy(A);
        r.Apply("hosts destroy swipe view");
        r.Frame(3);
        r.Cmd.Destroy(St);
        r.Apply("hosts destroy stack view");
        r.Frame(3);
        r.Cmd.Destroy(Tabs);
        r.Apply("hosts destroy tab bar");
        r.Frame(3);
        s.Check(Shown(500, 100) == 0, "the other SwipeView is untouched");
        // An open drawer with content, destroyed.
        r.Cmd.SetBool(Dr, Protocol.PropertyId.Value, true);
        r.Apply("hosts drawer open");
        r.Frame(40);
        r.Cmd.Destroy(Dr);
        r.Apply("hosts destroy drawer");
        r.Frame(10);
        using (var a = s.Grab(r.W, "navigation-hosts.png"))
            s.Check(!IsDim(Px(a, 400, 400)) && !IsPanel(Px(a, 100, 300)), "the destroyed drawer is gone with its dimming");
        events.AddRange(r.Frame(3));
        s.Check(NoValues(events), $"no events from the destroyed hosts ({S(events)})");

        // RESET with hosts that hold children, then the same again.
        r.Cmd.ResetScene();
        r.Apply("hosts reset");
        r.Frame(3);
        r.Widget(A, Protocol.ElementType.SwipeView, 160, 20, 20, 300, 200, null, 0);
        Page(r, 10, A, 0, 0);
        r.Widget(Dr, Protocol.ElementType.Drawer, 164, 0, 0, 200, 150, null, 1);
        Page(r, 17, Dr, 0, 5, 60, 60);
        r.Cmd.SetBool(Dr, Protocol.PropertyId.Value, true);
        r.Apply("hosts again");
        r.Frame(40);
        r.Cmd.ResetScene();
        r.Apply("hosts reset again");
        r.Frame(3);
        r.Finish();
    }
}
