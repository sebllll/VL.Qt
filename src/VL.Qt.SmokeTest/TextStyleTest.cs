using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using VL.Qt;
using VL.Qt.Elements;
using VL.Qt.Interop;
using VL.Qt.Wire;
using F = VL.Qt.Wire.Protocol.TextStyleField;

// SET_TEXT_STYLES on a Text (slot 0 = the Style pin): the font fields, variable axes and OpenType features reach the QFont of
// the QQuickText, an unset field shows the pin value again, and a later SET of a pin does not undo a set field. Read back with
// vlqt_test_text_font (QFont::variableAxisTags / featureTags, family, size, weight, ...), no pixels involved.
[TestFixture, NonParallelizable]
public static class TextStyleTest
{
    private const uint Line = 1;

    /// <summary>Text styles.</summary>
    [Test, Category("textstyle")]
    public static void TextStyle() => Scenario.Run(Run);

    // The font of the Text as the dictionary of the key=value lines.
    private static Dictionary<string, string> Font(SceneHandle w, uint id)
    {
        var rc = NativeTest.vlqt_test_text_font(w, id, null, 0, out _, out var required);
        var buffer = new byte[Math.Max(required, 1)];
        rc = NativeTest.vlqt_test_text_font(w, id, buffer, buffer.Length, out var written, out _);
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
        var w = NativeCalls.CreateWindow(800, 600, "VL.Qt text style test");
        s.Check(w != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(w);
        var cmd = new CommandWriter();
        void Apply(string what)
        {
            var r = Native.Apply(w, cmd.EndFrame());
            s.Check(r == 0, $"{what} ({r}) {(r != 0 ? Native.LastError() : "")}");
        }
        void Expect(string what, params (string Key, string Value)[] expected)
        {
            var font = Font(w, Line);
            foreach (var (key, value) in expected)
            {
                var actual = font.TryGetValue(key, out var a) ? a : "<missing>";
                s.Check(actual == value, $"{what}: {key} = {value} (is {actual})");
            }
        }
        void Pins(float size, int weight)
        {
            cmd.Clear();
            cmd.SetF32(Line, Protocol.PropertyId.FontSize, size);
            cmd.SetI32(Line, Protocol.PropertyId.FontWeight, weight);
            Apply($"pins size {size} weight {weight}");
        }

        cmd.Clear();
        cmd.Create(Line, Protocol.ElementType.Text);
        cmd.SetPlace(Line, 20, 40, 760, 100);
        cmd.SetString(Line, Protocol.PropertyId.Text, "Style");
        cmd.SetF32(Line, Protocol.PropertyId.FontSize, 30);
        cmd.SetI32(Line, Protocol.PropertyId.FontWeight, 400);
        cmd.SetColor(Line, Protocol.PropertyId.Color, 1, 1, 1, 1);
        cmd.SetF32(Line, Protocol.PropertyId.LineHeight, 1.5f);
        cmd.SetF32(Line, Protocol.PropertyId.LetterSpacing, 2);
        cmd.Reparent(Line, 0, 0);
        Apply("text with pins");
        Expect("pins", ("pixelSize", "30"), ("weight", "400"), ("axes", ""), ("features", ""), ("underline", "0"),
            ("strikeout", "0"), ("lineHeight", "1.5"), ("letterSpacing", "2"), ("color", "#ffffffff"));

        // Set: every field, axes and features. Set fields win over the pins, the rest stays.
        cmd.Clear();
        cmd.BeginTextStyles(Line, 0);
        cmd.TextStyleF32(0, F.FontSize, 40);
        cmd.TextStyleI32(0, F.Weight, 700);
        cmd.TextStyleBool(0, F.Italic, true);
        cmd.TextStyleColor(0, F.Color, 1, 0, 0, 1);
        cmd.TextStyleF32(0, F.LineHeight, 2);
        cmd.TextStyleF32(0, F.LetterSpacing, 5);
        cmd.TextStyleBool(0, F.Underline, true);
        cmd.TextStyleBool(0, F.Strikeout, true);
        cmd.TextStyleAxes(0, F.VariableAxes, new[] { new FontAxis("wght", 650), new FontAxis("wdth", 80) });
        cmd.TextStyleFeatures(0, F.Features, new[] { new FontFeature("smcp", 1), new FontFeature("liga", 0) });
        cmd.EndTextStyles();
        Apply("style: all fields");
        Expect("style set", ("pixelSize", "40"), ("weight", "700"), ("italic", "1"), ("color", "#ffff0000"), ("lineHeight", "2"),
            ("letterSpacing", "5"), ("underline", "1"), ("strikeout", "1"),
            ("axes", "wdth:80,wght:650"), ("features", "liga:0,smcp:1"));

        // Cascade: a pin SET does not override a set Style field, but is remembered.
        Pins(50, 300);
        Expect("pin SET under a set style", ("pixelSize", "40"), ("weight", "700"));
        cmd.Clear();
        cmd.SetColor(Line, Protocol.PropertyId.Color, 0, 0, 1, 1);
        cmd.SetF32(Line, Protocol.PropertyId.LineHeight, 3);
        Apply("pin color / line height under a set style");
        Expect("color / line height pins", ("color", "#ffff0000"), ("lineHeight", "2"));

        // One axis value changed: the other axes and the rest of the style stay.
        cmd.Clear();
        cmd.BeginTextStyles(Line, 0);
        cmd.TextStyleAxes(0, F.VariableAxes, new[] { new FontAxis("wght", 320), new FontAxis("wdth", 80) });
        cmd.EndTextStyles();
        Apply("style: axis value");
        Expect("axis changed", ("axes", "wdth:80,wght:320"), ("features", "liga:0,smcp:1"), ("pixelSize", "40"), ("weight", "700"));

        // Unset: the pin value shows again (the one set while the style was on top).
        cmd.Clear();
        cmd.BeginTextStyles(Line, 0);
        cmd.TextStyleUnset(0, F.FontSize);
        cmd.TextStyleUnset(0, F.Weight);
        cmd.TextStyleUnset(0, F.Color);
        cmd.TextStyleUnset(0, F.LineHeight);
        cmd.EndTextStyles();
        Apply("style: unset pinned fields");
        Expect("unset pinned", ("pixelSize", "50"), ("weight", "300"), ("color", "#ff0000ff"), ("lineHeight", "3"),
            ("italic", "1"), ("letterSpacing", "5"), ("underline", "1"), ("axes", "wdth:80,wght:320"), ("features", "liga:0,smcp:1"));

        cmd.Clear();
        cmd.BeginTextStyles(Line, 0);
        cmd.TextStyleUnset(0, F.VariableAxes);
        cmd.TextStyleUnset(0, F.Features);
        cmd.TextStyleUnset(0, F.Underline);
        cmd.TextStyleUnset(0, F.Strikeout);
        cmd.TextStyleUnset(0, F.Italic);
        cmd.TextStyleUnset(0, F.LetterSpacing);
        cmd.EndTextStyles();
        Apply("style: unset the rest");
        Expect("unset rest", ("axes", ""), ("features", ""), ("underline", "0"), ("strikeout", "0"), ("italic", "0"),
            ("letterSpacing", "2"));

        // Values out of range are clamped; an empty family is the default family; CLEAR unsets every field.
        cmd.Clear();
        cmd.BeginTextStyles(Line, 0);
        cmd.TextStyleF32(0, F.FontSize, -5);
        cmd.TextStyleI32(0, F.Weight, 5000);
        cmd.TextStyleString(0, F.FontFamily, "");
        cmd.TextStyleAxes(0, F.VariableAxes, new[] { new FontAxis("wght", 900) });
        cmd.EndTextStyles();
        Apply("style: out of range");
        Expect("clamped", ("pixelSize", "1"), ("weight", "1000"), ("axes", "wght:900"));

        cmd.Clear();
        cmd.BeginTextStyles(Line, Protocol.TextStyleSet.Clear);
        cmd.TextStyleBool(0, F.Underline, true);
        cmd.EndTextStyles();
        Apply("style: clear with one field");
        Expect("clear", ("pixelSize", "50"), ("weight", "300"), ("axes", ""), ("underline", "1"), ("color", "#ff0000ff"));

        // A slot other than 0 does not touch the element yet.
        cmd.Clear();
        cmd.BeginTextStyles(Line, 0);
        cmd.TextStyleF32(1, F.FontSize, 99);
        cmd.EndTextStyles();
        Apply("style: slot 1");
        Expect("slot 1", ("pixelSize", "50"));

        cmd.Clear();
        cmd.Destroy(Line);
        Apply("destroy text");
        Native.vlqt_scene_destroy(w);
        s.Pump(2);
    }
}
