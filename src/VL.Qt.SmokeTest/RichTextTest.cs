using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Qt;
using VL.Qt.Elements;
using VL.Qt.Interop;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Wire;
using Color = System.Drawing.Color;
using F = VL.Qt.Wire.Protocol.TextStyleField;

// RICH_TEXT in QtNative: a QTextDocument drawn by QSGTextNode. Html with a heading, bold, italic and a list draws and reports
// a measured size (EVENT_MEASURED) that follows text, format, wrap and style; the render type switches on a live element;
// slot 0 of SET_TEXT_STYLES sets the default font of the document; Autofit scales the default font and the sizes in the text.
// Read back with vlqt_test_text_font. Grabs go to <OutDir>/05_rich_text*.png; checks count ink in regions. The reference image
// of an Html sample is the scene "richtext" of ReferenceScenesTest. RichTextSwitch: the Text node's Format pin through the
// Reconciler, Text <-> Rich Text many times (the element is replaced; QQuickItem count as before).
[TestFixture, NonParallelizable]
public static class RichTextTest
{
    private const uint Doc = 1;
    private const uint Handle = 7;
    private const string Html = "<h1>Heading</h1><p><b>bold</b> and <i>italic</i> text</p><ul><li>one</li><li>two</li></ul>";

    /// <summary>Rich text element.</summary>
    [Test, Category("richtext")]
    public static void RichText() => Scenario.Run(Run);

    /// <summary>Text node switching between Text and Rich Text through the reconciler.</summary>
    [Test, Category("richtext")]
    public static void RichTextSwitch() => Scenario.Run(RunSwitch);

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

        // Measured size = the document: natural width and height at the item's width, read back from the document itself.
        {
            var doc = Font();
            float.TryParse(doc.GetValueOrDefault("documentWidth"), NumberStyles.Float, CultureInfo.InvariantCulture, out var dw);
            float.TryParse(doc.GetValueOrDefault("documentHeight"), NumberStyles.Float, CultureInfo.InvariantCulture, out var dh);
            s.Check(html is { } hm && Math.Abs(hm[0] - dw) < 0.01f && Math.Abs(hm[1] - dh) < 0.01f && dw > 0 && dh > 0,
                $"measured size = document size ({S(html)} vs {dw} x {dh})");
        }

        // Autofit: one scale factor for the whole document (font sizes in the text included). The start is the Html at 24 px in
        // 600 x 400 (measured `html`); the first frames of every step set the box and the mode together.
        float Scale() => float.Parse(Font().GetValueOrDefault("fontScale") ?? "nan", CultureInfo.InvariantCulture);
        cmd.Clear();
        cmd.SetPlace(Doc, 20, 20, 150, 60);
        cmd.SetI32(Doc, Protocol.PropertyId.FontSizeMode, 3);
        Apply("autofit Fit 150 x 60");
        var fitted = Measured();
        s.Check(fitted is { Length: 2 } f0 && f0[0] <= 150.5f && f0[1] <= 60.5f && Math.Max(f0[0] / 150, f0[1] / 60) > 0.85f,
            $"Fit: the document fits 150 x 60 and uses it ({S(fitted)}, scale {Scale()}, pixelSize {Font().GetValueOrDefault("pixelSize")})");
        s.Check(int.Parse(Font().GetValueOrDefault("pixelSize") ?? "0") < 24 && Scale() < 1, "Fit shrinks the default font (Font Size is the maximum)");
        using (var a = s.Grab(w, "05_rich_text_fit.png"))
        {
            var inside = Ink(a, 20, 20, 150, 62);
            var right = Ink(a, 175, 20, 400, 400);
            var below = Ink(a, 20, 85, 600, 300);
            s.Check(inside > 200 && right == 0 && below == 0, $"Fit draws inside the box ({inside} px inside, {right} right, {below} below)");
        }
        // A box the text fits: nothing is shrunk (the factor is at most 1).
        cmd.Clear();
        cmd.SetPlace(Doc, 20, 20, 600, 400);
        Apply("autofit Fit big box");
        var roomy = Measured();
        s.Check(Scale() == 1 && roomy is { } r0 && html is { } h7 && r0[0] == h7[0] && r0[1] == h7[1],
            $"Fit in a roomy box keeps the size (scale {Scale()}, {S(roomy)})");

        // HorizontalFit looks at the width only: a box too low for the text does not shrink it further.
        cmd.Clear();
        cmd.SetPlace(Doc, 20, 20, 150, 20);
        cmd.SetI32(Doc, Protocol.PropertyId.FontSizeMode, 1);
        Apply("autofit HorizontalFit");
        var horizontal = Measured();
        s.Check(horizontal is { Length: 2 } hz && hz[0] <= 150.5f && hz[0] > 135 && hz[1] > 40, $"HorizontalFit: fits the width only ({S(horizontal)})");

        // VerticalFit with wrapping, then the height changes alone: the font size is found again (a height change marks the fit).
        cmd.Clear();
        cmd.SetPlace(Doc, 20, 20, 150, 60);
        cmd.SetI32(Doc, Protocol.PropertyId.FontSizeMode, 2);
        cmd.SetI32(Doc, Protocol.PropertyId.WrapMode, 1);
        Apply("autofit VerticalFit 150 x 60");
        var low = Measured();
        float scaleLow = Scale();
        cmd.Clear();
        cmd.SetPlace(Doc, 20, 20, 150, 120);
        Apply("autofit VerticalFit 150 x 120");
        var high = Measured();
        s.Check(low is { Length: 2 } lo && high is { Length: 2 } hi && lo[1] <= 60.5f && hi[1] <= 120.5f && hi[1] > lo[1] * 1.3f && Scale() > scaleLow,
            $"VerticalFit follows a height change alone (60: {S(low)} scale {scaleLow}; 120: {S(high)} scale {Scale()})");

        // Explicit font sizes in the text are scaled too, else this document (a 60 px word in a 50 px box) could never fit.
        cmd.Clear();
        cmd.SetString(Doc, Protocol.PropertyId.Text, "<p>small <span style=\"font-size:60px\">BIG</span></p>");
        cmd.SetPlace(Doc, 20, 20, 200, 50);
        cmd.SetI32(Doc, Protocol.PropertyId.FontSizeMode, 3);
        cmd.SetI32(Doc, Protocol.PropertyId.WrapMode, 0);
        Apply("autofit explicit size");
        var explicitFit = Measured();
        s.Check(explicitFit is { Length: 2 } ef && ef[0] <= 200.5f && ef[1] <= 50.5f && Math.Max(ef[0] / 200, ef[1] / 50) > 0.8f,
            $"Fit scales explicit font sizes of the text ({S(explicitFit)}, scale {Scale()})");
        cmd.Clear();
        cmd.SetI32(Doc, Protocol.PropertyId.FontSizeMode, 0);
        Apply("autofit Fixed again");
        var unfit = Measured();
        s.Check(Scale() == 1 && Font().GetValueOrDefault("pixelSize") == "24" && unfit is { Length: 2 } uf && uf[1] >= 60,
            $"Fixed again: sizes of the text restored (scale {Scale()}, {S(unfit)})");
        cmd.Clear();
        cmd.SetString(Doc, Protocol.PropertyId.Text, Html);
        cmd.SetPlace(Doc, 20, 20, 600, 400);
        Apply("html again");
        var htmlAgain = Measured();
        s.Check(htmlAgain is { } ha && html is { } h8 && ha[0] == h8[0] && ha[1] == h8[1], $"Html at 24 px again as at the start ({S(htmlAgain)})");

        // Wrapped text: Fit in a small box, then Fixed again measures as Fixed did before (the natural width is that of the
        // unscaled text, not of the fitted one) and the scale is back at 1.
        cmd.Clear();
        cmd.SetPlace(Doc, 20, 20, 200, 400);
        cmd.SetI32(Doc, Protocol.PropertyId.WrapMode, 1);
        Apply("wrapped Fixed 200 x 400");
        var wrapFixed = Measured();
        cmd.Clear();
        cmd.SetPlace(Doc, 20, 20, 120, 60);
        cmd.SetI32(Doc, Protocol.PropertyId.FontSizeMode, 3);
        Apply("wrapped Fit 120 x 60");
        var wrapFit = Measured();
        float wrapFitScale = Scale();
        cmd.Clear();
        cmd.SetPlace(Doc, 20, 20, 200, 400);
        cmd.SetI32(Doc, Protocol.PropertyId.FontSizeMode, 0);
        Apply("wrapped Fixed again");
        var wrapBack = Measured();
        s.Check(wrapFit is { } wf && wrapFixed is { } w0 && wrapBack is { } wb && wrapFitScale < 1 && Scale() == 1 && wf[0] < w0[0]
                && wb[0] == w0[0] && wb[1] == w0[1],
            $"wrapped Fit then Fixed again measures as before (Fixed {S(wrapFixed)}, Fit {S(wrapFit)} scale {wrapFitScale}, again {S(wrapBack)} scale {Scale()})");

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

    private static void RunSwitch(Scenario s)
    {
        var w = NativeCalls.CreateWindow(800, 600, "VL.Qt rich text switch test");
        s.Check(w != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(w);
        var cmd = new CommandWriter();
        var rec = new Reconciler(cmd, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        var log = new NodeLog();
        using var node = new TextNode(log.Errors);

        void Frame(Element root, string what, bool clear = false, bool quiet = false)
        {
            cmd.Clear();
            if (clear) cmd.ClearColor(0x20 / 255f, 0x20 / 255f, 0x20 / 255f, 1);
            rec.Update(root, SpaceMapping.Default);
            if (cmd.Length > 0)
            {
                var rc = Native.Apply(w, cmd.EndFrame());
                // Only a failure is recorded: the 200 switch rounds would fill the check list.
                if (rc != 0 || !quiet)
                    s.Check(rc == 0, $"{what} ({rc}) {(rc != 0 ? Native.LastError() : "")}");
            }
            s.Pump(2);
        }
        int Items() => int.Parse(System.Text.RegularExpressions.Regex.Match(NativeCalls.PerfPageText(w, 2), @"QML items\s+(\d+)").Groups[1].Value);
        // The same text node with a style, once as plain text and once as Html.
        var style = new TextStyle { FontFamily = "", Weight = 700 };
        TextNodeCall.Result Call(TextFormat format, string text = Html)
            => node.UpdateText(size: new Vector2(6, 4), text: text, fontSize: 0.24f, format: format, style: style);

        var plain = Call(TextFormat.PlainText);
        Frame(plain.Element, "plain text", clear: true);
        s.Check(plain.Element.Type == ElementType.Text && rec.Root?.Type == ElementType.Text, "PlainText -> TEXT element");
        var itemsText = Items();
        var html = Call(TextFormat.Html);
        Frame(html.Element, "html");
        s.Check(html.Element.Type == ElementType.RichText && rec.Root?.Type == ElementType.RichText, "Html -> RICH_TEXT element");
        var itemsRich = Items();
        using (var a = s.Grab(w, "05_rich_text_switch.png"))
        {
            var ink = Ink(a, 0, 0, 800, 600);
            s.Check(ink > 1000, $"Html drawn after the switch ({ink} px)");
        }

        // Many switches: the element is replaced each time, nothing is left behind in the scene.
        const int rounds = 200;
        for (var i = 0; i < rounds; i++)
        {
            Frame(Call(i % 2 == 0 ? TextFormat.PlainText : TextFormat.Html, "round " + i + " <b>x</b>").Element, "switch round", quiet: true);
        }
        Frame(Call(TextFormat.PlainText).Element, "plain text again");
        s.Pump(5);
        var itemsAfterText = Items();
        Frame(Call(TextFormat.Html).Element, "html again");
        s.Pump(5);
        var itemsAfterRich = Items();
        s.Check(itemsAfterText == itemsText && itemsAfterRich == itemsRich,
            $"{rounds} switches leak no items (Text {itemsText} -> {itemsAfterText}, Rich Text {itemsRich} -> {itemsAfterRich})");
        s.Check(log.Shown is null, $"no node error ({log.Shown})");

        Native.vlqt_scene_destroy(w);
    }
}
