using System;
using System.Collections.Generic;
using System.Drawing;
using NUnit.Framework;
using VL.Qt;
using VL.Qt.Interop;
using VL.Qt.Wire;
using F = VL.Qt.Wire.Protocol.TextStyleField;

// RICH_TEXT in QtNative: a QTextDocument drawn by QSGTextNode. Html with a heading, bold, italic and a list draws and reports
// a measured size (EVENT_MEASURED) that follows text, format, wrap and style; the render type switches on a live element;
// slot 0 of SET_TEXT_STYLES sets the default font of the document. Read back with vlqt_test_text_font. Grabs go to
// <OutDir>/05_rich_text*.png; checks count ink in regions (no reference image).
[TestFixture, NonParallelizable]
public static class RichTextTest
{
    private const uint Doc = 1;
    private const uint Handle = 7;
    private const string Html = "<h1>Heading</h1><p><b>bold</b> and <i>italic</i> text</p><ul><li>one</li><li>two</li></ul>";

    /// <summary>Rich text element.</summary>
    [Test, Category("richtext")]
    public static void RichText() => Scenario.Run(Run);

    private static bool IsBg(Color c) => Math.Abs(c.R - 0x20) < 24 && Math.Abs(c.G - 0x20) < 24 && Math.Abs(c.B - 0x20) < 24;

    private static int Ink(Bitmap a, int x, int y, int w, int h)
    {
        int count = 0;
        for (int yy = y; yy < y + h; yy++)
            for (int xx = x; xx < x + w; xx++)
                if (!IsBg(a.GetPixel(xx * a.Width / 800, yy * a.Height / 600)))
                    count++;
        return count;
    }

    private static void Run(Scenario s)
    {
        var w = NativeCalls.CreateWindow(800, 600, "VL.Qt rich text test");
        s.Check(w != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(w);
        var cmd = new CommandWriter();
        var buf = new byte[1 << 16];
        void Apply(string what)
        {
            var rc = Native.Apply(w, cmd.EndFrame());
            s.Check(rc == 0, $"{what} ({rc}) {(rc != 0 ? Native.LastError() : "")}");
        }
        Native.Result ApplyRc() => Native.Apply(w, cmd.EndFrame());
        // The last EVENT_MEASURED of the element since the previous poll, null if none.
        float[]? Measured()
        {
            s.Pump(2);
            int n = NativeCalls.Poll(w, buf);
            s.Check(n >= 0, $"poll ({n})");
            float[]? m = null;
            foreach (var r in MeasureTest.Parse(buf.AsSpan(0, Math.Max(n, 0)), s))
                if (r.Event == Protocol.EventId.Measured && r.Handle == Handle)
                    m = r.V;
            return m;
        }
        Dictionary<string, string> Font() => TextStyleTest.Font(w, Doc);
        static string S(float[]? v) => v is null ? "none" : string.Join(", ", v);

        cmd.Clear();
        cmd.ClearColor(0x20 / 255f, 0x20 / 255f, 0x20 / 255f, 1);
        cmd.Create(Doc, Protocol.ElementType.RichText);
        cmd.SetPlace(Doc, 20, 20, 600, 400);
        cmd.SetString(Doc, Protocol.PropertyId.Text, Html);
        cmd.SetF32(Doc, Protocol.PropertyId.FontSize, 24);
        cmd.SetColor(Doc, Protocol.PropertyId.Color, 1, 1, 1, 1);
        cmd.Reparent(Doc, 0, 0);
        cmd.Bind(Doc, Handle);
        Apply("rich text scene");

        // Measured size = document size: a heading, a paragraph and two list items are several lines, narrower than 600.
        var html = Measured();
        s.Check(html is { Length: 2 } && html[0] > 100 && html[0] < 600 && html[1] > 4 * 24,
            $"Html -> MEASURED w in (100, 600), h > 4 lines ({S(html)})");
        using (var a = s.Grab(w, "05_rich_text.png"))
        {
            var inside = Ink(a, 20, 20, 600, 400);
            var right = Ink(a, 625, 20, 170, 400);
            s.Check(inside > 1000 && right == 0, $"Html draws inside its bounds ({inside} px inside, {right} right of it)");
        }
        var font = Font();
        s.Check(font.GetValueOrDefault("pixelSize") == "24" && font.GetValueOrDefault("textFormat") == "1"
            && font.GetValueOrDefault("color") == "#ffffffff",
            $"pins reach the document: pixelSize 24, Html, white ({font.GetValueOrDefault("pixelSize")}, {font.GetValueOrDefault("textFormat")}, {font.GetValueOrDefault("color")})");

        // Plain text format: the tags are text, one line.
        cmd.Clear();
        cmd.SetI32(Doc, Protocol.PropertyId.TextFormat, 0);
        Apply("text format plain");
        var plain = Measured();
        s.Check(plain is { Length: 2 } && html is { } h0 && plain[0] > h0[0] && plain[1] < h0[1],
            $"plain text format: tags as text in one line, wider and lower ({S(html)} -> {S(plain)})");
        cmd.Clear();
        cmd.SetI32(Doc, Protocol.PropertyId.TextFormat, 1);
        Apply("text format Html");
        var back = Measured();
        s.Check(back is { } b && html is { } h1 && b[0] == h1[0] && b[1] == h1[1], $"Html again ({S(back)})");

        // Wrap in a narrow item: measured width stays the natural width, height grows.
        cmd.Clear();
        cmd.SetPlace(Doc, 20, 20, 90, 400);
        cmd.SetI32(Doc, Protocol.PropertyId.WrapMode, 1);
        Apply("wrap narrow");
        var wrapped = Measured();
        s.Check(wrapped is { } wr && html is { } h2 && wr[0] == h2[0] && wr[1] > h2[1],
            $"word wrap at 90: natural width kept, taller ({S(html)} -> {S(wrapped)})");
        cmd.Clear();
        cmd.SetPlace(Doc, 20, 20, 600, 400);
        cmd.SetI32(Doc, Protocol.PropertyId.WrapMode, 0);
        Apply("no wrap");
        Measured();

        // Line height of the pin on every block, and back to the parsed ones.
        cmd.Clear();
        cmd.SetF32(Doc, Protocol.PropertyId.LineHeight, 2);
        Apply("line height 2");
        var tall = Measured();
        s.Check(tall is { } t && html is { } h3 && t[1] > h3[1] * 1.5f, $"line height 2 ({S(html)} -> {S(tall)})");
        cmd.Clear();
        cmd.SetF32(Doc, Protocol.PropertyId.LineHeight, 1);
        Apply("line height 1");
        var again = Measured();
        s.Check(again is { } ag && html is { } h4 && ag[1] == h4[1], $"line height 1 restores the document ({S(again)})");

        // Slot 0 of SET_TEXT_STYLES = the default font and color of the document, over the pins.
        cmd.Clear();
        cmd.BeginTextStyles(Doc, 0);
        cmd.TextStyleF32(0, F.FontSize, 36);
        cmd.TextStyleI32(0, F.Weight, 700);
        cmd.TextStyleColor(0, F.Color, 1, 0, 0, 1);
        cmd.EndTextStyles();
        Apply("style slot 0");
        var styled = Measured();
        font = Font();
        s.Check(font.GetValueOrDefault("pixelSize") == "36" && font.GetValueOrDefault("weight") == "700"
            && font.GetValueOrDefault("color") == "#ffff0000",
            $"style slot 0: pixelSize 36, weight 700, red ({font.GetValueOrDefault("pixelSize")}, {font.GetValueOrDefault("weight")}, {font.GetValueOrDefault("color")})");
        s.Check(styled is { } st && html is { } h5 && st[0] > h5[0] && st[1] > h5[1], $"bigger style font, bigger document ({S(html)} -> {S(styled)})");
        cmd.Clear();
        cmd.BeginTextStyles(Doc, 0);
        cmd.TextStyleUnset(0, F.FontSize);
        cmd.TextStyleUnset(0, F.Weight);
        cmd.TextStyleUnset(0, F.Color);
        cmd.EndTextStyles();
        Apply("style slot 0 unset");
        var unstyled = Measured();
        font = Font();
        s.Check(font.GetValueOrDefault("pixelSize") == "24" && font.GetValueOrDefault("color") == "#ffffffff"
            && unstyled is { } un && html is { } h6 && un[0] == h6[0] && un[1] == h6[1],
            $"unset style: the pins again ({font.GetValueOrDefault("pixelSize")}, {font.GetValueOrDefault("color")}, {S(unstyled)})");

        // Render type: each wire value on the live element draws (QSGTextNode: 0 distance field, 1 native, 2 curve).
        string[] names = ["distance field", "curve", "native"];
        string[] nodeTypes = ["0", "2", "1"];
        for (var i = 0; i < 3; i++)
        {
            cmd.Clear();
            cmd.SetI32(Doc, Protocol.PropertyId.RenderType, i);
            Apply($"render type {names[i]}");
            s.Pump(2);
            using var a = s.Grab(w, $"05_rich_text_render_type_{i}.png");
            var ink = Ink(a, 20, 20, 600, 400);
            var type = Font().GetValueOrDefault("renderType");
            s.Check(ink > 1000 && type == nodeTypes[i], $"render type {names[i]} draws ({ink} px), node type {type}");
        }
        cmd.Clear();
        cmd.SetI32(Doc, Protocol.PropertyId.RenderType, 3);
        var rc = ApplyRc();
        s.Check(rc == Native.Result.BadArgument, $"render type 3 -> BadArgument ({rc}: {Native.LastError()})");

        // Elide is accepted and ignored; Text-only values are refused like on Text.
        cmd.Clear();
        cmd.SetI32(Doc, Protocol.PropertyId.Elide, 1);
        Apply("elide accepted");
        cmd.Clear();
        cmd.SetI32(Doc, Protocol.PropertyId.TextFormat, 2);
        rc = ApplyRc();
        s.Check(rc == Native.Result.BadArgument, $"text format 2 -> BadArgument ({rc}: {Native.LastError()})");
        cmd.Clear();
        cmd.SetF32(Doc, Protocol.PropertyId.Radius, 1);
        rc = ApplyRc();
        s.Check(rc == Native.Result.UnknownProperty, $"radius on rich text -> UnknownProperty ({rc}: {Native.LastError()})");

        Native.vlqt_scene_destroy(w);
    }
}
