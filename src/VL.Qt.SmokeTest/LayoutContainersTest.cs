using NUnit.Framework;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using VL.Qt;
using VL.Qt.Interop;
using VL.Qt.Wire;
using static Pixels;
using Rec = WidgetRec;
using Rig = WidgetRig;

// Frame, Pane, GroupBox, Page, ScrollView and SplitView: raw protocol against QtNative with the base style (protocol.md "Layout containers").
// What Qt does is read from the pixels and the events: the children lie free in the content of the control, inside the padding (the style's,
// or PADDING), GroupBox moves them below its title, Page puts the children at HEADER and FOOTER above and below the content, ScrollView
// takes the extent of the children as its content and sends EVENT_VALUE (vec2) for a user scroll while SET VALUE never echoes, SplitView
// gives each child a pane and sends EVENT_VALUE (f32 array) for a handle drag while SET SIZES never echoes, SET_STYLE reaches all six.
// Animations run per frame (1/60 s) in the pump, not per wall time. Grabs go to build/smoke/.
[TestFixture, NonParallelizable]
public static class LayoutContainersTest
{
    /// <summary>Frame, Pane, GroupBox: children inside the padding (style or PADDING), GroupBox title, AUTO_SIZE and ENABLED.</summary>
    [Test, Category("layout-frames")]
    public static void Frames() => Scenario.Run(RunFrames);

    /// <summary>Page: content, header and footer arrangement by HEADER and FOOTER, the roles follow the children.</summary>
    [Test, Category("layout-page")]
    public static void Page() => Scenario.Run(RunPage);

    /// <summary>ScrollView: content size = extent of the children, SET VALUE does not echo, the wheel sends EVENT_VALUE, policies and kind.</summary>
    [Test, Category("layout-scroll-view")]
    public static void ScrollView() => Scenario.Run(RunScrollView);

    /// <summary>SplitView: SIZES set the panes, a handle drag sends EVENT_VALUE with the sizes, SET SIZES does not echo, vertical orientation.</summary>
    [Test, Category("layout-split-view")]
    public static void SplitView() => Scenario.Run(RunSplitView);

    /// <summary>SET_STYLE reaches Frame, Pane, GroupBox, Page, ScrollView (frame colour) and SplitView (handle colour).</summary>
    [Test, Category("layout-style")]
    public static void Style() => Scenario.Run(RunStyle);

    private const int DragStepMs = 12;

    private static string S(IEnumerable<Rec> recs) => string.Join("; ", recs.Select(Describe));

    /// <summary>EVENT_VALUE with an f32 array decoded too (WidgetRec knows the scalar types).</summary>
    private static string Describe(Rec r)
        => r.Event == Protocol.EventId.Value && r.Payload.Length >= 8 && r.ValueType == Protocol.ValueType.F32Array
            ? $"h{r.Handle} sizes [{string.Join(", ", Floats(r).Select(f => f.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)))}]"
            : r.Describe();

    /// <summary>The floats of an EVENT_VALUE f32 array: u16 type, u16 0, u32 count, floats.</summary>
    private static float[] Floats(Rec r)
    {
        int n = (int)BinaryPrimitives.ReadUInt32LittleEndian(r.Payload.AsSpan(4));
        return Enumerable.Range(0, n).Select(i => BinaryPrimitives.ReadSingleLittleEndian(r.Payload.AsSpan(8 + 4 * i))).ToArray();
    }

    private static List<Rec> Values(IEnumerable<Rec> recs, uint handle)
        => recs.Where(r => r.Event == Protocol.EventId.Value && r.Handle == handle).ToList();

    /// <summary>True if no EVENT_VALUE is among the records (EVENT_MEASURED of a relayout is none of the user's business).</summary>
    private static bool NoValues(IEnumerable<Rec> recs) => !recs.Any(r => r.Event == Protocol.EventId.Value);

    private static readonly (int R, int G, int B)[] Colors =
    {
        (0xE0, 0x40, 0x40), (0x40, 0xC0, 0x40), (0x40, 0x60, 0xE0), (0xE0, 0xC0, 0x30),
    };

    private const int Red = 0, Green = 1, Blue = 2, Yellow = 3;

    private static bool Is(Color c, int color) => Near(c, Colors[color].R, Colors[color].G, Colors[color].B);

    // Base style: frame colour, handle (Indicator) colour.
    private static bool IsFrame(Color c) => Near(c, 0x38, 0x38, 0x38);
    private static bool IsHandle(Color c) => Near(c, 0x9A, 0x9A, 0x9A);

    // --- building blocks ---

    /// <summary>A container of <paramref name="type"/> at the given bounds (AUTO_SIZE off) with the base style and a handle.</summary>
    private static void Host(Rig r, ushort type, uint id, uint handle, float x, float y, float w, float h, uint order)
        => r.Widget(id, type, handle, x, y, w, h, null, order);

    /// <summary>A Rectangle of <see cref="Colors"/>[..] at (x, y) in the content of host <paramref name="parent"/>, child <paramref name="index"/>.</summary>
    private static void Rect(Rig r, uint id, uint parent, uint index, int color, float x, float y, float w, float h)
    {
        r.Cmd.Create(id, Protocol.ElementType.Rectangle);
        r.Cmd.SetPlace(id, x, y, w, h);
        var c = Colors[color];
        r.Cmd.SetColor(id, Protocol.PropertyId.Color, c.R / 255f, c.G / 255f, c.B / 255f, 1);
        r.Cmd.Reparent(id, parent, index);
    }

    private static Bitmap Grab(Scenario s, Rig r, string name, int frames = 3)
    {
        r.Frame(frames);
        return s.Grab(r.W, name);
    }

    /// <summary>First and last logical x (inclusive) of the pixels of <paramref name="color"/> along the row y, -1 if none.</summary>
    private static (int First, int Last) RunX(Bitmap a, int y, int color, int x0, int x1)
    {
        int first = -1, last = -1;
        for (int x = x0; x <= x1; x++)
            if (Is(Px(a, x, y), color))
            {
                if (first < 0)
                    first = x;
                last = x;
            }
        return (first, last);
    }

    /// <summary>First and last logical y (inclusive) of the pixels of <paramref name="color"/> along the column x, -1 if none.</summary>
    private static (int First, int Last) RunY(Bitmap a, int x, int color, int y0, int y1)
    {
        int first = -1, last = -1;
        for (int y = y0; y <= y1; y++)
            if (Is(Px(a, x, y), color))
            {
                if (first < 0)
                    first = y;
                last = y;
            }
        return (first, last);
    }

    /// <summary>Top left and bottom right + 1 (logical) of the pixels of <paramref name="color"/> in the rectangle; (-1, -1) twice if none.</summary>
    private static (Point Min, Point Max) Box(Bitmap a, int color, int x0, int y0, int x1, int y1)
    {
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
                if (Is(Px(a, x, y), color))
                {
                    minX = Math.Min(minX, x);
                    minY = Math.Min(minY, y);
                    maxX = Math.Max(maxX, x);
                    maxY = Math.Max(maxY, y);
                }
        return maxX < 0 ? (new Point(-1, -1), new Point(-1, -1)) : (new Point(minX, minY), new Point(maxX + 1, maxY + 1));
    }

    private static bool Close(float a, float b, float tolerance = 1.5f) => Math.Abs(a - b) <= tolerance;

    // --- Frame, Pane, GroupBox ---

    // 200 x 120 hosts, base style: padding 8 / 4, so a child at (0, 0) of the content starts 8 / 4 inside the host. The GroupBox puts
    // its title above the frame and the content below it (title height + 6 more at the top).
    private const int FrameX = 20, PaneX = 260, BoxX = 500, TopY = 20, HostW = 200, HostH = 120;

    /// <summary>Number of light pixels (title text) in the strip above the GroupBox at <see cref="BoxX"/>, its first 80 pixels.</summary>
    private static int TitlePixels(Bitmap a)
    {
        int n = 0;
        for (int y = TopY; y < TopY + 20; y++)
            for (int x = BoxX + 8; x < BoxX + 80; x++)
                if (Px(a, x, y).G > 0xA0)
                    n++;
        return n;
    }

    private static void RunFrames(Scenario s)
    {
        const uint Frame = 1, Pane = 2, GroupBox = 3, HFrame = 101, HPane = 102, HBox = 103;
        var r = new Rig(s, "VL.Qt layout frames test");
        Host(r, Protocol.ElementType.Frame, Frame, HFrame, FrameX, TopY, HostW, HostH, 0);
        Rect(r, 11, Frame, 0, Red, 0, 0, 40, 30);
        Host(r, Protocol.ElementType.Pane, Pane, HPane, PaneX, TopY, HostW, HostH, 1);
        Rect(r, 12, Pane, 0, Green, 0, 0, 40, 30);
        Host(r, Protocol.ElementType.GroupBox, GroupBox, HBox, BoxX, TopY, HostW, HostH, 2);
        Rect(r, 13, GroupBox, 0, Blue, 0, 0, 40, 30);
        r.Apply("frames create");
        r.Away();
        var events = new List<Rec>();
        events.AddRange(r.Frame(3));

        // Top left of the child of a host, relative to the host; (-1, -1) if its colour is not inside the host.
        Point Child(string tag, uint host)
        {
            var (x, color) = host switch { Frame => (FrameX, Red), Pane => (PaneX, Green), _ => (BoxX, Blue) };
            using var a = Grab(s, r, "layout-frames.png");
            var (min, _) = Box(a, color, x, TopY, x + HostW, TopY + HostH);
            var at = min.X < 0 ? new Point(-1, -1) : new Point(min.X - x, min.Y - TopY);
            s.Info($"{tag}: child of host {host} at {at}");
            return at;
        }
        bool At(string tag, uint host, int x, int y)
        {
            var c = Child(tag, host);
            return Math.Abs(c.X - x) <= 1 && Math.Abs(c.Y - y) <= 1;
        }

        // The style's padding (8 / 4) is where the children start, the same for the three.
        s.Check(At("style padding", Frame, 8, 4), "Frame: the child starts inside the style's padding (8, 4)");
        s.Check(At("style padding", Pane, 8, 4), "Pane: the child starts inside the style's padding (8, 4)");
        s.Check(At("style padding", GroupBox, 8, 4), "GroupBox without title: the child starts inside the style's padding (8, 4)");

        // PADDING >= 0 sets all four sides, < 0 gives the style's back.
        foreach (var h in new[] { Frame, Pane, GroupBox })
            r.Cmd.SetF32(h, Protocol.PropertyId.Padding, 20);
        r.Apply("padding 20");
        s.Check(At("padding 20", Frame, 20, 20), "Frame: PADDING 20 moves the child to (20, 20)");
        s.Check(At("padding 20", Pane, 20, 20), "Pane: PADDING 20 moves the child to (20, 20)");
        s.Check(At("padding 20", GroupBox, 20, 20), "GroupBox: PADDING 20 moves the child to (20, 20)");
        foreach (var h in new[] { Frame, Pane, GroupBox })
            r.Cmd.SetF32(h, Protocol.PropertyId.Padding, 0);
        r.Apply("padding 0");
        s.Check(At("padding 0", Frame, 0, 0), "Frame: PADDING 0 is a padding of 0, not unset");
        foreach (var h in new[] { Frame, Pane, GroupBox })
            r.Cmd.SetF32(h, Protocol.PropertyId.Padding, -1);
        r.Apply("padding unset");
        s.Check(At("padding unset", Frame, 8, 4), "Frame: PADDING -1 is the style's padding again");
        s.Check(At("padding unset", Pane, 8, 4), "Pane: PADDING -1 is the style's padding again");
        s.Check(At("padding unset", GroupBox, 8, 4), "GroupBox: PADDING -1 is the style's padding again");

        // GroupBox TITLE: the label is drawn above the frame and the content moves down below it.
        using (var a = Grab(s, r, "layout-frames.png"))
            s.Check(TitlePixels(a) == 0, "GroupBox without title draws no label");
        r.Cmd.SetString(GroupBox, Protocol.PropertyId.Title, "Title");
        r.Apply("title");
        var withTitle = Child("title", GroupBox);
        s.Check(withTitle.Y > 4 + 12 && withTitle.Y < 4 + 40 && Math.Abs(withTitle.X - 8) <= 1, $"GroupBox: a title moves the content down below the label ({withTitle})");
        using (var a = Grab(s, r, "layout-frames.png"))
        {
            var n = TitlePixels(a);
            s.Info($"title pixels {n}");
            s.Check(n > 20, $"GroupBox: the title is drawn above the frame ({n} light pixels)");
        }
        s.Check(At("title elsewhere", Frame, 8, 4), "a title of the GroupBox leaves the Frame alone");
        r.Cmd.SetString(GroupBox, Protocol.PropertyId.Title, "");
        r.Apply("title empty");
        s.Check(At("title empty", GroupBox, 8, 4), "GroupBox: an empty title gives the content its place back");

        // AUTO_SIZE: the implicit size is the child's frame plus padding (the GroupBox: plus its title).
        foreach (var h in new[] { Frame, Pane, GroupBox })
            r.Cmd.SetBool(h, Protocol.PropertyId.AutoSize, true);
        r.Apply("auto size");
        r.Frame(3);
        foreach (var (h, handle) in new[] { (Frame, HFrame), (Pane, HPane), (GroupBox, HBox) })
        {
            var m = r.Measured(handle);
            s.Info($"auto size of {h}: {m}");
            s.Check(m is { } size && Close(size.W, 56) && Close(size.H, 38), $"AUTO_SIZE: host {h} is the child 40 x 30 plus the padding 8 / 4 (56 x 38, {m})");
        }
        r.Cmd.SetString(GroupBox, Protocol.PropertyId.Title, "Title");
        r.Apply("auto size title");
        r.Frame(3);
        var mb = r.Measured(HBox);
        s.Info($"auto size with title {mb}");
        s.Check(mb is { } mbs && mbs.H > 38 + 12, $"AUTO_SIZE: the title of a GroupBox makes it higher ({mb})");
        foreach (var h in new[] { Frame, Pane, GroupBox })
            r.Cmd.SetBool(h, Protocol.PropertyId.AutoSize, false);
        r.Cmd.SetString(GroupBox, Protocol.PropertyId.Title, "");
        r.Apply("size fixed");
        // EVENT_MEASURED is the implicit size (the content's), the size itself is in EVENT_SCENE_BOUNDS.
        var bounds = r.Frame(5).LastOrDefault(x => x.Event == Protocol.EventId.SceneBounds && x.Handle == HFrame);
        s.Check(bounds.Payload != null && Close(bounds.F(2), HostW) && Close(bounds.F(3), HostH),
            $"AUTO_SIZE off: SIZE is the whole control ({(bounds.Payload == null ? "no bounds" : $"{bounds.F(2)} x {bounds.F(3)}")})");

        // ENABLED off greys the frame out (the style's Disabled colour) and ENABLED on gives it back.
        Color FrameColor()
        {
            using var a = Grab(s, r, "layout-frames.png");
            return Px(a, FrameX + 150, TopY + 90);
        }
        s.Check(IsFrame(FrameColor()), $"enabled Frame has the frame colour ({FrameColor()})");
        r.Cmd.SetBool(Frame, Protocol.PropertyId.Enabled, false);
        r.Apply("disabled");
        var disabled = FrameColor();
        s.Check(Near(disabled, 0x2E, 0x2E, 0x2E), $"ENABLED off: the Frame has the Disabled colour ({disabled})");
        r.Cmd.SetBool(Frame, Protocol.PropertyId.Enabled, true);
        r.Apply("enabled");
        s.Check(IsFrame(FrameColor()), "ENABLED on: the frame colour is back");

        // A child that goes: the host stays, its place is empty.
        r.Cmd.Destroy(11);
        r.Apply("frame child destroy");
        s.Check(Child("destroyed", Frame) == new Point(-1, -1), "a child destroyed leaves the Frame empty");

        events.AddRange(r.Frame(3));
        s.Check(NoValues(events), $"no EVENT_VALUE from a Frame, Pane or GroupBox ({S(events)})");
        r.Cmd.Destroy(Frame);
        r.Cmd.Destroy(Pane);
        r.Cmd.Destroy(GroupBox);
        r.Apply("frames destroy");
        r.Finish();
    }

    // --- Page ---

    private static void RunPage(Scenario s)
    {
        const uint Page = 1, HPage = 101;
        const int X = 100, Y = 100, W = 300, H = 200;
        var r = new Rig(s, "VL.Qt layout page test");
        Host(r, Protocol.ElementType.Page, Page, HPage, X, Y, W, H, 0);
        Rect(r, 11, Page, 0, Green, 0, 0, 60, 40);   // content
        Rect(r, 12, Page, 1, Red, 0, 0, 80, 30);     // header
        Rect(r, 13, Page, 2, Blue, 0, 0, 80, 20);    // footer
        r.Cmd.SetI32(Page, Protocol.PropertyId.Header, 1);
        r.Cmd.SetI32(Page, Protocol.PropertyId.Footer, 2);
        r.Apply("page create");
        r.Away();
        r.Frame(3);

        // Bounding box of each colour, relative to the page.
        (Point Min, Point Max) green = default, red = default, blue = default;
        void Look(string tag)
        {
            using var a = Grab(s, r, "layout-page.png");
            (Point, Point) Of(int color)
            {
                var (min, max) = Box(a, color, X, Y, X + W, Y + H);
                return min.X < 0 ? (min, max) : (new Point(min.X - X, min.Y - Y), new Point(max.X - X, max.Y - Y));
            }
            green = Of(Green);
            red = Of(Red);
            blue = Of(Blue);
            s.Info($"{tag}: content {green}, red {red}, blue {blue}");
        }
        bool At(Point p, int x, int y) => Math.Abs(p.X - x) <= 1 && Math.Abs(p.Y - y) <= 1;

        Look("start");
        s.Check(At(red.Min, 0, 0), $"Page: the header (child 1) sits at the top left of the page ({red})");
        s.Check(At(blue.Min, 0, H - 20) && At(blue.Max, 80, H), $"Page: the footer (child 2) sits at the bottom of the page ({blue})");
        s.Check(At(green.Min, 8, 30 + 4), $"Page: the content starts below the header, inside the padding (8, 34) ({green})");

        // The roles are indices: swap them.
        r.Cmd.SetI32(Page, Protocol.PropertyId.Header, 2);
        r.Cmd.SetI32(Page, Protocol.PropertyId.Footer, 1);
        r.Apply("page swap");
        Look("swapped");
        s.Check(At(blue.Min, 0, 0), $"HEADER 2: the blue child is the header ({blue})");
        s.Check(At(red.Min, 0, H - 30), $"FOOTER 1: the red child is the footer ({red})");
        s.Check(At(green.Min, 8, 20 + 4), $"the content starts below the 20 high header ({green})");

        // The same index for both: it is the header.
        r.Cmd.SetI32(Page, Protocol.PropertyId.Header, 1);
        r.Cmd.SetI32(Page, Protocol.PropertyId.Footer, 1);
        r.Apply("page same");
        Look("same index");
        s.Check(At(red.Min, 0, 0), $"the same index for HEADER and FOOTER: the child is the header ({red})");

        // -1 or an index past the children: none; the child is content again, inside the padding.
        r.Cmd.SetI32(Page, Protocol.PropertyId.Header, -1);
        r.Cmd.SetI32(Page, Protocol.PropertyId.Footer, 9);
        r.Apply("page none");
        Look("none");
        // All three lie at the content origin on top of each other, the last child on top: blue 80 x 20 hides the top of red 80 x 30 and green 60 x 40.
        s.Check(At(blue.Min, 8, 4) && At(red.Max, 88, 34) && At(green.Max, 68, 44), $"HEADER -1, FOOTER past the children: all three are content ({green}, {red}, {blue})");

        // The roles follow the children: a header child that goes makes the child that takes its index the header.
        r.Cmd.SetI32(Page, Protocol.PropertyId.Header, 1);
        r.Cmd.SetI32(Page, Protocol.PropertyId.Footer, 2);
        r.Apply("page roles");
        Look("roles again");
        s.Check(At(red.Min, 0, 0) && At(blue.Min, 0, H - 20), "HEADER 1 and FOOTER 2 again: red on top, blue at the bottom");
        r.Cmd.Destroy(12);
        r.Apply("page header destroy");
        Look("header destroyed");
        s.Check(At(blue.Min, 0, 0), $"the header child destroyed: the child now at index 1 (blue) is the header ({blue})");
        s.Check(red.Min.X < 0, "the destroyed header child is gone");

        // PADDING moves the content, not the header.
        r.Cmd.SetF32(Page, Protocol.PropertyId.Padding, 20);
        r.Apply("page padding");
        Look("padding 20");
        s.Check(At(green.Min, 20, 20 + 20), $"Page: PADDING 20 moves the content inside the padding ({green})");
        s.Check(At(blue.Min, 0, 0), "PADDING does not move the header");

        // TITLE is Qt's title, the Page does not show it: no text in the free part of the header slot.
        r.Cmd.SetString(Page, Protocol.PropertyId.Title, "Page title");
        r.Apply("page title");
        using (var a = Grab(s, r, "layout-page.png"))
        {
            int light = 0;
            for (int y = Y + 2; y < Y + 18; y++)
                for (int x = X + 100; x < X + W - 4; x++)
                    if (Px(a, x, y).G > 0xA0)
                        light++;
            s.Check(light == 0, $"Page does not show its title ({light} light pixels)");
        }

        // AUTO_SIZE on: header, content and padding make the size.
        r.Cmd.SetBool(Page, Protocol.PropertyId.AutoSize, true);
        r.Cmd.SetF32(Page, Protocol.PropertyId.Padding, -1);
        r.Apply("page auto size");
        r.Frame(3);
        var m = r.Measured(HPage);
        s.Info($"auto size {m}");
        s.Check(m is { } ms && ms.H > 40 + 20 && ms.H < H && ms.W >= 76, $"AUTO_SIZE: the Page is as high as header, content and padding ({m})");

        r.Cmd.Destroy(Page);
        r.Apply("page destroy");
        r.Finish();
    }

    // --- ScrollView ---

    // 200 x 100 at (100, 100), base style: padding 8 / 4, so the viewport is 184 x 92 from (108, 104). The content is a red 400 x 300 child, a
    // green one in its far corner (360, 260, 40 x 40) and a blue marker at (60, 50, 20 x 20): the content is 400 x 300, so the offset
    // goes up to (216, 208), and the blue marker tells the offset by its place.
    private const int SvX = 100, SvY = 100, SvW = 200, SvH = 100;

    private static void RunScrollView(Scenario s)
    {
        const uint View = 1, HView = 101;
        var r = new Rig(s, "VL.Qt layout scroll view test");
        Host(r, Protocol.ElementType.ScrollView, View, HView, SvX, SvY, SvW, SvH, 0);
        Rect(r, 11, View, 0, Red, 0, 0, 400, 300);
        Rect(r, 12, View, 1, Yellow, 360, 260, 40, 40);
        Rect(r, 13, View, 2, Blue, 60, 0, 20, 90);
        r.Cmd.SetVec2(View, Protocol.PropertyId.Value, 0, 0);
        r.Apply("scroll view create");
        r.Away();
        var events = new List<Rec>();
        events.AddRange(r.Frame(3));

        // The offset the picture shows: from the right and bottom edge of the blue block (content 80, 90; the viewport cuts off its top
        // and left), or from the yellow corner (content 360, 260) when the block is out of the viewport; null if neither is there.
        (float X, float Y)? Offset(string tag, int frames = 3)
        {
            using var a = Grab(s, r, "layout-scroll-view.png", frames);
            var (_, bmax) = Box(a, Blue, SvX, SvY, SvX + SvW, SvY + SvH);
            if (bmax.X >= 0)
            {
                var o = (SvX + 8 + 80 - bmax.X, SvY + 4 + 90 - bmax.Y);
                s.Info($"{tag}: offset {o} (blue block ends at {bmax})");
                return o;
            }
            var (ymin, _) = Box(a, Yellow, SvX, SvY, SvX + SvW, SvY + SvH);
            if (ymin.X >= 0)
            {
                var o = (SvX + 8 + 360 - ymin.X, SvY + 4 + 260 - ymin.Y);
                s.Info($"{tag}: offset {o} (yellow corner at {ymin})");
                return o;
            }
            s.Info($"{tag}: no marker in the view");
            return null;
        }
        bool OffsetIs(string tag, float x, float y)
            => Offset(tag) is { } o && Close(o.X, x) && Close(o.Y, y);

        s.Check(OffsetIs("start", 0, 0), "ScrollView: offset (0, 0) shows the content from its origin");

        // SET VALUE moves the content and never echoes, also when it is clamped.
        r.Cmd.SetVec2(View, Protocol.PropertyId.Value, 50, 40);
        r.Apply("value 50 40");
        events.AddRange(r.Frame(3));
        s.Check(OffsetIs("value 50 40", 50, 40), "SET VALUE (50, 40) moves the content by (50, 40)");
        r.Cmd.SetVec2(View, Protocol.PropertyId.Value, 1000, 1000);
        r.Apply("value 1000");
        events.AddRange(r.Frame(3));
        s.Check(OffsetIs("value 1000", 216, 208), "SET VALUE is clamped to the content: 400 - 184 and 300 - 92 (the content is the extent of the children)");
        r.Cmd.SetVec2(View, Protocol.PropertyId.Value, 0, 0);
        r.Apply("value 0");
        events.AddRange(r.Frame(3));
        s.Check(OffsetIs("value 0", 0, 0), "SET VALUE (0, 0) is the origin again");
        s.Check(NoValues(events), $"SET VALUE does not echo ({S(events)})");

        // The wheel scrolls and reports the offset (vec2); the picture agrees with the last event.
        events.Clear();
        r.Wheel(SvX + 100, SvY + 50, -120);
        // Qt animates the wheel step: one event per frame while it moves, the last one is where it stops.
        events.AddRange(r.Frame(40));
        var wheel = Values(events, HView);
        s.Info($"wheel: {S(wheel)}");
        s.Check(wheel.Count >= 1 && wheel.All(v => v.ValueType == Protocol.ValueType.Vec2), $"the wheel sends EVENT_VALUE vec2 ({S(events)})");
        if (wheel.Count > 0)
        {
            var last = wheel[^1];
            s.Check(last.Second > 0 && Close(last.First, 0), $"scrolling down by one notch: the offset grows in y only ({S(wheel)})");
            s.Check(OffsetIs("after wheel", last.First, last.Second), $"the picture shows the offset of the last event ({last.First}, {last.Second})");
        }

        // SET VALUE after a user scroll still does not echo.
        events.Clear();
        r.Cmd.SetVec2(View, Protocol.PropertyId.Value, 0, 0);
        r.Apply("value 0 again");
        events.AddRange(r.Frame(5));
        s.Check(NoValues(events), $"SET VALUE after a scroll does not echo ({S(events)})");
        s.Check(OffsetIs("back", 0, 0), "SET VALUE (0, 0) after a scroll: the origin");

        // Idle with the policy As Needed (default): no bar to see.
        // The handle of a bar is none of the content colours, the frame, its border or the background.
        bool Handle(Color c) => !Is(c, Red) && !Is(c, Yellow) && !Is(c, Blue) && !IsFrame(c) && !Near(c, 0x50, 0x50, 0x50) && !IsBg(c);
        int HandlePixels(Bitmap a, int x0, int y0, int x1, int y1)
        {
            int n = 0;
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                    if (Handle(Px(a, x, y)))
                        n++;
            return n;
        }
        // The horizontal bar lies along the bottom edge of the view, the vertical one along the right edge; the handles are at the start.
        (int H, int V) Bars(string tag)
        {
            using var a = Grab(s, r, "layout-scroll-view.png", 30);
            var bars = (HandlePixels(a, SvX + 20, SvY + SvH - 8, SvX + 90, SvY + SvH), HandlePixels(a, SvX + SvW - 8, SvY + 8, SvX + SvW, SvY + 26));
            s.Info($"{tag}: bar pixels horizontal {bars.Item1}, vertical {bars.Item2}");
            return bars;
        }
        // Rows of the handle in the column through the horizontal bar: its thickness.
        int Thickness()
        {
            using var a = Grab(s, r, "layout-scroll-view.png", 30);
            int rows = 0;
            for (int y = SvY + SvH - 12; y < SvY + SvH; y++)
                if (Handle(Px(a, SvX + 40, y)))
                    rows++;
            s.Info($"handle rows {rows}");
            return rows;
        }
        var idle = Bars("as needed, idle");
        s.Check(idle == (0, 0), $"policy As Needed: no scroll bar while nothing moves ({idle})");

        const int AsNeeded = 0, AlwaysOff = 1, AlwaysOn = 2;
        r.Cmd.SetI32(View, Protocol.PropertyId.HorizontalScrollBar, AlwaysOn);
        r.Cmd.SetI32(View, Protocol.PropertyId.VerticalScrollBar, AlwaysOff);
        r.Apply("policies on/off");
        var bars1 = Bars("horizontal on, vertical off");
        s.Check(bars1.H > 50 && bars1.V == 0, $"HORIZONTAL_SCROLL_BAR always on, VERTICAL always off: only the horizontal bar shows ({bars1})");
        r.Cmd.SetI32(View, Protocol.PropertyId.HorizontalScrollBar, AlwaysOff);
        r.Cmd.SetI32(View, Protocol.PropertyId.VerticalScrollBar, AlwaysOn);
        r.Apply("policies off/on");
        var bars2 = Bars("horizontal off, vertical on");
        s.Check(bars2.H == 0 && bars2.V > 10, $"HORIZONTAL always off, VERTICAL always on: only the vertical bar shows ({bars2})");
        r.Cmd.SetI32(View, Protocol.PropertyId.HorizontalScrollBar, AlwaysOn);
        r.Apply("policies on/on");
        var bar = Thickness();
        r.Cmd.SetI32(View, Protocol.PropertyId.ScrollBarKind, 1);
        r.Apply("kind indicator");
        var indicator = Thickness();
        s.Check(indicator > 0 && bar > indicator, $"SCROLL_BAR_KIND: a ScrollBar ({bar} rows) is thicker than a ScrollIndicator ({indicator} rows), both shown while always on");
        r.Cmd.SetI32(View, Protocol.PropertyId.ScrollBarKind, 0);
        r.Cmd.SetI32(View, Protocol.PropertyId.HorizontalScrollBar, AsNeeded);
        r.Cmd.SetI32(View, Protocol.PropertyId.VerticalScrollBar, AsNeeded);
        r.Apply("policies as needed");
        var idle2 = Bars("as needed again");
        s.Check(idle2 == (0, 0), $"policy As Needed again: the bars are gone while idle ({idle2})");

        // The handle of a ScrollBar takes input: dragging it scrolls, one EVENT_VALUE per frame while it moves, the last one is where it stops.
        r.Cmd.SetI32(View, Protocol.PropertyId.HorizontalScrollBar, AlwaysOn);
        r.Apply("bar on for the drag");
        r.Frame(30);
        var barDrag = Values(Drag(r, SvX + 40, SvY + SvH - 4, SvX + 70, SvY + SvH - 4, 8), HView);
        s.Info($"bar drag: {S(barDrag)}");
        s.Check(barDrag.Count >= 2 && barDrag.All(v => v.ValueType == Protocol.ValueType.Vec2 && Close(v.Second, 0)), $"dragging the bar handle sends EVENT_VALUE vec2 (y stays 0): {S(barDrag)}");
        s.Check(barDrag.Zip(barDrag.Skip(1)).All(p => p.Second.First >= p.First.First), "the offset only grows while the handle is dragged right");
        // The handle moved 30 of the 180 pixels of the track: 30 / 180 of the content width 400.
        s.Check(barDrag.Count > 0 && Close(barDrag[^1].First, 400f * 30 / 180, 5), $"the last event is the offset the handle gives ({(barDrag.Count > 0 ? barDrag[^1].First : -1)} of about 67)");
        if (barDrag.Count > 0)
            s.Check(OffsetIs("after bar drag", barDrag[^1].First, 0), "the picture shows the offset of the last event");
        // The bar is active after a drag and draws its track over the bottom of the view: hide it before reading the picture.
        r.Cmd.SetI32(View, Protocol.PropertyId.HorizontalScrollBar, AlwaysOff);
        events.Clear();
        r.Cmd.SetVec2(View, Protocol.PropertyId.Value, 0, 0);
        r.Apply("value 0 after the bar drag");
        events.AddRange(r.Frame(5));
        s.Check(NoValues(events) && OffsetIs("value 0 after the bar drag", 0, 0), $"SET VALUE after the drag: the origin, no echo ({S(events)})");

        // A ScrollIndicator takes no input: the same drag does nothing.
        r.Cmd.SetI32(View, Protocol.PropertyId.ScrollBarKind, 1);
        r.Cmd.SetI32(View, Protocol.PropertyId.HorizontalScrollBar, AlwaysOn);
        r.Apply("kind indicator for the drag");
        r.Frame(30);
        var indicatorDrag = Drag(r, SvX + 40, SvY + SvH - 4, SvX + 70, SvY + SvH - 4, 8);
        s.Check(NoValues(indicatorDrag) && OffsetIs("after indicator drag", 0, 0), $"SCROLL_BAR_KIND indicator: a drag on it scrolls nothing ({S(indicatorDrag)})");
        r.Cmd.SetI32(View, Protocol.PropertyId.ScrollBarKind, 0);
        r.Cmd.SetI32(View, Protocol.PropertyId.HorizontalScrollBar, AsNeeded);
        r.Apply("bars back");
        // AUTO_SIZE on: the content's frame is the size, nothing scrolls.
        r.Cmd.SetBool(View, Protocol.PropertyId.AutoSize, true);
        r.Cmd.SetVec2(View, Protocol.PropertyId.Value, 50, 40);
        r.Apply("auto size");
        events.Clear();
        events.AddRange(r.Frame(3));
        var m = r.Measured(HView);
        s.Info($"auto size {m}");
        s.Check(m is { } ms && Close(ms.W, 416) && Close(ms.H, 308), $"AUTO_SIZE: the size is the extent of the children plus the padding (416 x 308, {m})");
        s.Check(OffsetIs("auto size, value 50 40", 0, 0), "AUTO_SIZE: nothing scrolls, SET VALUE is clamped to the origin");
        s.Check(NoValues(events), $"no event from SET VALUE ({S(events)})");

        r.Cmd.Destroy(View);
        r.Apply("scroll view destroy");
        r.Finish();
    }

    /// <summary>
    /// Press at the start, <paramref name="steps"/> moves with a frame each, release, then <paramref name="settle"/> frames. The events of all frames.
    /// Qt takes the speed of a drag from the wall time between the events, so each move waits a little, like a hand does.
    /// </summary>
    private static List<Rec> Drag(Rig r, float x0, float y0, float x1, float y1, int steps, int settle = 20)
    {
        var recs = new List<Rec>();
        r.Mouse(TestProtocol.Mouse.Move, x0, y0);
        r.Mouse(TestProtocol.Mouse.Press, x0, y0);
        recs.AddRange(r.Frame(1));
        for (int i = 1; i <= steps; i++)
        {
            System.Threading.Thread.Sleep(DragStepMs);
            r.Mouse(TestProtocol.Mouse.Move, x0 + (x1 - x0) * i / steps, y0 + (y1 - y0) * i / steps);
            recs.AddRange(r.Frame(1));
        }
        r.Mouse(TestProtocol.Mouse.Release, x1, y1);
        System.Threading.Thread.Sleep(DragStepMs * 10);
        recs.AddRange(r.Frame(settle));
        return recs;
    }
    // --- SplitView ---

    // Horizontal 400 x 100 at (50, 50) with three panes (children 50 x 100), vertical 200 x 300 at (500, 50). The handle between two panes is 4
    // wide (the base style's Track thickness) and drawn in the Indicator colour. Pane i is as wide as SIZES[i] says; the last pane takes the rest.
    private const int SpX = 50, SpY = 50, SpW = 400, SpH = 100, SpVX = 500, SpVY = 50, SpVW = 200, SpVH = 300, HandleW = 4;

    /// <summary>First logical x of each run of handle colour along the row <paramref name="line"/> (y along a column if <paramref name="vertical"/>).</summary>
    private static List<int> Handles(Bitmap a, bool vertical, int line, int from, int to)
    {
        var runs = new List<int>();
        bool inside = false;
        for (int i = from; i < to; i++)
        {
            var on = IsHandle(vertical ? Px(a, line, i) : Px(a, i, line));
            if (on && !inside)
                runs.Add(i);
            inside = on;
        }
        return runs;
    }

    private static void RunSplitView(Scenario s)
    {
        const uint View = 1, Tall = 2, HView = 101, HTall = 102;
        var r = new Rig(s, "VL.Qt layout split view test");
        Host(r, Protocol.ElementType.SplitView, View, HView, SpX, SpY, SpW, SpH, 0);
        Rect(r, 11, View, 0, Red, 0, 0, 50, 100);
        Rect(r, 12, View, 1, Green, 0, 0, 50, 100);
        Rect(r, 13, View, 2, Blue, 0, 0, 50, 100);
        Host(r, Protocol.ElementType.SplitView, Tall, HTall, SpVX, SpVY, SpVW, SpVH, 1);
        r.Cmd.SetI32(Tall, Protocol.PropertyId.Orientation, 2);
        Rect(r, 21, Tall, 0, Red, 0, 0, 100, 50);
        Rect(r, 22, Tall, 1, Green, 0, 0, 100, 50);
        Rect(r, 23, Tall, 2, Blue, 0, 0, 100, 50);
        r.Apply("split views create");
        r.Away();
        var events = new List<Rec>();
        events.AddRange(r.Frame(3));

        // x of the handles of the horizontal view, y of the handles of the vertical one.
        List<int> Horizontal(string tag)
        {
            using var a = Grab(s, r, "layout-split-view.png");
            var h = Handles(a, false, SpY + 50, SpX, SpX + SpW);
            s.Info($"{tag}: handles at x {string.Join(", ", h)}");
            return h;
        }
        List<int> Vertical(string tag)
        {
            using var a = Grab(s, r, "layout-split-view.png");
            var h = Handles(a, true, SpVX + 150, SpVY, SpVY + SpVH);
            s.Info($"{tag}: handles at y {string.Join(", ", h)}");
            return h;
        }
        bool At(List<int> handles, params int[] expected)
            => handles.Count == expected.Length && handles.Zip(expected).All(p => Math.Abs(p.First - p.Second) <= 1);

        // Without SIZES every pane has the implicit size of its child, the last one takes the rest.
        s.Check(At(Horizontal("implicit"), SpX + 50, SpX + 50 + HandleW + 50), "SplitView: without SIZES the panes are as wide as their children (50), the last takes the rest");

        // SIZES: pane i along ORIENTATION, the last pane takes the rest.
        r.Cmd.SetF32Array(View, Protocol.PropertyId.Sizes, new float[] { 120, 100 });
        r.Cmd.SetF32Array(Tall, Protocol.PropertyId.Sizes, new float[] { 100, 80 });
        r.Apply("sizes");
        events.AddRange(r.Frame(3));
        s.Check(At(Horizontal("sizes 120, 100"), SpX + 120, SpX + 120 + HandleW + 100), "SIZES (120, 100): the first two panes are 120 and 100 wide");
        s.Check(At(Vertical("sizes 100, 80"), SpVY + 100, SpVY + 100 + HandleW + 80), "vertical SplitView: SIZES (100, 80) are heights");
        s.Check(NoValues(events), $"SET SIZES does not echo ({S(events)})");

        // The order of the panes follows the children.
        string PaneColors()
        {
            using var a = Grab(s, r, "layout-split-view.png");
            int Which(int x)
            {
                var c = Px(a, x, SpY + 50);
                for (int i = 0; i < Colors.Length; i++)
                    if (Is(c, i))
                        return i;
                return -1;
            }
            return $"{Which(SpX + 10)}{Which(SpX + 120 + HandleW + 10)}{Which(SpX + 120 + HandleW + 100 + HandleW + 10)}";
        }
        var order = PaneColors();
        s.Check(order == "012", $"the panes show the children in order (red, green, blue = 012): {order}");

        // A drag on a handle sends the size of every pane, once per frame while it moves.
        events.Clear();
        var drag = Values(Drag(r, SpX + 120 + 2, SpY + 50, SpX + 120 + 2 + 40, SpY + 50, 8), HView);
        s.Info($"drag: {S(drag)}");
        s.Check(drag.Count >= 2 && drag.All(v => v.ValueType == Protocol.ValueType.F32Array && Floats(v).Length == 3), $"dragging a handle sends EVENT_VALUE with three sizes: {S(drag)}");
        if (drag.Count > 0)
        {
            var sizes = Floats(drag[^1]);
            s.Check(Close(sizes[0], 160, 3) && Close(sizes[1], 100, 1) && Close(sizes.Sum() + 2 * HandleW, SpW, 1),
                $"the last event is the sizes after the drag: (160, 100, 132), 400 with the handles ({S(drag.Skip(drag.Count - 1))})");
            s.Check(drag.Zip(drag.Skip(1)).All(p => Floats(p.Second)[0] >= Floats(p.First)[0] - 0.01f), "the first pane only grows while the handle is dragged right");
            s.Check(At(Horizontal("after drag"), SpX + (int)Math.Round(sizes[0]), SpX + (int)Math.Round(sizes[0]) + HandleW + 100), "the picture shows the sizes of the last event");
        }

        // SET SIZES after the drag moves the handles back and still does not echo.
        events.Clear();
        r.Cmd.SetF32Array(View, Protocol.PropertyId.Sizes, new float[] { 100, 100 });
        r.Apply("sizes again");
        events.AddRange(r.Frame(5));
        s.Check(NoValues(events), $"SET SIZES after a drag does not echo ({S(events)})");
        s.Check(At(Horizontal("sizes 100, 100"), SpX + 100, SpX + 100 + HandleW + 100), "SIZES (100, 100) after a drag");

        // An entry <= 0 and an empty array give the pane its implicit size back.
        r.Cmd.SetF32Array(View, Protocol.PropertyId.Sizes, new float[] { 0, 100 });
        r.Apply("sizes 0 100");
        s.Check(At(Horizontal("sizes 0, 100"), SpX + 50, SpX + 50 + HandleW + 100), "an entry 0 is the implicit size of the pane (50)");
        r.Cmd.SetF32Array(View, Protocol.PropertyId.Sizes, new float[0]);
        r.Apply("sizes empty");
        s.Check(At(Horizontal("sizes empty"), SpX + 50, SpX + 50 + HandleW + 50), "an empty SIZES: the implicit sizes again");

        // The vertical view: a drag on a handle sends the heights.
        r.Cmd.SetF32Array(Tall, Protocol.PropertyId.Sizes, new float[] { 100, 80 });
        r.Apply("sizes tall");
        r.Frame(3);
        var vdrag = Values(Drag(r, SpVX + 150, SpVY + 100 + 2, SpVX + 150, SpVY + 100 + 2 + 30, 8), HTall);
        s.Info($"vertical drag: {S(vdrag)}");
        s.Check(vdrag.Count >= 2 && vdrag.All(v => v.ValueType == Protocol.ValueType.F32Array && Floats(v).Length == 3), $"vertical SplitView: dragging a handle sends the three heights: {S(vdrag)}");
        if (vdrag.Count > 0)
        {
            var sizes = Floats(vdrag[^1]);
            s.Check(Close(sizes[0], 130, 3) && Close(sizes[1], 80, 1) && Close(sizes.Sum() + 2 * HandleW, SpVH, 1), $"the heights after the drag: (130, 80, 82) ({S(vdrag.Skip(vdrag.Count - 1))})");
        }

        // A pane that moves and one that goes: the view follows the children, the host sends SIZES again.
        r.Cmd.SetF32Array(View, Protocol.PropertyId.Sizes, new float[] { 120, 100 });
        r.Apply("sizes before the structure change");
        r.Cmd.Reparent(13, View, 0);
        r.Apply("pane move");
        events.Clear();
        events.AddRange(r.Frame(3));
        order = PaneColors();
        s.Check(order == "201", $"a pane moved to the front: blue, red, green = 201 ({order})");
        r.Cmd.Destroy(12);
        r.Cmd.SetF32Array(View, Protocol.PropertyId.Sizes, new float[] { 120, 0 });
        r.Apply("pane destroy");
        events.AddRange(r.Frame(3));
        s.Check(At(Horizontal("one pane less"), SpX + 120), "a pane destroyed: two panes, one handle");
        s.Check(NoValues(events), $"moving and removing panes sends nothing ({S(events)})");

        // Drawing order: pane i + 1 is drawn over pane i, also after an insert and a move. The first child (150 wide) is wider than its
        // slot (60) and reaches into the next panes.
        const int ZX = 50, ZY = 450, ZH = 60;
        const uint Z = 4, HZ = 104;
        Host(r, Protocol.ElementType.SplitView, Z, HZ, ZX, ZY, 300, ZH, 3);
        Rect(r, 41, Z, 0, Red, 0, 0, 150, ZH);
        Rect(r, 42, Z, 1, Blue, 0, 0, 60, ZH);
        r.Cmd.SetF32Array(Z, Protocol.PropertyId.Sizes, new float[] { 60 });
        r.Apply("draw order create");
        string Over3(params int[] dx)
        {
            using var a = Grab(s, r, "layout-split-view.png");
            return string.Join("", dx.Select(d => Kind(Px(a, ZX + d, ZY + ZH / 2))));
        }
        int Kind(Color c)
        {
            for (int i = 0; i < Colors.Length; i++)
                if (Is(c, i))
                    return i;
            return IsHandle(c) ? 8 : 9;
        }
        // Red 0, green 1, blue 2 at x 90 (over the second pane's child) and 140 (further right); 8 = handle, 9 = something else.
        var z = Over3(90, 140);
        s.Check(z == "20", $"draw order: the second pane (blue) is over the first one (red), red shows beyond it: {z} (blue, red = 20)");
        {
            using var a = Grab(s, r, "layout-split-view.png");
            s.Info($"draw order: at the handle (x {ZX + 62}) there is {Kind(Px(a, ZX + 62, ZY + ZH / 2))} (8 = handle, 0 = red)");
        }

        Rect(r, 43, Z, 1, Green, 0, 0, 60, ZH); // inserted between
        r.Apply("draw order insert");
        z = Over3(90, 140);
        s.Check(z == "12", $"draw order after an insert: green (second) over red, blue (third) over red beyond it: {z} (green, blue = 12)");

        r.Cmd.Reparent(42, Z, 0); // blue moves to the front
        r.Cmd.SetF32Array(Z, Protocol.PropertyId.Sizes, new float[] { 60, 60 });
        r.Apply("draw order move");
        z = Over3(30, 90, 140);
        s.Check(z == "201", $"draw order after a move: blue, red, green panes, green (last) over red: {z} (blue, red, green = 201)");

        r.Cmd.Destroy(View);
        r.Cmd.Destroy(Tall);
        r.Cmd.Destroy(Z);
        r.Apply("split views destroy");
        r.Finish();
    }

    // --- SET_STYLE ---

    private static void RunStyle(Scenario s)
    {
        const uint Frame = 1, Pane = 2, GroupBox = 3, Page = 4, View = 5, Split = 6;
        var r = new Rig(s, "VL.Qt layout style test");
        // Row 1: Frame (with a child), Pane, GroupBox; row 2: Page, ScrollView, SplitView (two panes). 200 x 100 each.
        var hosts = new[]
        {
            (Frame, Protocol.ElementType.Frame, 20, 20), (Pane, Protocol.ElementType.Pane, 240, 20), (GroupBox, Protocol.ElementType.GroupBox, 460, 20),
            (Page, Protocol.ElementType.Page, 20, 160), (View, Protocol.ElementType.ScrollView, 240, 160), (Split, Protocol.ElementType.SplitView, 460, 160),
        };
        uint order = 0;
        foreach (var (id, type, x, y) in hosts)
            Host(r, type, id, 100 + id, x, y, 200, 100, order++);
        Rect(r, 11, Frame, 0, Red, 0, 0, 40, 30);
        Rect(r, 12, Split, 0, Red, 0, 0, 20, 20);
        Rect(r, 13, Split, 1, Red, 0, 0, 20, 20);
        r.Cmd.SetF32Array(Split, Protocol.PropertyId.Sizes, new float[] { 100 });
        r.Apply("hosts create");
        r.Away();
        r.Frame(3);

        // A pixel of the frame of each host that no child covers.
        Color FrameAt(Bitmap a, uint id)
        {
            var (_, _, x, y) = hosts.First(h => h.Item1 == id);
            return id == View ? Px(a, x + 196, y + 50) : Px(a, x + 180, y + 85);
        }
        Color HandleAt(Bitmap a) => Px(a, 460 + 100 + 2, 160 + 60);

        using (var a = Grab(s, r, "layout-style.png"))
        {
            foreach (var (id, type, _, _) in hosts)
                s.Check(IsFrame(FrameAt(a, id)), $"base style: host {type} has the frame colour ({FrameAt(a, id)})");
            s.Check(IsHandle(HandleAt(a)), $"base style: the SplitView handle has the indicator colour ({HandleAt(a)})");
        }

        // SET_STYLE: the frame colour of all six, the handle colour of the SplitView.
        foreach (var (id, _, _, _) in hosts)
        {
            r.Cmd.BeginStyle(id, 0);
            r.Cmd.StyleColor(Protocol.StyleField.FrameColor, Protocol.StyleState.Normal, 1, 0, 0, 1);
            if (id == Split)
                r.Cmd.StyleColor(Protocol.StyleField.IndicatorColor, Protocol.StyleState.Normal, 0, 1, 1, 1);
            r.Cmd.EndStyle();
        }
        r.Apply("set style");
        using (var a = Grab(s, r, "layout-style.png"))
        {
            foreach (var (id, type, _, _) in hosts)
                s.Check(Near(FrameAt(a, id), 255, 0, 0), $"SET_STYLE FrameColor: host {type} is red ({FrameAt(a, id)})");
            s.Check(Near(HandleAt(a), 0, 255, 255), $"SET_STYLE IndicatorColor: the SplitView handle is cyan ({HandleAt(a)})");
        }

        // A state of its own: ENABLED off takes the Disabled entry (the base style's, then ours).
        r.Cmd.SetBool(Frame, Protocol.PropertyId.Enabled, false);
        r.Apply("frame disabled");
        using (var a = Grab(s, r, "layout-style.png"))
            s.Check(Near(FrameAt(a, Frame), 0x2E, 0x2E, 0x2E), $"ENABLED off: the Disabled colour of the base style stays ({FrameAt(a, Frame)})");
        r.Cmd.BeginStyle(Frame, 0);
        r.Cmd.StyleColor(Protocol.StyleField.FrameColor, Protocol.StyleState.Disabled, 0, 1, 0, 1);
        r.Cmd.EndStyle();
        r.Apply("frame disabled style");
        using (var a = Grab(s, r, "layout-style.png"))
            s.Check(Near(FrameAt(a, Frame), 0, 255, 0), $"SET_STYLE Disabled: the disabled Frame is green ({FrameAt(a, Frame)})");
        r.Cmd.SetBool(Frame, Protocol.PropertyId.Enabled, true);
        r.Apply("frame enabled");

        // The padding of the style moves the children; PADDING wins over it.
        Point Child()
        {
            using var a = Grab(s, r, "layout-style.png");
            var (min, _) = Box(a, Red, 20, 20, 20 + 200, 20 + 100);
            return min.X < 0 ? new Point(-1, -1) : new Point(min.X - 20, min.Y - 20);
        }
        var start = Child();
        s.Check(Math.Abs(start.X - 8) <= 1 && Math.Abs(start.Y - 4) <= 1, $"base style padding (8, 4): {start}");
        r.Cmd.BeginStyle(Frame, 0);
        r.Cmd.StyleF32(Protocol.StyleField.FramePaddingX, Protocol.StyleState.Normal, 20);
        r.Cmd.StyleF32(Protocol.StyleField.FramePaddingY, Protocol.StyleState.Normal, 12);
        r.Cmd.EndStyle();
        r.Apply("frame padding style");
        var styled = Child();
        s.Check(Math.Abs(styled.X - 20) <= 1 && Math.Abs(styled.Y - 12) <= 1, $"SET_STYLE FramePaddingX/Y (20, 12) move the children: {styled}");
        r.Cmd.SetF32(Frame, Protocol.PropertyId.Padding, 2);
        r.Apply("frame padding pin");
        var pinned = Child();
        s.Check(Math.Abs(pinned.X - 2) <= 1 && Math.Abs(pinned.Y - 2) <= 1, $"PADDING 2 wins over the style's padding: {pinned}");

        foreach (var (id, _, _, _) in hosts)
            r.Cmd.Destroy(id);
        r.Apply("hosts destroy");
        r.Finish();
    }
}
