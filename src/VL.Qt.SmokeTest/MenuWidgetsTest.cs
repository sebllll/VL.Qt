using NUnit.Framework;
using Stride.Core.Mathematics;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using VL.Qt;
using VL.Qt.Interop;
using VL.Qt.Styles;
using VL.Qt.Wire;
using static Pixels;
using Color = System.Drawing.Color;
using Rec = WidgetRec;
using Rig = WidgetRig;

// Menu, MenuItem, MenuBar, MenuSeparator and ToolSeparator: raw protocol against QtNative with the base style (protocol.md "Menu"). What Qt
// does is read from the pixels and the events: a MenuBar entry opens its menu below it (click, SET VALUE without echo), a submenu opens by
// click and by hover, a triggered MenuItem sends EVENT_CLICK (and EVENT_VALUE for a checkable one) and closes the whole cascade (EVENT_VALUE
// false for every open menu), a Menu of its own stands at its host's origin without taking space, the width of a menu follows its widest item
// and a change of text, items change their order, a MenuBar takes only Menus (-8), the separators have the size of their kind, SET_STYLE
// reaches the panel. The items report their place as EVENT_SCENE_BOUNDS when the menu shows. The hover delay of a submenu is a timer of
// Qt on the wall clock; everything else runs per frame (1/60 s) in the pump. Grabs go to build/smoke/.
[TestFixture, NonParallelizable]
public static class MenuWidgetsTest
{
    /// <summary>MenuBar: entry opens its menu below it (click, SET VALUE), switching menus, submenu by click and hover, trigger, checkable, cascade.</summary>
    [Test, Category("menu-bar")]
    public static void MenuBar() => Scenario.Run(RunMenuBar);

    /// <summary>Menu of its own: at its host, no space and no hit area for the host, policy, width from the widest item and text, order, SET_STYLE.</summary>
    [Test, Category("menu-popup")]
    public static void MenuPopup() => Scenario.Run(RunMenuPopup);

    /// <summary>MenuBar takes only Menus (-8); ToolSeparator size by ORIENTATION; MenuSeparator is a thin line across the menu.</summary>
    [Test, Category("menu-separators")]
    public static void Separators() => Scenario.Run(RunSeparators);

    private const int KeyEscape = 0x01000000;

    // Handles.
    private const uint HBar = 301, HFile = 302, HNew = 303, HOpen = 304, HSep = 305, HAuto = 306, HRecent = 307, HOne = 308, HTwo = 309,
        HEdit = 310, HUndo = 311;

    private static bool IsPanel(Color c) => Near(c, 0x38, 0x38, 0x38, 5);

    private static string S(IEnumerable<Rec> recs) => string.Join("; ", System.Linq.Enumerable.Select(recs, r => r.Describe()));

    /// <summary>The rig, the events since the last <c>Clear</c> and the last EVENT_SCENE_BOUNDS of every handle.</summary>
    private sealed class Ctx
    {
        public readonly Scenario S;
        public readonly Rig R;
        public readonly List<Rec> Ev = new();
        private readonly Dictionary<uint, (float X, float Y, float W, float H)> _bounds = new();

        public Ctx(Scenario s, string title)
        {
            S = s;
            R = new Rig(s, title);
        }

        public void Pump(int frames = 10)
        {
            foreach (var e in R.Frame(frames))
            {
                Ev.Add(e);
                if (e.Event == Protocol.EventId.SceneBounds)
                    _bounds[e.Handle] = (e.F(0), e.F(1), e.F(2), e.F(3));
            }
        }

        public (float X, float Y, float W, float H) Bounds(uint handle)
            => _bounds.TryGetValue(handle, out var b) ? b : (float.NaN, float.NaN, float.NaN, float.NaN);

        public (float X, float Y) Centre(uint handle)
        {
            var b = Bounds(handle);
            return (b.X + b.W / 2, b.Y + b.H / 2);
        }

        public void Apply(string what)
        {
            R.Apply(what);
            Pump();
        }

        public void Click(float x, float y)
        {
            R.Click(x, y);
            Pump();
        }

        public void ClickOn(uint handle)
        {
            var (x, y) = Centre(handle);
            Click(x, y);
        }

        public void Key(int key)
        {
            R.Key(key);
            Pump();
        }

        public void Set(uint id, bool open, string what)
        {
            R.Cmd.SetBool(id, Protocol.PropertyId.Value, open);
            Apply(what);
        }

        public Bitmap Grab(string name) => S.Grab(R.W, name);

        public bool PanelAt(int x, int y, string name = "menu.png")
        {
            using var a = Grab(name);
            return IsPanel(Px(a, x, y));
        }

        /// <summary>Count of pixels of a region that are not the window background.</summary>
        public int Lit(int x0, int y0, int x1, int y1, string name = "menu.png")
        {
            using var a = Grab(name);
            int n = 0;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (!IsBg(Px(a, x, y)))
                        n++;
            return n;
        }

        /// <summary>Count of light pixels (the 0xE0E0E0 of text and check mark) of a region.</summary>
        public int Bright(int x0, int y0, int x1, int y1, string name = "menu.png")
        {
            using var a = Grab(name);
            int n = 0;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = Px(a, x, y);
                    if (p.R > 0xB0 && p.G > 0xB0 && p.B > 0xB0)
                        n++;
                }
            return n;
        }

        /// <summary>Pumps (wall clock) until <paramref name="done"/> holds; the events on the way are kept.</summary>
        public bool Wait(Func<bool> done, double seconds = 3) => S.PumpUntil(done, seconds, () =>
        {
            Pump(1);
            Thread.Sleep(2);
        });

        public int Clicks(uint handle)
        {
            int n = 0;
            foreach (var r in Ev)
                if (r.Event == Protocol.EventId.Click && r.Handle == handle)
                    n += (int)r.U32;
            return n;
        }

        /// <summary>The EVENT_VALUE bools of one element in order: "1" for true, "0" for false.</summary>
        public string Vals(uint handle)
        {
            var parts = new List<string>();
            foreach (var r in Ev)
                if (r.Event == Protocol.EventId.Value && r.Handle == handle)
                    parts.Add(r.Bool ? "1" : "0");
            return string.Join(",", parts);
        }

        public bool Values(params (uint Handle, string Expected)[] expected)
        {
            foreach (var (h, e) in expected)
                if (Vals(h) != e)
                    return false;
            return true;
        }

        /// <summary>Value and click records in order, for the message of a failed check.</summary>
        public string Dump()
        {
            var parts = new List<string>();
            foreach (var r in Ev)
                if (r.Event == Protocol.EventId.Value)
                    parts.Add($"V{r.Handle}={(r.Bool ? 1 : 0)}");
                else if (r.Event == Protocol.EventId.Click)
                    parts.Add($"C{r.Handle}");
            return string.Join(" ", parts);
        }

        public string AllValues(params uint[] handles)
        {
            var parts = new List<string>();
            foreach (var h in handles)
                parts.Add($"h{h}=[{Vals(h)}]");
            return string.Join(" ", parts);
        }
    }

    private static void Make(Ctx c, uint id, ushort type, uint handle, uint parent, uint order, string? text = null, string? title = null)
    {
        var cmd = c.R.Cmd;
        cmd.Create(id, type);
        BaseStyle.Write(cmd, id); // like the Reconciler
        if (text != null)
            cmd.SetString(id, Protocol.PropertyId.Text, text);
        if (title != null)
            cmd.SetString(id, Protocol.PropertyId.Title, title);
        cmd.Reparent(id, parent, order);
        cmd.Bind(id, handle);
    }

    // --- MenuBar ---

    private static Ctx BuildBar(Scenario s, string title)
    {
        var c = new Ctx(s, title);
        var cmd = c.R.Cmd;
        Make(c, 1, Protocol.ElementType.MenuBar, HBar, 0, 0);
        cmd.SetPlace(1, 50, 50, 0, 0);
        Make(c, 2, Protocol.ElementType.Menu, HFile, 1, 0, null, "File");
        Make(c, 3, Protocol.ElementType.MenuItem, HNew, 2, 0, "New");
        Make(c, 4, Protocol.ElementType.MenuItem, HOpen, 2, 1, "Open a long file");
        Make(c, 5, Protocol.ElementType.MenuSeparator, HSep, 2, 2);
        Make(c, 6, Protocol.ElementType.MenuItem, HAuto, 2, 3, "Auto");
        cmd.SetBool(6, Protocol.PropertyId.Checkable, true);
        Make(c, 7, Protocol.ElementType.Menu, HRecent, 2, 4, null, "Recent");
        Make(c, 8, Protocol.ElementType.MenuItem, HOne, 7, 0, "One");
        Make(c, 9, Protocol.ElementType.MenuItem, HTwo, 7, 1, "Two");
        Make(c, 10, Protocol.ElementType.Menu, HEdit, 1, 1, null, "Edit");
        Make(c, 11, Protocol.ElementType.MenuItem, HUndo, 10, 0, "Undo");
        c.Apply("menubar create");
        c.R.Away();
        c.Pump(5);

        return c;
    }

    // MenuBar at (50, 50): File (New, Open a long file, separator, Auto [checkable], Recent > One, Two) and Edit (Undo). The first entry lies at
    // x 58..93 (bar padding 8, entry padding 8, text), the entries are as high as the bar minus its padding (centre y 67).
    private static void RunMenuBar(Scenario s)
    {
        var c = BuildBar(s, "VL.Qt menubar test");
        var cmd = c.R.Cmd;

        var bar = c.R.Measured(HBar);
        s.Check(bar is { } b && b.W > 60 && b.H >= 24, $"the bar has the implicit size of its entries ({bar})");
        float barW = bar?.W ?? 0, barH = bar?.H ?? 0;
        float fileX = 76, editX = 50 + barW - 26, entryY = 50 + barH / 2; // centres of the entries
        // The panel strip left of the items of a menu (padding 8, border 1): inside the menu, on the panel colour.
        bool Shown(uint handle)
        {
            var b = c.Bounds(handle);
            return c.PanelAt((int)b.X - 4, (int)b.Y + 10, "menubar.png");
        }
        // The entry of a submenu is an item of Qt's own without a handle: it follows the item above it (no spacing) and is as high as it.
        (float X, float Y, float W, float H) RecentEntry()
        {
            var a = c.Bounds(HAuto);
            return (a.X, a.Y + a.H, a.W, a.H);
        }
        void ClickRecent()
        {
            var e = RecentEntry();
            c.Click(e.X + e.W / 2, e.Y + e.H / 2);
        }

        s.Check(c.Lit(20, 20, 700, 500, "menubar.png") > 100 && !c.PanelAt(62, 100, "menubar.png"), "start: only the bar shows, no menu is open");
        s.Check(c.Ev.FindAll(e => e.Event == Protocol.EventId.Value).Count == 0, $"start: no EVENT_VALUE ({c.Dump()})");

        // A click on the entry opens the menu below it and sends true.
        c.Ev.Clear();
        c.Click(fileX, entryY);
        s.Check(c.Vals(HFile) == "1" && c.PanelAt(62, 100, "menubar.png"), $"a click on File opens the menu and sends true ({c.AllValues(HFile, HEdit)})");
        var open = c.Bounds(HOpen);
        var file = c.R.Measured(HFile);
        var neu = c.Bounds(HNew);
        s.Check(Math.Abs(neu.X - 66) <= 1 && neu.Y >= 50 + barH - 3 && neu.Y <= 50 + barH + 8,
            $"the menu lies below its entry: first item at ({neu.X}, {neu.Y}), the bar ends at y {50 + barH}, the entry starts at x 58");
        s.Check(file is { } f && Math.Abs(f.W - (open.W + 16)) < 1.5 && Math.Abs(open.W - c.Bounds(HAuto).W) < 0.5,
            $"the menu is as wide as its widest item plus padding: {file}, widest item {open.W}");
        using (var a = c.Grab("menubar-file.png"))
        {
            // The check mark of a checkable item is missing while unchecked; the arrow of the submenu entry shows.
            var rec = RecentEntry();
            int lit = 0;
            for (int x = (int)(rec.X + rec.W - 24); x < (int)(rec.X + rec.W - 4); x++)
                for (int y = (int)rec.Y; y < (int)(rec.Y + rec.H); y++)
                    if (Px(a, x, y).R > 0x70)
                        lit++;
            s.Check(lit > 5, $"the submenu entry has an arrow ({lit} light pixels)");
        }

        // A second click on the entry closes it again (Qt's bar entry toggles).
        c.Ev.Clear();
        c.Key(KeyEscape);
        s.Check(c.Vals(HFile) == "0" && !c.PanelAt(62, 100, "menubar.png"), $"Escape closes the menu and sends false ({c.AllValues(HFile)})");

        // SET VALUE opens and closes below the entry and never echoes.
        c.Ev.Clear();
        c.Set(2, true, "File value true");
        s.Check(c.PanelAt(62, 100, "menubar.png"), "SET VALUE true opens the menu of the bar below its entry");
        c.Set(2, false, "File value false");
        s.Check(!c.PanelAt(62, 100, "menubar.png"), "SET VALUE false closes it");
        s.Check(c.Vals(HFile) == "", $"SET VALUE does not echo ({c.AllValues(HFile)})");

        // The second menu opens at its own entry, and a click on its entry while File is open switches.
        c.Ev.Clear();
        c.Click(editX, entryY);
        var undo = c.Bounds(HUndo);
        s.Check(c.Vals(HEdit) == "1" && Shown(HUndo) && undo.X > 85 && undo.X < 110, $"Edit opens below its own entry: Undo at x {undo.X} ({c.AllValues(HEdit)})");
        // The pointer moving from an open entry to another one switches the menu (Qt's bar); a press on the open entry closes it again.
        c.R.Mouse(TestProtocol.Mouse.Move, fileX, entryY);
        c.Pump();
        s.Check(Shown(HNew) && c.Vals(HEdit) == "1,0" && c.Vals(HFile) == "1",
            $"the pointer on File while Edit is open closes Edit and opens File ({c.Dump()})");
        c.Ev.Clear();
        c.R.Mouse(TestProtocol.Mouse.Press, fileX, entryY);
        c.R.Mouse(TestProtocol.Mouse.Release, fileX, entryY);
        c.Pump();
        s.Check(!Shown(HNew) && c.Vals(HFile) == "0", $"a press on the entry of the open menu closes it ({c.Dump()})");
        c.Key(KeyEscape);

        // A submenu by click: the entry opens it to the right of the menu and sends true; a press outside closes everything.
        c.Ev.Clear();
        c.Click(fileX, entryY);
        ClickRecent();
        var one = c.Bounds(HOne);
        s.Check(c.Vals(HRecent) == "1" && !float.IsNaN(one.X) && one.X > neu.X + neu.W && Shown(HOne),
            $"a click on the submenu entry opens it right of the menu: One at ({one.X}, {one.Y}) ({c.AllValues(HFile, HRecent)})");
        // A press outside closes the topmost menu (Qt gives it to the popup shown last), the second one the menu below.
        c.Ev.Clear();
        c.Click(600, 450);
        s.Check(c.Vals(HRecent) == "0" && c.Vals(HFile) == "" && Shown(HNew) && !Shown(HOne), $"a press outside closes the submenu first ({c.Dump()})");
        c.Click(600, 450);
        s.Check(c.Vals(HFile) == "0" && c.Vals(HRecent) == "0" && !Shown(HNew), $"the second press outside closes the menu ({c.Dump()})");

        // A submenu by hover: only the pointer on the entry (Qt waits for its own delay).
        c.Ev.Clear();
        c.Click(fileX, entryY);
        var re = RecentEntry();
        var rc = (X: re.X + re.W / 2, Y: re.Y + re.H / 2);
        c.R.Mouse(TestProtocol.Mouse.Move, rc.X - 30, rc.Y - 40); // an item above first, so the entry gets a real enter
        c.Pump(3);
        c.R.Mouse(TestProtocol.Mouse.Move, rc.X - 30, rc.Y);
        c.R.Mouse(TestProtocol.Mouse.Move, rc.X - 28, rc.Y);
        var clock = Stopwatch.StartNew();
        bool hover = c.Wait(() => c.Vals(HRecent) == "1", 3);
        s.Check(hover, $"hover on the submenu entry opens it after Qt's delay ({clock.ElapsedMilliseconds} ms) ({c.AllValues(HRecent)})");
        if (hover)
            s.Check(c.PanelAt((int)c.Bounds(HOne).X - 4, (int)c.Bounds(HOne).Y + 10, "menubar-hover.png"), "the submenu shows after the hover");
        c.R.Mouse(TestProtocol.Mouse.Move, rc.X - 30, c.Centre(HOpen).Y); // another item closes it again
        bool left = c.Wait(() => c.Vals(HRecent) == "1,0", 3);
        s.Check(!hover || left, $"hover on another item closes the submenu again ({c.AllValues(HRecent)})");
        c.Key(KeyEscape);
        c.Key(KeyEscape);

        // MenuItem EVENT_CLICK closes the menu; File gets false.
        c.Ev.Clear();
        c.Click(fileX, entryY);
        c.ClickOn(HNew);
        s.Check(c.Clicks(HNew) == 1 && c.Vals(HFile) == "1,0" && !Shown(HNew), $"a click on New sends one click and closes the menu ({c.AllValues(HFile)}, clicks {c.Clicks(HNew)})");
        s.Check(c.Vals(HNew) == "", $"a MenuItem that is not checkable sends no EVENT_VALUE ({c.AllValues(HNew)})");

        // A disabled item does nothing.
        cmd.SetBool(3, Protocol.PropertyId.Enabled, false);
        c.Apply("New disabled");
        c.Ev.Clear();
        c.Click(fileX, entryY);
        c.ClickOn(HNew);
        s.Check(c.Clicks(HNew) == 0 && Shown(HNew), $"ENABLED off: the item takes no click and the menu stays open ({c.AllValues(HFile)}, clicks {c.Clicks(HNew)})");
        c.Key(KeyEscape);
        cmd.SetBool(3, Protocol.PropertyId.Enabled, true);
        c.Apply("New enabled");

        // Checkable: a trigger toggles and sends EVENT_VALUE and a click, and closes the menu; SET VALUE does not echo and shows as the mark.
        c.Ev.Clear();
        c.Click(fileX, entryY);
        c.ClickOn(HAuto);
        s.Check(c.Clicks(HAuto) == 1 && c.Vals(HAuto) == "1" && c.Vals(HFile) == "1,0", $"a trigger of the checkable item sends click and true, and closes the menu ({c.AllValues(HAuto, HFile)})");
        // The check mark stands in the space left of the text of a checkable item.
        int Mark()
        {
            var b = c.Bounds(HAuto);
            return c.Bright((int)b.X + 6, (int)b.Y + 3, (int)b.X + 22, (int)b.Y + (int)b.H - 3, "menubar-mark.png");
        }
        c.Ev.Clear();
        c.Click(fileX, entryY);
        int markOn = Mark();
        c.ClickOn(HAuto);
        s.Check(markOn > 5 && c.Vals(HAuto) == "0" && c.Clicks(HAuto) == 1, $"the checked item shows its mark, the second trigger sends false ({c.AllValues(HAuto)}, mark pixels {markOn})");
        c.Click(fileX, entryY);
        int markOff = Mark();
        c.Key(KeyEscape);
        s.Check(markOff == 0, $"the unchecked item shows no mark ({markOff} light pixels)");
        c.Ev.Clear();
        c.Set(6, true, "Auto value true");
        c.Set(2, true, "File value true");
        int markSet = Mark();
        s.Check(c.Vals(HAuto) == "" && markSet > 5, $"SET VALUE on the item does not echo, the mark shows ({c.AllValues(HAuto)}; mark pixels {markSet})");
        c.Set(2, false, "File value false");
        c.Set(6, false, "Auto value false");

        // The cascade: a trigger in the submenu closes both menus, every open menu sends false.
        c.Ev.Clear();
        c.Click(fileX, entryY);
        ClickRecent();
        c.ClickOn(HTwo);
        s.Check(c.Clicks(HTwo) == 1 && c.Values((HFile, "1,0"), (HRecent, "1,0")) && !Shown(HNew) && !Shown(HTwo),
            $"a trigger in the submenu closes the cascade, one false per menu ({c.AllValues(HFile, HRecent)}, clicks {c.Clicks(HTwo)})");
        s.Check(c.Clicks(HNew) == 0 && c.Clicks(HRecent) == 0, "no other item got a click");

        // ENABLED off on a menu greys its entry out: the entry takes no click.
        cmd.SetBool(10, Protocol.PropertyId.Enabled, false);
        c.Apply("Edit disabled");
        c.Ev.Clear();
        c.Click(editX, entryY);
        s.Check(c.Vals(HEdit) == "" && !c.PanelAt(100, 100, "menubar.png"), $"ENABLED off on a menu: its entry does not open it ({c.AllValues(HEdit)})");
        c.R.Finish();
    }

    // --- Menu of its own ---

    // Host at (300, 200) in the root without size; a Button below its origin at (280, 180, 100, 40). The Menu "Items": Alpha, Beta (wide), Gamma.
    private static void RunMenuPopup(Scenario s)
    {
        const uint M = 20, A = 21, B = 22, G = 23, Btn = 24, Back = 25, HM = 401, HA = 402, HB = 403, HG = 404, HBtn = 405;
        var c = new Ctx(s, "VL.Qt menu popup test");
        var cmd = c.R.Cmd;
        // Orange behind the menu shows that it does not dim.
        cmd.Create(Back, Protocol.ElementType.Rectangle);
        cmd.SetPlace(Back, 500, 400, 200, 150);
        cmd.SetColor(Back, Protocol.PropertyId.Color, 1, 0.6f, 0, 1);
        cmd.Reparent(Back, 0, 0);
        c.R.Widget(Btn, Protocol.ElementType.Button, HBtn, 280, 180, 100, 40, "Under", 1);
        Make(c, M, Protocol.ElementType.Menu, HM, 0, 2, null, "Items");
        cmd.SetPlace(M, 300, 200, 0, 0);
        Make(c, A, Protocol.ElementType.MenuItem, HA, M, 0, "Alpha");
        Make(c, B, Protocol.ElementType.MenuItem, HB, M, 1, "Beta is the widest item");
        Make(c, G, Protocol.ElementType.MenuItem, HG, M, 2, "Gamma");
        c.Apply("menu create");
        c.R.Away();
        c.Pump(5);

        float WidthOf(uint item) => c.Bounds(item).W;
        bool Shown(int x, int y) => c.PanelAt(x, y, "menu-popup.png");
        // The panel strip left of the items (menu left + 4), at a height inside the menu with two and with three items, below the button.
        bool MenuUp() => Shown(304, 240);

        s.Check(!MenuUp() && c.Vals(HM) == "", $"start: closed, no event ({c.AllValues(HM)})");

        // The host has no hit area: the button below it is clicked while the menu is closed.
        c.Click(350, 200);
        s.Check(c.Clicks(HBtn) == 1, $"a closed menu takes no hit area from its host: the button below gets the click ({c.Clicks(HBtn)})");

        // SET VALUE opens at the host: the top left of the menu is at the host's origin.
        c.Ev.Clear();
        c.Set(M, true, "menu value true");
        using (var a = c.Grab("menu-popup.png"))
        {
            int left = FirstX(a, 270, NotBg), top = FirstY(a, 420, NotBg);
            s.Check(Math.Abs(left - 300) <= 1 && Math.Abs(top - 200) <= 1, $"the menu stands at its host: top left ({left}, {top}), expected (300, 200)");
            s.Check(IsOrange(Px(a, 600, 475)) && IsBg(Px(a, 100, 100)), "a menu does not dim the window");
        }
        s.Check(c.Vals(HM) == "", $"SET VALUE does not echo ({c.AllValues(HM)})");
        var m0 = c.R.Measured(HM);
        s.Check(m0 is { } mm && Math.Abs(mm.W - (WidthOf(HB) + 16)) < 1.5 && Math.Abs(WidthOf(HA) - WidthOf(HB)) < 0.5 && Math.Abs(WidthOf(HG) - WidthOf(HB)) < 0.5,
            $"the menu is as wide as its widest item plus padding, and every item has that width: {m0}, Alpha {WidthOf(HA)}, Beta {WidthOf(HB)}, Gamma {WidthOf(HG)}");
        var a0 = c.Bounds(HA);
        s.Check(Math.Abs(a0.X - 308) <= 1 && Math.Abs(a0.Y - 204) <= 1, $"the first item lies at the padding of the menu ({a0.X}, {a0.Y}), expected (308, 204)");

        // Escape and a press outside close it by the default policy; the item below gets nothing from that press.
        c.Ev.Clear();
        c.Key(KeyEscape);
        s.Check(c.Vals(HM) == "0" && !MenuUp(), $"Escape closes and sends false ({c.AllValues(HM)})");
        c.Ev.Clear();
        c.Set(M, true, "menu value true");
        c.Ev.Clear();
        c.Click(650, 500);
        s.Check(c.Vals(HM) == "0" && !MenuUp(), $"a press outside closes and sends false ({c.Dump()}, up {MenuUp()})");

        // A trigger closes it, a click on the item below the closed menu works again.
        c.Ev.Clear();
        c.Set(M, true, "menu value true");
        c.Ev.Clear();
        c.ClickOn(HG);
        s.Check(c.Clicks(HG) == 1 && c.Vals(HM) == "0" && !MenuUp() && c.Clicks(HBtn) == 0, $"a trigger sends a click and closes the menu, the button below gets nothing ({c.AllValues(HM)}, clicks {c.Clicks(HG)}, button {c.Clicks(HBtn)})");
        c.Click(350, 200);
        s.Check(c.Clicks(HBtn) == 1, $"after the menu closed the button below works again ({c.Clicks(HBtn)})");

        // The width follows a change of text: a shorter widest item makes it narrower, a longer one wider.
        c.Set(M, true, "menu value true");
        float w0 = c.R.Measured(HM)?.W ?? 0;
        cmd.SetString(B, Protocol.PropertyId.Text, "Beta");
        c.Apply("Beta text short");
        float w1 = c.R.Measured(HM)?.W ?? 0;
        s.Check(w1 > 0 && w1 < w0 - 20, $"a shorter widest text makes the menu narrower: {w0} -> {w1}");
        using (var a = c.Grab("menu-popup-short.png"))
        {
            int right = LastX(a, 270, NotBg);
            s.Check(Math.Abs(right - (300 + w1)) <= 2, $"the panel ends at the new width: right edge {right}, expected {300 + w1:0.#}");
        }
        cmd.SetString(A, Protocol.PropertyId.Text, "Alpha with a text that is longer than all others");
        c.Apply("Alpha text long");
        float w2 = c.R.Measured(HM)?.W ?? 0;
        s.Check(w2 > w0 && Math.Abs(w2 - (WidthOf(HA) + 16)) < 1.5, $"a longer text makes the menu wider: {w1} -> {w2}, Alpha {WidthOf(HA)}");
        cmd.SetString(A, Protocol.PropertyId.Text, "Alpha");
        cmd.SetString(B, Protocol.PropertyId.Text, "Beta is the widest item");
        c.Apply("texts back");
        s.Check(Math.Abs((c.R.Measured(HM)?.W ?? 0) - w0) < 1, $"the original texts give the original width again ({c.R.Measured(HM)?.W} vs {w0})");

        // Order: Gamma to the front, then Beta behind Alpha again; read from the places after the menu was opened again.
        c.Set(M, false, "menu value false");
        cmd.Reparent(G, M, 0);
        c.Apply("Gamma first");
        c.Set(M, true, "menu value true");
        s.Check(c.Bounds(HG).Y < c.Bounds(HA).Y && c.Bounds(HA).Y < c.Bounds(HB).Y, $"order Gamma, Alpha, Beta: y {c.Bounds(HG).Y}, {c.Bounds(HA).Y}, {c.Bounds(HB).Y}");
        c.Set(M, false, "menu value false");
        cmd.Reparent(B, M, 1);
        c.Apply("Beta second");
        c.Set(M, true, "menu value true");
        s.Check(c.Bounds(HG).Y < c.Bounds(HB).Y && c.Bounds(HB).Y < c.Bounds(HA).Y, $"order Gamma, Beta, Alpha: y {c.Bounds(HG).Y}, {c.Bounds(HB).Y}, {c.Bounds(HA).Y}");
        // A reorder while the menu is open takes effect at once.
        cmd.Reparent(A, M, 0);
        c.Apply("Alpha first while open");
        s.Check(c.Bounds(HA).Y < c.Bounds(HG).Y && c.Bounds(HG).Y < c.Bounds(HB).Y, $"reorder while open: Alpha, Gamma, Beta: y {c.Bounds(HA).Y}, {c.Bounds(HG).Y}, {c.Bounds(HB).Y}");

        // Removing an item shrinks the menu; the items that stay keep working.
        float h0 = c.R.Measured(HM)?.H ?? 0;
        cmd.Destroy(G);
        c.Apply("Gamma destroyed");
        float h1 = c.R.Measured(HM)?.H ?? 0;
        s.Check(h1 > 0 && h1 < h0 - 15, $"removing an item makes the menu lower: {h0} -> {h1}");
        c.Ev.Clear();
        c.ClickOn(HA);
        s.Check(c.Clicks(HA) == 1 && c.Vals(HM) == "0", $"an item that stays works ({c.AllValues(HM)}, clicks {c.Clicks(HA)})");

        // SET_STYLE reaches the panel: the frame colour of the menu is red.
        var style = BaseStyle.Default with
        {
            Frame = BaseStyle.Default.Frame! with
            {
                Color = default(StateValues<Color4>).With(StyleStates.Normal, new Color4(1, 0, 0, 1)),
            },
        };
        StyleWriter.Write(cmd, M, style, null);
        c.Apply("menu style");
        c.Set(M, true, "menu value true");
        using (var a = c.Grab("menu-popup-style.png"))
        {
            var p = Px(a, (int)c.Bounds(HA).X - 4, (int)c.Bounds(HA).Y + 10);
            s.Check(Near(p, 0xFF, 0, 0, 12), $"SET_STYLE: the panel is red ({p})");
        }
        // Anchor Center: the centre of the menu at the host's origin.
        c.Set(M, false, "menu value false");
        cmd.SetPlace(M, 400, 300, 0, 0); // SetPlace writes the anchor too (top left): the ANCHOR comes after it
        cmd.SetI32(M, Protocol.PropertyId.Anchor, 0x84);
        c.Apply("menu anchor");
        c.Set(M, true, "menu value true");
        float mw = c.R.Measured(HM)?.W ?? 0, mh = c.R.Measured(HM)?.H ?? 0;
        using (var a = c.Grab("menu-popup-anchor.png"))
        {
            int left = FirstX(a, 300, NotBg), top = FirstY(a, 400, NotBg);
            s.Check(Math.Abs(left - (400 - mw / 2)) <= 2 && Math.Abs(top - (300 - mh / 2)) <= 2,
                $"ANCHOR Center: top left ({left}, {top}), expected ({400 - mw / 2:0.#}, {300 - mh / 2:0.#})");
        }

        // In a Column at (20, 420): a red box 300 x 30, a Menu and a green box 300 x 30. The host takes no space, so the green box lies right
        // below the red one (y 450), also while the menu is open; the menu stands at the host's origin (20, 450).
        const uint Col = 40, Above = 41, M2 = 42, Item2 = 43, Below = 44, HM2 = 410, HItem2 = 411;
        cmd.Create(Col, Protocol.ElementType.Column);
        cmd.SetPlace(Col, 20, 420, 0, 0);
        cmd.Reparent(Col, 0, 5);
        Box(c, Above, Col, 0, 300, 30, 0xE0, 0x40, 0x40);
        Make(c, M2, Protocol.ElementType.Menu, HM2, Col, 1, null, "In a column");
        Make(c, Item2, Protocol.ElementType.MenuItem, HItem2, M2, 0, "Item in a column");
        Box(c, Below, Col, 2, 300, 30, 0x40, 0xC0, 0x40);
        c.Apply("menu in a column");
        int BelowTop()
        {
            using var a = c.Grab("menu-popup-column.png");
            return FirstY(a, 290, p => Near(p, 0x40, 0xC0, 0x40));
        }
        int closedTop = BelowTop();
        s.Check(Math.Abs(closedTop - 450) <= 1, $"a closed menu in a Column takes no space: the next sibling at y {closedTop} (expected 450)");
        c.Set(M2, true, "menu in a column opens");
        s.Check(BelowTop() == closedTop, $"opening the menu moves no sibling in the Column: y {BelowTop()} (was {closedTop})");
        using (var a = c.Grab("menu-popup-column.png"))
        {
            int top = -1;
            for (int y = 440; y < 480 && top < 0; y++)
                if (IsPanel(Px(a, 24, y)))
                    top = y;
            s.Check(IsPanel(Px(a, 24, 462)) && Math.Abs(top - 450) <= 3, $"the menu stands at its slot in the Column: panel strip at x 24 from y {top}, expected 450");
        }
        c.R.Finish();
    }

    /// <summary>A Rectangle of the colour (r, g, b) at the origin of its parent.</summary>
    private static void Box(Ctx c, uint id, uint parent, uint index, float w, float h, int r, int g, int b)
    {
        c.R.Cmd.Create(id, Protocol.ElementType.Rectangle);
        c.R.Cmd.SetPlace(id, 0, 0, w, h);
        c.R.Cmd.SetColor(id, Protocol.PropertyId.Color, r / 255f, g / 255f, b / 255f, 1);
        c.R.Cmd.Reparent(id, parent, index);
    }

    private static bool NotBg(Color c) => !IsBg(c);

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

    // --- Separators and the MenuBar's children ---

    private static void RunSeparators(Scenario s)
    {
        const uint V = 30, H = 31, Bar = 32, Btn = 33, M = 34, Item = 35, Sep = 36, HV = 501, HH = 502, HB = 503, HM = 505, HI = 506, HS = 507;
        var c = new Ctx(s, "VL.Qt separator test");
        var cmd = c.R.Cmd;
        // The default orientation is Qt's, vertical; Orientation 1 is horizontal.
        Make(c, V, Protocol.ElementType.ToolSeparator, HV, 0, 0);
        cmd.SetPlace(V, 50, 50, 0, 0);
        Make(c, H, Protocol.ElementType.ToolSeparator, HH, 0, 1);
        cmd.SetPlace(H, 100, 50, 0, 0);
        cmd.SetI32(H, Protocol.PropertyId.Orientation, 1);
        Make(c, M, Protocol.ElementType.Menu, HM, 0, 2, null, "Menu");
        cmd.SetPlace(M, 300, 200, 0, 0);
        Make(c, Item, Protocol.ElementType.MenuItem, HI, M, 0, "An item of the menu");
        Make(c, Sep, Protocol.ElementType.MenuSeparator, HS, M, 1);
        Make(c, 37, Protocol.ElementType.MenuItem, 508, M, 2, "Another item");
        c.Apply("separators create");
        c.R.Away();
        c.Pump(5);

        var v = c.R.Measured(HV);
        var h = c.R.Measured(HH);
        s.Check(v is { } vv && vv.W > 0 && vv.H > vv.W, $"ToolSeparator default (vertical): taller than wide ({v})");
        s.Check(h is { } hh && hh.H > 0 && hh.W > hh.H, $"ToolSeparator ORIENTATION horizontal: wider than high ({h})");
        s.Check(v is { } v1 && h is { } h1 && Math.Abs(v1.W - h1.H) < 0.5 && Math.Abs(v1.H - h1.W) < 0.5, $"the two orientations are the same shape turned: {v} / {h}");
        // The line shows: a few lit pixels in each separator's box.
        s.Check(c.Lit(50, 50, 50 + (int)(v?.W ?? 0), 50 + (int)(v?.H ?? 0), "separators.png") > 5, "the vertical separator draws a line");
        s.Check(c.Lit(100, 50, 100 + (int)(h?.W ?? 0), 50 + (int)(h?.H ?? 0), "separators.png") > 5, "the horizontal separator draws a line");
        // The orientation changes at run time: the vertical one becomes horizontal.
        cmd.SetI32(V, Protocol.PropertyId.Orientation, 1);
        c.Apply("vertical to horizontal");
        var v2 = c.R.Measured(HV);
        s.Check(v2 is { } w && h is { } h2 && Math.Abs(w.W - h2.W) < 0.5 && Math.Abs(w.H - h2.H) < 0.5, $"ORIENTATION set at run time: now {v2} (like the horizontal one {h})");
        cmd.SetI32(V, Protocol.PropertyId.Orientation, 2);
        c.Apply("back to vertical");
        s.Check(c.R.Measured(HV) == v, $"back to vertical: {c.R.Measured(HV)} (was {v})");
        // Another orientation is refused.
        cmd.SetI32(V, Protocol.PropertyId.Orientation, 3);
        var rc = (int)Native.Apply(c.R.W, cmd.EndFrame());
        cmd.Clear();
        s.Check(rc == -7, $"ORIENTATION 3 is refused with -7 ({rc})");

        // MenuSeparator: a thin line across the menu, as wide as its items.
        c.Set(M, true, "menu value true");
        var sep = c.Bounds(HS);
        var item = c.Bounds(HI);
        s.Check(!float.IsNaN(sep.W) && sep.H > 0 && sep.H < 20 && Math.Abs(sep.W - item.W) < 0.5, $"MenuSeparator: thin ({sep.H} high) and as wide as the items of the menu ({sep.W} vs {item.W})");
        s.Check(sep.Y > item.Y + item.H - 1 && c.Bounds(508).Y >= sep.Y + sep.H - 1, $"the separator lies between the two items: y {item.Y}, {sep.Y}, {c.Bounds(508).Y}");
        c.Set(M, false, "menu value false");

        // MenuBar takes only Menus: a Button as its child is refused with -8, a Menu is accepted afterwards.
        Make(c, Bar, Protocol.ElementType.MenuBar, HB, 0, 3);
        cmd.SetPlace(Bar, 50, 300, 0, 0);
        c.Apply("bar create");
        c.R.Widget(Btn, Protocol.ElementType.Button, 504, 0, 0, 80, 30, "Button", 0);
        cmd.Reparent(Btn, Bar, 0);
        rc = (int)Native.Apply(c.R.W, cmd.EndFrame());
        cmd.Clear();
        s.Check(rc == -8, $"a MenuBar refuses a Button as its child with -8 ({rc}) {Native.LastError()}");
        Make(c, 38, Protocol.ElementType.Menu, 509, Bar, 0, null, "Only menus");
        c.Apply("bar takes a Menu");
        c.R.Finish();
    }
}
