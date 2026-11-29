using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Qt;
using VL.Qt.Elements;
using VL.Qt.Interop;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Wire;
using F = VL.Qt.Wire.Protocol.TextStyleField;

// RICH_TEXT built from runs (SET_RICH_TEXT, package 06) through RichTextWriter: paragraphs, spans with style, role and link,
// line breaks, read back as the format at a word (vlqt_test_rich_text_format) and the run counters of vlqt_test_text_font.
// An unchanged chain sends nothing; animating the weight of one style sets the ranges of its one slot again (no rebuild);
// roles restyle their ranges; Autofit fits styled runs. RichTextChainPerf measures the frame work of animated spans against
// the verdict of package 01 (docs/research/rich-text-axes.md). Grab: <OutDir>/06_rich_text_chain.png.
[TestFixture, NonParallelizable]
public static class RichTextChainTest
{
    private const uint Doc = 1;

    /// <summary>A Rich Text element built from runs.</summary>
    [Test, Category("richtext")]
    public static void RichTextChain() => Scenario.Run(Run);

    /// <summary>Frame work of animated span weights (reported, loosely bounded).</summary>
    [Test, Category("richtext")]
    public static void RichTextChainPerf() => Scenario.Run(RunPerf);

    /// <summary>A Rich Text built by Span and Paragraph nodes through the Text node and the Reconciler.</summary>
    [Test, Category("richtext")]
    public static void RichTextNodePath() => Scenario.Run(RunNodePath);

    private delegate Native.Result Reader(byte[]? buffer, int cap, out int written, out int required);

    private static Dictionary<string, string> Lines(Reader read)
    {
        read(null, 0, out _, out var required);
        var buffer = new byte[Math.Max(required, 1)];
        var result = new Dictionary<string, string>();
        if (read(buffer, buffer.Length, out var written, out _) != Native.Result.Ok)
            return result;
        foreach (var line in Encoding.UTF8.GetString(buffer, 0, Math.Max(written - 1, 0)).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = line.IndexOf('=');
            result[line.Substring(0, eq)] = line.Substring(eq + 1);
        }
        return result;
    }

    private static Dictionary<string, string> Format(SceneHandle w, uint id, string find)
        => Lines((byte[]? b, int cap, out int written, out int required) => NativeTest.vlqt_test_rich_text_format(w, id, find, b, cap, out written, out required));

    private static Dictionary<string, string> Font(SceneHandle w, uint id)
        => Lines((byte[]? b, int cap, out int written, out int required) => NativeTest.vlqt_test_text_font(w, id, b, cap, out written, out required));

    private static long Counter(SceneHandle w, uint id, string key)
        => long.TryParse(Font(w, id).GetValueOrDefault(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : -1;

    private static TextStyle Wght(float value) => new() { VariableAxes = Spread.Create(new FontAxis("wght", value)) };

    private static void Run(Scenario s)
    {
        var w = NativeCalls.CreateWindow(800, 600, "VL.Qt rich text chain test");
        s.Check(w != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(w);
        var cmd = new CommandWriter();
        var map = SpaceMapping.Default;
        void Apply(string what)
        {
            var rc = Native.Apply(w, cmd.EndFrame());
            s.Check(rc == 0, $"{what} ({rc}) {(rc != 0 ? Native.LastError() : "")}");
        }
        void Expect(string what, string find, params (string Key, string Value)[] expected)
        {
            var f = Format(w, Doc, find);
            var wrong = new List<string>();
            foreach (var (key, value) in expected)
                if (f.GetValueOrDefault(key) != value)
                    wrong.Add($"{key}={f.GetValueOrDefault(key) ?? "?"} (want {value})");
            s.Check(wrong.Count == 0, $"{what}: {find} {(wrong.Count == 0 ? "ok" : string.Join(", ", wrong))}");
        }
        double Natural(uint id) => double.TryParse(Font(w, id).GetValueOrDefault("naturalWidth"), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : -1;
        // The natural width with wrapping (per block) is the one Qt's layout gives without wrapping.
        void CheckNaturalWidth(uint id, string what)
        {
            var wrapped = Natural(id);
            cmd.Clear();
            cmd.SetI32(id, Protocol.PropertyId.WrapMode, 0);
            Apply($"{what}: no wrap");
            var unwrapped = Natural(id);
            s.Check(wrapped > 0 && Math.Abs(wrapped - unwrapped) < 0.1, $"{what}: natural width per block {wrapped:F2}, without wrapping {unwrapped:F2}");
            cmd.Clear();
            cmd.SetI32(id, Protocol.PropertyId.WrapMode, 1);
            Apply($"{what}: wrap again");
        }
        RichText? sent = null;
        // One apply as the Text node writes it: runs, then the span slots of the style table.
        void Send(RichText text)
        {
            RichTextWriter.Runs(cmd, Doc, sent, text);
            var styles = new TextStyleWriter(cmd, Doc);
            RichTextWriter.Slots(ref styles, sent, text, map, false);
            styles.End();
            sent = text;
        }

        var shared = Wght(400);
        var red = new TextStyle { Color = new Color4(1, 0, 0, 1), Italic = true };
        var block = new TextStyle { LineHeight = 2, Color = new Color4(0, 1, 0, 1) };
        RichText Build(TextStyle animated) => RichText.Empty
            .AddParagraph(null, TextRole.H1).AddSpan("TitleA", null, TextRole.None, null)
            .AddParagraph(null, TextRole.None).AddSpan("Plain ", null, TextRole.None, null).AddSpan("SharedA", animated, TextRole.None, null)
            .AddSpan(" ", null, TextRole.None, null).AddSpan("RedA", red, TextRole.None, null).AddLineBreak()
            .AddSpan("LinkA", null, TextRole.Link, "https://example.org").AddSpan(" ", null, TextRole.None, null)
            .AddSpan("StrongA", null, TextRole.Strong, null)
            .AddParagraph(block, TextRole.None).AddSpan("SharedB", animated, TextRole.None, null).AddSpan(" line\nnext", null, TextRole.None, null)
            .AddParagraph(null, TextRole.ListItem).AddSpan("ItemA", null, TextRole.None, null)
            .AddParagraph(null, TextRole.ListItem).AddSpan("ItemB", null, TextRole.None, null);

        cmd.Clear();
        cmd.ClearColor(0x20 / 255f, 0x20 / 255f, 0x20 / 255f, 1);
        cmd.Create(Doc, Protocol.ElementType.RichText);
        cmd.SetPlace(Doc, 10, 10, 600, 400);
        cmd.SetF32(Doc, Protocol.PropertyId.FontSize, 20);
        cmd.SetColor(Doc, Protocol.PropertyId.Color, 1, 1, 1, 1);
        cmd.SetI32(Doc, Protocol.PropertyId.WrapMode, 1);
        cmd.Reparent(Doc, 0, 0);
        Send(Build(shared));
        Apply("chain scene");

        s.Check(Counter(w, Doc, "runs") == 18 && Counter(w, Doc, "runBuilds") == 1, $"one build of 18 runs ({Font(w, Doc).GetValueOrDefault("runs")} runs, {Counter(w, Doc, "runBuilds")} builds)");
        Expect("H1 paragraph", "TitleA", ("headingLevel", "1"), ("weight", "700"));
        s.Check(int.Parse(Format(w, Doc, "TitleA").GetValueOrDefault("pixelSize") ?? "0", CultureInfo.InvariantCulture) > 20, "H1 larger than the default size");
        Expect("span style (axes)", "SharedA", ("axes", "wght:400"), ("headingLevel", "0"));
        Expect("span style (color, italic)", "RedA", ("color", "#ffff0000"), ("italic", "1"));
        Expect("link role and href", "LinkA", ("href", "https://example.org"), ("underline", "1"));
        Expect("strong role", "StrongA", ("weight", "700"));
        Expect("plain span", "Plain", ("weight", "400"), ("color", "none"), ("axes", ""));
        Expect("paragraph style: color under the span, line height on the block", "SharedB", ("axes", "wght:400"), ("color", "#ff00ff00"), ("lineHeight", "200"));
        Expect("new line in a span is a line break in the block", "next", ("lineHeight", "200"), ("color", "#ff00ff00"));
        Expect("list items", "ItemB", ("listItem", "1"));
        var lineBreaks = Format(w, Doc, char.ConvertFromUtf32(0x2028));
        s.Check(lineBreaks.Count > 0, "line break run is U+2028");

        // Unchanged chain: rebuilt from the same inputs, nothing is written, nothing is set.
        var apps = Counter(w, Doc, "slotApplications");
        cmd.Clear();
        Send(Build(shared));
        s.Check(cmd.Count == 0, $"unchanged chain writes nothing ({cmd.Count} commands)");
        Apply("unchanged chain");
        s.Pump(1);
        s.Check(Counter(w, Doc, "slotApplications") == apps && Counter(w, Doc, "runBuilds") == 1, "unchanged chain sets nothing");

        // Animating the shared style: one slot, its two ranges, no rebuild.
        var ranges = Counter(w, Doc, "rangeApplications");
        var measures = Counter(w, Doc, "blockMeasures");
        cmd.Clear();
        Send(Build(Wght(600)));
        s.Check(cmd.Count == 1, $"animated weight writes one command ({cmd.Count})");
        Apply("animated weight");
        s.Check(Counter(w, Doc, "slotApplications") == apps + 1 && Counter(w, Doc, "rangeApplications") == ranges + 2 && Counter(w, Doc, "runBuilds") == 1,
            $"one slot set again over its 2 ranges, no build (slots +{Counter(w, Doc, "slotApplications") - apps}, ranges +{Counter(w, Doc, "rangeApplications") - ranges})");
        Expect("animated weight", "SharedA", ("axes", "wght:600"));
        Expect("animated weight, second range", "SharedB", ("axes", "wght:600"), ("color", "#ff00ff00"));
        Expect("other spans keep their format", "RedA", ("color", "#ffff0000"), ("axes", ""));
        s.Check(Counter(w, Doc, "blockMeasures") == measures + 2,
            $"natural width: only the 2 blocks of the slot measured again ({Counter(w, Doc, "blockMeasures") - measures})");
        CheckNaturalWidth(Doc, "after the animated weight");

        // Margins, indents and line breaks of the per-block natural width against Qt's layout without wrapping.
        cmd.Clear();
        cmd.Create(3, Protocol.ElementType.RichText);
        cmd.SetPlace(3, 10, 420, 200, 100);
        cmd.SetF32(3, Protocol.PropertyId.FontSize, 20);
        cmd.SetI32(3, Protocol.PropertyId.WrapMode, 1);
        cmd.Reparent(3, 0, 1);
        cmd.SetRichText(3, RichText.Empty
            .AddParagraph(null, TextRole.Quote).AddSpan("A quoted paragraph that is wider than the item", null, TextRole.None, null)
            .AddParagraph(null, TextRole.ListItem).AddSpan("A list item that is also wider than the item, a bit", null, TextRole.None, null)
            .AddLineBreak().AddSpan("short", null, TextRole.None, null)
            .AddParagraph(null, TextRole.Code).AddSpan("code\tblock", null, TextRole.None, null)
            .AddParagraph(null, TextRole.H2).AddSpan("Heading", null, TextRole.Emphasis, null));
        Apply("margins and indents");
        s.Check(Natural(3) > 200, $"natural width wider than the wrapped item ({Natural(3):F1})");
        CheckNaturalWidth(3, "margins and indents");
        cmd.Clear();
        cmd.Destroy(3);
        Apply("margins and indents gone");

        // A role style restyles the ranges of its role.
        apps = Counter(w, Doc, "slotApplications");
        cmd.Clear();
        cmd.BeginTextStyles(Doc, 0);
        cmd.TextStyleColor(Protocol.TextRole.Strong, F.Color, 0, 0, 1, 1);
        cmd.TextStyleAxes(Protocol.TextRole.Strong, F.VariableAxes, [new FontAxis("wdth", 80)]);
        cmd.EndTextStyles();
        Apply("strong role style");
        Expect("strong role style", "StrongA", ("color", "#ff0000ff"), ("weight", "700"), ("axes", "wdth:80"));
        s.Check(Counter(w, Doc, "slotApplications") == apps + 1 && Counter(w, Doc, "runBuilds") == 1, "role style: its ranges set again, no build");

        // Style pin (slot 0) under the spans: a span style wins, an unstyled span takes it.
        cmd.Clear();
        cmd.BeginTextStyles(Doc, 0);
        cmd.TextStyleI32(0, F.Weight, 300);
        cmd.EndTextStyles();
        Apply("Style pin");
        // The format of a plain span sets no weight: it shows the default font, which carries the Style pin.
        s.Check(Font(w, Doc).GetValueOrDefault("weight") == "300",$"Style pin in the default font ({Font(w, Doc).GetValueOrDefault("weight")})");
        Expect("strong role over the Style pin", "StrongA", ("weight", "700"));

        s.Pump(2);
        using (var a = s.Grab(w, "06_rich_text_chain.png"))
        {
            int redPixels = 0;
            for (var y = 10; y < 410; y++)
                for (var x = 10; x < 610; x++)
                {
                    var c = a.GetPixel(x * a.Width / 800, y * a.Height / 600);
                    if (c.R > 180 && c.G < 80 && c.B < 80)
                        redPixels++;
                }
            s.Check(redPixels > 30, $"red span drawn ({redPixels} px)");
        }

        // Autofit over styled runs: the fitted document fits the box.
        cmd.Clear();
        cmd.SetPlace(Doc, 10, 10, 300, 80);
        cmd.SetI32(Doc, Protocol.PropertyId.FontSizeMode, 3);
        Apply("autofit");
        var font = Font(w, Doc);
        var scale = double.Parse(font.GetValueOrDefault("fontScale") ?? "1", CultureInfo.InvariantCulture);
        var height = double.Parse(font.GetValueOrDefault("documentHeight") ?? "1000", CultureInfo.InvariantCulture);
        s.Check(scale < 1 && height <= 81, $"autofit fits the runs (scale {scale:F2}, height {height:F1})");

        // Back to a text: the runs are gone.
        cmd.Clear();
        cmd.SetString(Doc, Protocol.PropertyId.Text, "<b>BackToHtml</b>");
        Apply("text after runs");
        s.Check(Format(w, Doc, "BackToHtml").Count > 0 && Format(w, Doc, "SharedA").Count == 0, "a text replaces the runs");

        // Malformed and misplaced commands are refused.
        cmd.Clear();
        cmd.Create(2, Protocol.ElementType.Text);
        Apply("plain text element");
        cmd.Clear();
        cmd.SetRichText(2, RichText.Empty.AddSpan("x", null, TextRole.None, null));
        s.Check(Native.Apply(w, cmd.EndFrame()) != 0, "SET_RICH_TEXT on a Text element is refused");

        Native.vlqt_scene_destroy(w);
    }

    private static void RunNodePath(Scenario s)
    {
        var w = NativeCalls.CreateWindow(800, 600, "VL.Qt rich text node path test");
        s.Check(w != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(w);
        var cmd = new CommandWriter();
        var rec = new Reconciler(cmd, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        using var text = new TextNode(new NodeLog().Errors);
        using var title = new ParagraphNode(null!);
        using var plain = new SpanNode(null!);
        using var axis = new SpanNode(null!);
        using var strong = new SpanNode(null!);

        // One renderer frame, as Renderer does it. Returns the number of commands written.
        int Frame(Element element, string what)
        {
            cmd.Clear();
            rec.Update(element, SpaceMapping.Default);
            var written = cmd.Count;
            if (cmd.Length > 0)
            {
                var rc = Native.Apply(w, cmd.EndFrame());
                s.Check(rc == 0, $"{what} ({rc}) {(rc != 0 ? Native.LastError() : "")}");
            }
            s.Pump(2);
            return written;
        }
        Element Scene(TextStyle animated, string? html = null)
        {
            var chain = title.Update(null, null, TextRole.H1);
            chain = plain.Update(chain, "TitleN ", null, TextRole.None, null!);
            chain = axis.Update(chain, "AxisN", animated, TextRole.None, null!);
            chain = strong.Update(chain, " StrongN", null, TextRole.Strong, null!);
            return text.UpdateText(size: new Vector2(6, 4), text: html ?? "ignored", fontSize: 0.2f, wrap: TextWrap.WordWrap,
                format: html is null ? TextFormat.PlainText : TextFormat.Html, richText: html is null ? chain : null).Element;
        }
        string? Axes(string find) => Format(w, Doc, find).GetValueOrDefault("axes");

        var shared = Wght(400);
        var first = Frame(Scene(shared), "chain scene");
        s.Check(first > 0 && Counter(w, Doc, "runs") == 4 && Counter(w, Doc, "runBuilds") == 1, $"the chain builds one document of 4 runs ({Font(w, Doc).GetValueOrDefault("runs")} runs)");
        s.Check(Format(w, Doc, "TitleN").GetValueOrDefault("headingLevel") == "1" && Axes("AxisN") == "wght:400", $"H1 paragraph and span axis ({Axes("AxisN")})");
        s.Check(Format(w, Doc, "StrongN").GetValueOrDefault("weight") == "700", "strong role");

        s.Check(Frame(Scene(shared), "same chain") == 0, "an unchanged chain writes nothing");

        var apps = Counter(w, Doc, "slotApplications");
        var animated = Frame(Scene(Wght(650)), "animated axis");
        s.Check(animated == 1 && Counter(w, Doc, "runBuilds") == 1 && Counter(w, Doc, "slotApplications") == apps + 1 && Axes("AxisN") == "wght:650",
            $"one style command, no rebuild ({animated} commands, builds {Counter(w, Doc, "runBuilds")}, axis {Axes("AxisN")})");

        // The animated span axis reaches the drawn glyphs, not only the format: a heavier wght draws more ink. Plain Text with the
        // same style is the reference that the measure sees the axis; the chain is that of the help patch (a span of an H1
        // paragraph, a line break, a link span, a style sheet, LFO values). The font is the Roboto Flex of the help patches, loaded
        // from its file as LoadFont does, so the check runs on every system.
        var flexFile = ImageCompare.FindUp("help", "Qt", "fonts", "RobotoFlex-VF.ttf");
        s.Check(flexFile != null, "help font help/Qt/fonts/RobotoFlex-VF.ttf found");
        if (flexFile != null && Native.FontAdd(flexFile, out var flexHandle, out var flexFamilies) == Native.Result.Ok)
        {
            var flex = flexFamilies.Split('\n')[0];
            int Ink(string what)
            {
                s.Pump(2);
                using var g = s.Grab(w, $"06_rich_text_axis_{what}.png");
                var ink = 0;
                for (var y = 0; y < g.Height; y++)
                    for (var x = 0; x < g.Width; x++)
                        if (g.GetPixel(x, y).G > 128)
                            ink++;
                return ink;
            }
            using var plainText = new TextNode(new NodeLog().Errors);
            int Plain(float wght, string what)
            {
                Frame(plainText.UpdateText(size: new Vector2(7, 4), text: "WWWWWWWW", fontFamily: flex, fontSize: 0.24f, style: Wght(wght)).Element,
                    "variable axis plain text");
                return Ink(what);
            }
            using var p1 = new ParagraphNode(null!);
            using var sIn = new SpanNode(null!);
            using var sMotion = new SpanNode(null!);
            using var p2 = new ParagraphNode(null!);
            using var sPlain = new SpanNode(null!);
            using var br = new LineBreakNode(null!);
            using var sLink = new SpanNode(null!);
            var sheet = new TextStyleSheet { Link = new TextStyle { Color = new Color4(0.15f, 0.78f, 1, 1) } };
            int Chain(float wght, string what)
            {
                var c = sIn.Update(p1.Update(null, null, TextRole.H1), "Text in ", null, TextRole.None, null!);
                c = sMotion.Update(c, "WWWWWWWW", Wght(wght), TextRole.None, null!);
                c = sPlain.Update(p2.Update(c, null, TextRole.None), "Plain text, then a", null, TextRole.None, null!);
                c = sLink.Update(br.Update(c), "link to vvvv.org", null, TextRole.None, "https://vvvv.org");
                Frame(text.UpdateText(size: new Vector2(7, 4), text: "ignored", fontFamily: flex, fontSize: 0.24f, wrap: TextWrap.WordWrap,
                    textStyleSheet: sheet, richText: c).Element, "variable axis span");
                return Ink(what);
            }
            var plainLight = Plain(300, "plain300");
            var plainHeavy = Plain(700, "plain700");
            s.Check(plainHeavy > plainLight * 1.2, $"plain Text: wght 700 draws more ink than 300 ({plainLight} / {plainHeavy} px)");
            var light = Chain(300.37f, "span300");
            var heavy = Chain(699.81f, "span700");
            var back = Chain(300.37f, "span300again");
            s.Check(heavy > light * 1.1 && Math.Abs(back - light) <= light / 50,
                $"animated span wght changes the drawn glyphs (wght 300: {light}, 700: {heavy}, 300 again: {back} px)");
            s.Check(Native.vlqt_font_release(flexHandle) == Native.Result.Ok, "release Roboto Flex");
        }
        else
        {
            s.Check(false, $"Roboto Flex registers from the file ({Native.LastError()})");
        }

        Frame(Scene(Wght(650), html: "<b>BackN</b>"), "chain to Html");
        s.Check(Format(w, Doc, "BackN").Count > 0 && Format(w, Doc, "AxisN").Count == 0, "Html replaces the runs, same element");

        Native.vlqt_scene_destroy(w);
    }

    private static void RunPerf(Scenario s)
    {
        var w = NativeCalls.CreateWindow(1280, 720, "VL.Qt rich text chain perf");
        s.Check(w != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(w);
        var cmd = new CommandWriter();
        var map = SpaceMapping.Default;

        // Each case: words of 5 glyphs + space in spans, `animated` of them share one style whose wght moves every frame
        // (step 5 over 100..900, the default quantization), the rest unstyled. Median and p95 of apply + Qt work per frame.
        (double Median, double P95, double Floor) Measure(int words, int animated, bool wrap)
        {
            RichText Build(TextStyle style)
            {
                var t = RichText.Empty;
                for (var i = 0; i < words; i++)
                {
                    if (i > 0 && i % 100 == 0)
                        t = t.AddParagraph(null, TextRole.None);
                    t = t.AddSpan("words ", i < animated ? style : null, TextRole.None, null);
                }
                return t;
            }
            cmd.Clear();
            cmd.Create(Doc, Protocol.ElementType.RichText);
            cmd.SetPlace(Doc, 0, 0, 1280, 720);
            cmd.SetF32(Doc, Protocol.PropertyId.FontSize, 16);
            cmd.SetString(Doc, Protocol.PropertyId.FontFamily, OperatingSystem.IsWindows() ? "Bahnschrift" : "");
            cmd.SetColor(Doc, Protocol.PropertyId.Color, 1, 1, 1, 1);
            if (wrap)
                cmd.SetI32(Doc, Protocol.PropertyId.WrapMode, 1);
            cmd.Reparent(Doc, 0, 0);
            RichText sent = Build(Wght(100));
            RichTextWriter.Runs(cmd, Doc, null, sent);
            var st = new TextStyleWriter(cmd, Doc);
            RichTextWriter.Slots(ref st, null, sent, map, false);
            st.End();
            Native.Apply(w, cmd.EndFrame());
            s.Pump(5);

            double Frame(Action change)
            {
                var sw = Stopwatch.StartNew();
                cmd.Clear();
                change();
                Native.Apply(w, cmd.EndFrame());
                var apply = sw.Elapsed.TotalMilliseconds;
                s.Pump(1);
                Native.vlqt_scene_get_perf_sample(w, out var sample);
                return apply + sample.pump - sample.vsync;
            }
            var floor = new List<double>();
            for (var i = 0; i < 60; i++)
                floor.Add(Frame(() => { }));
            var times = new List<double>();
            for (var i = 0; i < 160; i++)
            {
                var text = Build(Wght(100 + 5 * (i % 160)));
                times.Add(Frame(() =>
                {
                    RichTextWriter.Runs(cmd, Doc, sent, text);
                    var styles = new TextStyleWriter(cmd, Doc);
                    RichTextWriter.Slots(ref styles, sent, text, map, false);
                    styles.End();
                }));
                sent = text;
            }
            cmd.Clear();
            cmd.Destroy(Doc);
            Native.Apply(w, cmd.EndFrame());
            s.Pump(2);
            times.Sort();
            floor.Sort();
            return (times[times.Count / 2], times[times.Count * 95 / 100], floor[floor.Count / 2]);
        }

        // Glyphs per case = 5 per word (the space draws no glyph).
        foreach (var (words, animated, wrap) in new[] { (100, 100, false), (600, 600, false), (600, 600, true), (1200, 1200, false), (2600, 130, true), (2600, 130, false) })
        {
            var (median, p95, floor) = Measure(words, animated, wrap);
            s.Info($"perf: {words * 5} glyphs, {animated * 5} animated, {(wrap ? "WordWrap" : "NoWrap")}: frame work median {median:F1} ms, p95 {p95:F1} ms (unchanged frame {floor:F1} ms)");
            // Loose bound only (background load on the test machines): the verdict is read from the reported numbers.
            s.Check(median < 200, $"perf {words * 5}/{animated * 5} glyphs below 200 ms ({median:F1} ms)");
        }
        Native.vlqt_scene_destroy(w);
    }
}
