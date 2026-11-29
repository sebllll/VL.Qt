using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Qt;
using VL.Qt.Elements;
using VL.Qt.Interop;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Wire;
using F = VL.Qt.Wire.Protocol.TextStyleField;
using R = VL.Qt.Wire.Protocol.TextRole;

// Role styles of RICH_TEXT (slots 1..12 of SET_TEXT_STYLES = vlqt_text_role): every role restyled, read back as the format at a
// word of the document (vlqt_test_rich_text_format: the font of the glyph run drawn there plus the char and block format).
// Cascade pins < Style < role < style="" in the text: an inline style wins field by field; a field the role leaves unset keeps
// Qt's look of the tag; a style="" that looks like a tag (font-weight:700 on a span) is no role. Axes and features land on the
// ranges of their roles, also the four found by a probe parse (b/strong, i/em, code/pre/tt, blockquote). The styles survive a
// new text, follow Autofit, a change of only the axes lays them over again, and unsetting a role restores Qt's look. A link
// in the role color draws in that color. Grab: <OutDir>/05_rich_text_roles.png.
[TestFixture, NonParallelizable]
public static class RichTextRolesTest
{
    private const uint Doc = 1;
    private const uint LinkDoc = 2;
    private const string Html =
        "<h1>HeadA</h1><h2>HeadB</h2><h3>HeadC</h3><h4>HeadD</h4><h5>HeadE</h5><h6>HeadF</h6>"
        + "<p>x <b>BoldA</b> <strong>BoldB</strong> <i>ItalA</i> <em>ItalB</em> <code>CodeA</code> <tt>CodeB</tt> <a href=\"u\">LinkA</a> PlainA</p>"
        + "<pre>CodeC</pre><blockquote>QuoteA</blockquote><blockquote><p>QuoteB</p></blockquote><ul><li>ItemA</li></ul>"
        + "<p><b style=\"color:#00ff00\">InlineB</b> <span style=\"font-weight:700\">CssBold</span> <a href=\"v\" style=\"color:#0000ff\">InlineL</a></p>";

    /// <summary>Role styles of a Rich Text element.</summary>
    [Test, Category("richtext")]
    public static void RichTextRoles() => Scenario.Run(Run);

    /// <summary>Role styles through the C# path: Text node with a Text Style Sheet, reconciler, QtNative.</summary>
    [Test, Category("richtext")]
    public static void RichTextRolesNode() => Scenario.Run(RunNode);

    private delegate Native.Result Reader(byte[]? buffer, int cap, out int written, out int required);

    // The format at the first occurrence of find as the dictionary of the key=value lines; empty if find is not there.
    private static Dictionary<string, string> Format(SceneHandle w, uint id, string find)
    {
        Reader read = (byte[]? b, int cap, out int written, out int required) => NativeTest.vlqt_test_rich_text_format(w, id, find, b, cap, out written, out required);
        read(null, 0, out _, out var required);
        var buffer = new byte[Math.Max(required, 1)];
        var rc = read(buffer, buffer.Length, out var written, out _);
        var result = new Dictionary<string, string>();
        if (rc != Native.Result.Ok)
            return result;
        foreach (var line in Encoding.UTF8.GetString(buffer, 0, Math.Max(written - 1, 0)).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = line.IndexOf('=');
            result[line.Substring(0, eq)] = line.Substring(eq + 1);
        }
        return result;
    }

    private static void Run(Scenario s)
    {
        var w = NativeCalls.CreateWindow(800, 600, "VL.Qt rich text roles test");
        s.Check(w != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(w);
        var cmd = new CommandWriter();
        void Apply(string what)
        {
            var rc = Native.Apply(w, cmd.EndFrame());
            s.Check(rc == 0, $"{what} ({rc}) {(rc != 0 ? Native.LastError() : "")}");
        }
        string Get(string find, string key) => Format(w, Doc, find).GetValueOrDefault(key) ?? "?";
        int Int(string find, string key) => int.TryParse(Get(find, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : -1;
        void Expect(string what, string find, params (string Key, string Value)[] expected)
        {
            var f = Format(w, Doc, find);
            var wrong = new List<string>();
            foreach (var (key, value) in expected)
                if (f.GetValueOrDefault(key) != value)
                    wrong.Add($"{key}={f.GetValueOrDefault(key) ?? "?"} (want {value})");
            s.Check(wrong.Count == 0, $"{what}: {find} {(wrong.Count == 0 ? "ok" : string.Join(", ", wrong))}");
        }

        cmd.Clear();
        cmd.ClearColor(0x20 / 255f, 0x20 / 255f, 0x20 / 255f, 1);
        cmd.Create(Doc, Protocol.ElementType.RichText);
        cmd.SetPlace(Doc, 10, 10, 500, 580);
        cmd.SetString(Doc, Protocol.PropertyId.Text, Html);
        cmd.SetF32(Doc, Protocol.PropertyId.FontSize, 16);
        cmd.SetColor(Doc, Protocol.PropertyId.Color, 1, 1, 1, 1);
        cmd.Reparent(Doc, 0, 0);
        Apply("roles scene");

        // Qt's look of the tags without role styles.
        var headA = Int("HeadA", "pixelSize");
        var headB = Int("HeadB", "pixelSize");
        var headC = Int("HeadC", "pixelSize");
        s.Check(headA > headB && headB > headC && headC > 16 && Int("HeadA", "weight") == 700, $"default headings: sizes {headA} > {headB} > {headC} > 16, bold");
        Expect("default bold", "BoldA", ("weight", "700"), ("color", "none"));
        Expect("default link", "LinkA", ("underline", "1"), ("href", "u"));
        Expect("default italic", "ItalA", ("italic", "1"));

        // Every role restyled; H2 left unset.
        cmd.Clear();
        cmd.BeginTextStyles(Doc, 0);
        cmd.TextStyleColor(R.Strong, F.Color, 1, 0, 0, 1);
        cmd.TextStyleI32(R.Strong, F.Weight, 900);
        cmd.TextStyleAxes(R.Strong, F.VariableAxes, [new FontAxis("wdth", 75)]);
        cmd.TextStyleColor(R.Emphasis, F.Color, 0x11 / 255f, 0x22 / 255f, 0x33 / 255f, 1);
        cmd.TextStyleFeatures(R.Emphasis, F.Features, [new FontFeature("liga", 0)]);
        cmd.TextStyleColor(R.H1, F.Color, 0, 0, 0xaa / 255f, 1);
        cmd.TextStyleF32(R.H1, F.FontSize, 50);
        cmd.TextStyleAxes(R.H1, F.VariableAxes, [new FontAxis("opsz", 40)]);
        cmd.TextStyleI32(R.H3, F.Weight, 300);
        cmd.TextStyleColor(R.H4, F.Color, 0x44 / 255f, 0, 0, 1);
        cmd.TextStyleColor(R.H5, F.Color, 0x55 / 255f, 0, 0, 1);
        cmd.TextStyleColor(R.H6, F.Color, 0x66 / 255f, 0, 0, 1);
        cmd.TextStyleColor(R.Code, F.Color, 0x44 / 255f, 0x55 / 255f, 0x66 / 255f, 1);
        cmd.TextStyleF32(R.Code, F.LetterSpacing, 3);
        cmd.TextStyleFeatures(R.Code, F.Features, [new FontFeature("smcp", 1)]);
        cmd.TextStyleColor(R.Link, F.Color, 0x77 / 255f, 0x88 / 255f, 0x99 / 255f, 1);
        cmd.TextStyleBool(R.Link, F.Strikeout, true);
        cmd.TextStyleAxes(R.Link, F.VariableAxes, [new FontAxis("GRAD", 50)]);
        cmd.TextStyleColor(R.Quote, F.Color, 0xaa / 255f, 0xbb / 255f, 0xcc / 255f, 1);
        cmd.TextStyleF32(R.Quote, F.LineHeight, 2);
        cmd.TextStyleAxes(R.Quote, F.VariableAxes, [new FontAxis("slnt", -10)]);
        cmd.TextStyleColor(R.ListItem, F.Color, 0xdd / 255f, 0xee / 255f, 0xff / 255f, 1);
        cmd.TextStyleBool(R.ListItem, F.Italic, true);
        cmd.TextStyleAxes(R.ListItem, F.VariableAxes, [new FontAxis("wdth", 90)]);
        cmd.EndTextStyles();
        Apply("role styles");

        Expect("Strong <b>", "BoldA", ("color", "#ffff0000"), ("weight", "900"), ("axes", "wdth:75"));
        Expect("Strong <strong>", "BoldB", ("color", "#ffff0000"), ("weight", "900"), ("axes", "wdth:75"));
        Expect("Emphasis <i>", "ItalA", ("color", "#ff112233"), ("italic", "1"), ("features", "liga:0"));
        Expect("Emphasis <em>", "ItalB", ("color", "#ff112233"), ("italic", "1"), ("features", "liga:0"));
        Expect("H1", "HeadA", ("color", "#ff0000aa"), ("pixelSize", "50"), ("weight", "700"), ("axes", "opsz:40"));
        Expect("H2 unset keeps Qt's look", "HeadB", ("color", "none"), ("pixelSize", headB.ToString(CultureInfo.InvariantCulture)), ("weight", "700"), ("axes", ""));
        Expect("H3 weight only", "HeadC", ("weight", "300"), ("pixelSize", headC.ToString(CultureInfo.InvariantCulture)), ("color", "none"));
        Expect("H4", "HeadD", ("color", "#ff440000"));
        Expect("H5", "HeadE", ("color", "#ff550000"));
        Expect("H6", "HeadF", ("color", "#ff660000"));
        foreach (var code in new[] { "CodeA", "CodeB", "CodeC" })
            Expect("Code", code, ("color", "#ff445566"), ("letterSpacing", "3"), ("features", "smcp:1"));
        Expect("Link", "LinkA", ("color", "#ff778899"), ("underline", "1"), ("strikeout", "1"), ("axes", "GRAD:50"));
        Expect("Quote", "QuoteA", ("color", "#ffaabbcc"), ("lineHeight", "200"), ("lineHeightType", "1"), ("axes", "slnt:-10"));
        Expect("Quote with a paragraph", "QuoteB", ("color", "#ffaabbcc"), ("axes", "slnt:-10"));
        Expect("ListItem", "ItemA", ("color", "#ffddeeff"), ("italic", "1"), ("axes", "wdth:90"));
        Expect("plain text has no role", "PlainA", ("color", "none"), ("axes", ""), ("features", ""), ("weight", "400"));

        // style="" in the text wins field by field; a style that looks like a tag is no role.
        Expect("inline color wins over Strong", "InlineB", ("color", "#ff00ff00"), ("weight", "900"), ("axes", "wdth:75"));
        Expect("font-weight:700 is no Strong", "CssBold", ("color", "none"), ("weight", "700"), ("axes", ""));
        Expect("inline color wins over Link", "InlineL", ("color", "#ff0000ff"), ("strikeout", "1"));

        // Element line height on the blocks without one of their own: the quote keeps its role line height.
        cmd.Clear();
        cmd.SetF32(Doc, Protocol.PropertyId.LineHeight, 1.5f);
        Apply("pin line height 1.5");
        Expect("pin line height", "ItemA", ("lineHeight", "150"), ("lineHeightType", "1"));
        Expect("role line height wins over the pin", "QuoteA", ("lineHeight", "200"));
        cmd.Clear();
        cmd.SetF32(Doc, Protocol.PropertyId.LineHeight, 1);
        Apply("pin line height 1");
        Expect("pin line height 1 = single", "ItemA", ("lineHeightType", "0"));

        // A link in the role color draws in that color, not in the link color of the palette.
        cmd.Clear();
        cmd.Create(LinkDoc, Protocol.ElementType.RichText);
        cmd.SetPlace(LinkDoc, 520, 10, 270, 100);
        cmd.SetString(LinkDoc, Protocol.PropertyId.Text, "<a href=\"x\">MMMM</a>");
        cmd.SetF32(LinkDoc, Protocol.PropertyId.FontSize, 60);
        cmd.Reparent(LinkDoc, 0, 1);
        cmd.BeginTextStyles(LinkDoc, 0);
        cmd.TextStyleColor(R.Link, F.Color, 0, 1, 0, 1);
        cmd.EndTextStyles();
        Apply("link element");
        s.Pump(2);
        using (var a = s.Grab(w, "05_rich_text_roles.png"))
        {
            int green = 0, other = 0;
            for (var y = 10; y < 110; y++)
                for (var x = 520; x < 790; x++)
                {
                    var c = a.GetPixel(x * a.Width / 800, y * a.Height / 600);
                    if (c.G > 200 && c.R < 60 && c.B < 60)
                        green++;
                    else if (c.B > 150 && c.R < 100)
                        other++;
                }
            s.Check(green > 500 && other < green / 10, $"link drawn in the role color ({green} px green, {other} px bluish)");
        }

        // A new text keeps the role styles.
        cmd.Clear();
        cmd.SetString(Doc, Protocol.PropertyId.Text, "<h1>NewHead</h1><p><b>NewBold</b> <blockquote>NewQuote</blockquote></p>");
        Apply("new text");
        Expect("H1 after a new text", "NewHead", ("color", "#ff0000aa"), ("pixelSize", "50"), ("axes", "opsz:40"));
        Expect("Strong after a new text", "NewBold", ("color", "#ffff0000"), ("axes", "wdth:75"));
        Expect("Quote after a new text", "NewQuote", ("axes", "slnt:-10"));

        // Only the axes change: laid over again (no new parse needed), the other fields stay.
        cmd.Clear();
        cmd.BeginTextStyles(Doc, 0);
        cmd.TextStyleAxes(R.Strong, F.VariableAxes, [new FontAxis("wdth", 110)]);
        cmd.EndTextStyles();
        Apply("strong axes 110");
        Expect("Strong axes changed", "NewBold", ("color", "#ffff0000"), ("axes", "wdth:110"));

        // Autofit scales the size of a role like an explicit size.
        cmd.Clear();
        cmd.SetPlace(Doc, 10, 10, 120, 60);
        cmd.SetI32(Doc, Protocol.PropertyId.FontSizeMode, 3);
        Apply("autofit");
        var fitted = Int("NewHead", "pixelSize");
        s.Check(fitted > 0 && fitted < 50, $"Autofit shrinks the H1 role size ({fitted} < 50)");
        cmd.Clear();
        cmd.SetPlace(Doc, 10, 10, 500, 580);
        cmd.SetI32(Doc, Protocol.PropertyId.FontSizeMode, 0);
        Apply("autofit off");
        Expect("Fixed again: role size back", "NewHead", ("pixelSize", "50"));

        // Unsetting the role fields restores Qt's look of the tags.
        cmd.Clear();
        cmd.BeginTextStyles(Doc, 0);
        cmd.TextStyleUnset(R.H1, F.Color);
        cmd.TextStyleUnset(R.H1, F.FontSize);
        cmd.TextStyleUnset(R.H1, F.VariableAxes);
        cmd.TextStyleUnset(R.Strong, F.Color);
        cmd.TextStyleUnset(R.Strong, F.Weight);
        cmd.TextStyleUnset(R.Strong, F.VariableAxes);
        cmd.EndTextStyles();
        Apply("roles unset");
        Expect("H1 unset", "NewHead", ("color", "none"), ("pixelSize", headA.ToString(CultureInfo.InvariantCulture)), ("axes", ""));
        Expect("Strong unset", "NewBold", ("color", "none"), ("weight", "700"), ("axes", ""));
        Expect("Quote still set", "NewQuote", ("axes", "slnt:-10"));

        Native.vlqt_scene_destroy(w);
    }

    private static void RunNode(Scenario s)
    {
        var w = NativeCalls.CreateWindow(800, 600, "VL.Qt rich text roles node test");
        s.Check(w != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(w);
        var cmd = new CommandWriter();
        var rec = new Reconciler(cmd, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        var log = new NodeLog();
        using var node = new TextNode(log.Errors);
        using var sheetNode = new TextStyleSheetNode(null!);

        void Frame(TextStyleSheet? sheet, TextFormat format, string what)
        {
            cmd.Clear();
            cmd.ClearColor(0x20 / 255f, 0x20 / 255f, 0x20 / 255f, 1);
            var element = node.UpdateText(size: new Vector2(5, 5), text: "<h1>HeadA</h1><p><b>BoldA</b></p>", fontSize: 0.16f,
                format: format, textStyleSheet: sheet).Element;
            rec.Update(element, SpaceMapping.Default);
            var rc = Native.Apply(w, cmd.EndFrame());
            s.Check(rc == 0, $"{what} ({rc}) {(rc != 0 ? Native.LastError() : "")}");
            s.Pump(2);
        }
        string Get(string find, string key) => Format(w, 1, find).GetValueOrDefault(key) ?? "?";

        var sheet = sheetNode.Update(new TextStyle { Weight = 900, Color = new Color4(1, 0, 0, 1) }, null,
            new TextStyle { Color = new Color4(0, 0, 0xaa / 255f, 1), FontSize = 0.4f }, null, null, null, null, null, null, null, null, null);
        Frame(sheet, TextFormat.Html, "html with a sheet");
        s.Check(Get("BoldA", "color") == "#ffff0000" && Get("BoldA", "weight") == "900", $"Strong from the sheet ({Get("BoldA", "color")}, {Get("BoldA", "weight")})");
        s.Check(Get("HeadA", "color") == "#ff0000aa" && Get("HeadA", "pixelSize") == "40", $"H1 from the sheet ({Get("HeadA", "color")}, {Get("HeadA", "pixelSize")})");

        // A role unset in the next sheet goes back to Qt's look.
        Frame(sheetNode.Update(null, null, new TextStyle { Color = new Color4(0, 0, 0xaa / 255f, 1), FontSize = 0.4f }, null, null, null, null, null, null, null, null, null),
            TextFormat.Html, "Strong unset");
        s.Check(Get("BoldA", "color") == "none" && Get("BoldA", "weight") == "700", $"Strong unset keeps Qt's look ({Get("BoldA", "color")}, {Get("BoldA", "weight")})");

        // Plain text ignores the sheet, and after a switch back to Html the element gets the sheet again.
        Frame(sheet, TextFormat.PlainText, "plain text");
        Frame(sheet, TextFormat.Html, "html again");
        s.Check(Get("BoldA", "color") == "#ffff0000", $"sheet sent again to the new element ({Get("BoldA", "color")})");
        s.Check(log.Shown is null, $"no node error ({log.Shown})");

        Native.vlqt_scene_destroy(w);
    }
}
