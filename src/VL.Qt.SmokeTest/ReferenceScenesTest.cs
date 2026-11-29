using System;
using System.IO;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Qt;
using VL.Qt.Interop;
using VL.Qt.Styles;
using VL.Qt.Wire;

// Reference scenes the refactoring touches, compared with src/VL.Qt.SmokeTest/references/reference-*.png like the
// README pictures (ImageCompare: WARP, own process). Each scene is a 400 x 300 DIP window on ground 0x16, raw commands.
//   reference-layout     Column / Row with child alignment, spacing and padding, rounded rectangles
//   reference-shape      Shape: closed polygon with fill and miter stroke, dashed polyline, round-capped cubic with dash offset
//   reference-widgets    Button, CheckBox, Switch and Slider in the base style and in a style with changed colors
//   reference-image      one image in the four fill modes, smoothed, in wide frames
//   reference-group      Group (Item) with opacity, with clip, and both, children that overlap and stick out
//   reference-richtext   Html text (rich text element) with heading, bold, italic, underline, a colored word and a list
//   reference-richtext-roles   the same kind of Html with every role restyled: H1 (size, color), H2, Strong, Emphasis, Code, Link, Quote, ListItem
[TestFixture, NonParallelizable]
public static class ReferenceScenesTest
{
    /// <summary>Reference scenes against the references (WARP, own process).</summary>
    [Test, Category("reference-scenes"), Category("image-compare"), Category("own-process")]
    public static void ReferenceScenes() => Scenario.RunLocal(s => ImageCompare.Run(s, new[] { "reference-scenes" }));

    /// <summary>
    /// Writes the references of all compare scenarios (readme-images, readme-gallery, reference-scenes) on WARP. Run it on the
    /// x64 workstation only after a change that is meant to alter the pictures, commit the PNGs on their own and put the diff
    /// images of the failing compare into the pull request description.
    /// </summary>
    [Test, Explicit("writes src/VL.Qt.SmokeTest/references"), Category("update-refs")]
    public static void UpdateRefs() => Scenario.RunLocal(ImageCompare.UpdateAll);

    private const float Bg = 0x16 / 255f;
    private const uint Orange = 0xFF8C33, Cyan = 0x26C7FF, Pink = 0xFF5C9E, Green = 0x7CD66B, Panel = 0x1E2128;
    private const int Width = 400, Height = 300;

    private static (float r, float g, float b) C(uint rgb) => (((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

    private static StateValues<Color4> Colors(Color4 normal, Color4? disabled = null)
    {
        var v = default(StateValues<Color4>).With(StyleStates.Normal, normal);
        return disabled is { } d ? v.With(StyleStates.Disabled, d) : v;
    }

    internal static void Run(Scenario s)
    {
        var family = ImageCompare.LoadFont(s);
        var cmd = new CommandWriter();
        uint next = 1, order = 0;

        uint Rect(float x, float y, float w, float h, uint rgb, float radius = 0, uint parent = 0, float opacity = 1)
        {
            var id = next++;
            cmd.Create(id, Protocol.ElementType.Rectangle);
            cmd.SetPlace(id, x, y, w, h);
            var (r, g, b) = C(rgb);
            cmd.SetColor(id, Protocol.PropertyId.Color, r, g, b, 1);
            if (radius > 0) cmd.SetF32(id, Protocol.PropertyId.Radius, radius);
            if (opacity != 1) cmd.SetF32(id, Protocol.PropertyId.Opacity, opacity);
            cmd.Reparent(id, parent, order++);
            return id;
        }
        uint Container(ushort type, float x, float y, float w, float h, float spacing, float padding, int align, uint parent = 0)
        {
            var id = next++;
            cmd.Create(id, type);
            cmd.SetBool(id, Protocol.PropertyId.AutoSize, false);
            cmd.SetPlace(id, x, y, w, h);
            cmd.SetF32(id, Protocol.PropertyId.Spacing, spacing);
            cmd.SetF32(id, Protocol.PropertyId.Padding, padding);
            if (align != 0) cmd.SetI32(id, Protocol.PropertyId.ChildAlignment, align);
            cmd.Reparent(id, parent, order++);
            return id;
        }
        uint NewShape(float x, float y, uint rgbStroke, float strokeWidth)
        {
            var id = next++;
            cmd.Create(id, Protocol.ElementType.Shape);
            cmd.SetPlace(id, x, y, 0, 0);
            var (r, g, b) = C(rgbStroke);
            cmd.SetColor(id, Protocol.PropertyId.ShapeStrokeColor, r, g, b, 1);
            cmd.SetF32(id, Protocol.PropertyId.ShapeStrokeWidth, strokeWidth);
            cmd.Reparent(id, 0, order++);
            return id;
        }

        void Render(string name, Action build)
        {
            cmd.Clear();
            next = 1;
            order = 0;
            var w = NativeCalls.CreateCompareWindow(Width, Height, "VL.Qt reference scene");
            s.Check(w != SceneHandle.Null, $"reference-{name}: window_create");
            Native.vlqt_window_show(w);
            s.Pump(4);
            cmd.ClearColor(Bg, Bg, Bg, 1);
            build();
            var rc = Native.Apply(w, cmd.EndFrame());
            s.Check(rc == 0, $"reference-{name}: apply ({rc}) {(rc != 0 ? Native.LastError() : "")}");
            cmd.Clear();
            s.Pump(10);
            var grabPath = Path.Combine(s.OutDir, $"reference-{name}.png");
            using (var a = s.Grab(w, grabPath))
            {
                var ink = ImageCompare.Ink(a);
                s.Check(ink > 0.02, $"reference-{name}: picture not empty (ink {ink:P1}, {a.Width} x {a.Height})");
            }
            ImageCompare.Check(s, "reference-" + name, grabPath, Width);
            Native.vlqt_scene_destroy(w);
            s.Pump(1);
        }

        Render("layout", () =>
        {
            Rect(0, 0, 130, 300, Panel, 10);
            var col = Container(Protocol.ElementType.Column, 0, 0, 130, 300, 8, 12, 0x4);
            foreach (var (w, rgb) in new[] { (60f, Orange), (100f, Cyan), (40f, Pink), (80f, Green) })
                Rect(0, 0, w, 52, rgb, 8, col);
            Rect(140, 0, 260, 140, Panel, 10);
            var rowBottom = Container(Protocol.ElementType.Row, 140, 0, 260, 140, 10, 12, 0x40);
            foreach (var (h, rgb) in new[] { (40f, Orange), (90f, Cyan), (60f, Pink), (110f, Green) })
                Rect(0, 0, 40, h, rgb, 6, rowBottom);
            Rect(140, 150, 260, 150, Panel, 10);
            var outer = Container(Protocol.ElementType.Column, 140, 150, 260, 150, 6, 10, 0);
            var inner1 = Container(Protocol.ElementType.Row, 0, 0, 240, 60, 6, 0, 0, outer);
            foreach (var rgb in new[] { Orange, Cyan, Pink })
                Rect(0, 0, 70, 60, rgb, 30, inner1);
            var inner2 = Container(Protocol.ElementType.Row, 0, 0, 240, 60, 20, 0, 0, outer);
            foreach (var rgb in new[] { Green, Pink })
                Rect(0, 0, 100, 60, rgb, 4, inner2);
        });

        Render("shape", () =>
        {
            Rect(0, 0, 400, 300, Panel);
            // Closed polygon: fill, thick miter stroke.
            var poly = NewShape(30, 30, Orange, 12);
            cmd.SetF32Array(poly, Protocol.PropertyId.ShapePoints, [0, 0, 150, 20, 120, 110, 10, 90]);
            cmd.SetBool(poly, Protocol.PropertyId.ShapeClosed, true);
            cmd.SetColor(poly, Protocol.PropertyId.ShapeFill, 0.15f, 0.5f, 0.8f, 1);
            cmd.SetI32(poly, Protocol.PropertyId.ShapeJoin, 0);
            // Dashed polyline, 2 on / 1 off in stroke widths.
            var dash = NewShape(220, 40, Cyan, 8);
            cmd.SetF32Array(dash, Protocol.PropertyId.ShapePoints, [0, 0, 80, 60, 150, 0]);
            cmd.SetF32Array(dash, Protocol.PropertyId.ShapeDash, [2, 1]);
            // Cubic S-curve, round caps, dash with offset.
            var cubic = NewShape(30, 170, Green, 10);
            cmd.SetPath(cubic, Protocol.PropertyId.ShapePath, [Protocol.Verb.Move, Protocol.Verb.Cubic], [0, 100, 0, 0, 340, 100, 340, 0]);
            cmd.SetI32(cubic, Protocol.PropertyId.ShapeCap, 1);
            cmd.SetF32Array(cubic, Protocol.PropertyId.ShapeDash, [3, 2]);
            cmd.SetF32(cubic, Protocol.PropertyId.ShapeDashOffset, 1);
            // Solid stroke for the contrast.
            var line = NewShape(30, 280, Pink, 6);
            cmd.SetF32Array(line, Protocol.PropertyId.ShapePoints, [0, 0, 340, 0]);
        });

        // Base style and a style with changed colors; the font is the bundled one in both.
        var baseStyle = ImageCompare.WithFont(BaseStyle.Default, family);
        var b0 = BaseStyle.Default;
        var custom = ImageCompare.WithFont(b0 with
        {
            Frame = b0.Frame! with { Color = Colors(new Color4(0.85f, 0.4f, 0.1f, 1), new Color4(0.4f, 0.3f, 0.25f, 1)) },
            Track = b0.Track! with
            {
                Color = Colors(new Color4(0.25f, 0.25f, 0.3f, 1)),
                FillColor = Colors(new Color4(0.15f, 0.8f, 1, 1)),
            },
        }, family);
        Render("widgets", () =>
        {
            void Column(float ox, Style style)
            {
                Rect(ox, 0, 195, 300, Panel, 10);
                uint Add(ushort type, float x, float y, float w = 0, float h = 0)
                {
                    var id = next++;
                    cmd.Create(id, type);
                    StyleWriter.Write(cmd, id, style, null);
                    cmd.SetPlace(id, ox + x, y, w, h);
                    cmd.Reparent(id, 0, order++);
                    return id;
                }
                cmd.SetString(Add(Protocol.ElementType.Button, 15, 20), Protocol.PropertyId.Text, "Button");
                var b = Add(Protocol.ElementType.Button, 15, 70);
                cmd.SetString(b, Protocol.PropertyId.Text, "Off");
                cmd.SetBool(b, Protocol.PropertyId.Enabled, false);
                cmd.SetBool(Add(Protocol.ElementType.CheckBox, 120, 24), Protocol.PropertyId.Value, true);
                cmd.SetBool(Add(Protocol.ElementType.Switch, 120, 74), Protocol.PropertyId.Value, true);
                cmd.SetF32(Add(Protocol.ElementType.Slider, 15, 140, 165, 30), Protocol.PropertyId.Value, 0.65f);
                cmd.SetF32(Add(Protocol.ElementType.Slider, 15, 190, 165, 30), Protocol.PropertyId.Value, 0.2f);
            }
            Column(0, baseStyle);
            Column(205, custom);
        });

        var asset = ImageTest.FindAsset();
        s.Check(asset != null, "reference-image: stripes asset found");
        if (asset != null)
        {
            var stripes = ImageTest.Load(asset, s.Check, "stripes");
            Render("image", () =>
            {
                for (var i = 0; i < 4; i++)
                {
                    var y = i * 75;
                    Rect(0, y, 400, 70, Panel, 8);
                    var id = next++;
                    cmd.Create(id, Protocol.ElementType.Image);
                    cmd.SetPlace(id, 20, y + 8, 360, 54);
                    cmd.SetU64(id, Protocol.PropertyId.Image, stripes);
                    cmd.SetI32(id, Protocol.PropertyId.FillMode, i);
                    cmd.SetBool(id, Protocol.PropertyId.Smooth, true);
                    cmd.Reparent(id, 0, order++);
                }
            });
        }

        Render("group", () =>
        {
            // Three groups side by side; each holds an orange and a cyan rectangle that overlap and stick out of the 100 x 100 frame.
            void Group(float x, float opacity, bool clip)
            {
                Rect(x, 20, 120, 120, Panel, 10);
                var g = next++;
                cmd.Create(g, Protocol.ElementType.Group);
                cmd.SetPlace(g, x + 10, 30, 100, 100);
                if (opacity != 1) cmd.SetF32(g, Protocol.PropertyId.Opacity, opacity);
                if (clip) cmd.SetBool(g, Protocol.PropertyId.Clip, true);
                cmd.Reparent(g, 0, order++);
                var a = Rect(0, 0, 80, 80, Orange, 12, g);
                cmd.SetPlace(a, -20, 10, 80, 80);
                var b = Rect(0, 0, 80, 80, Cyan, 12, g);
                cmd.SetPlace(b, 40, 40, 80, 80);
            }
            Group(5, 0.5f, false);
            Group(140, 1, true);
            Group(275, 0.5f, true);
            // Below: the same overlap without a group, rectangles with their own opacity (the overlap shows through).
            Rect(5, 160, 120, 120, Panel, 10);
            Rect(15, 180, 80, 80, Orange, 12, 0, 0.5f);
            Rect(60, 200, 80, 80, Cyan, 12, 0, 0.5f);
        });

        Render("richtext", () =>
        {
            Rect(10, 10, 380, 280, Panel, 10);
            var t = next++;
            cmd.Create(t, Protocol.ElementType.RichText);
            cmd.SetPlace(t, 24, 22, 352, 256);
            cmd.SetString(t, Protocol.PropertyId.Text,
                "<h2>Rich text</h2><p>Some <b>bold</b>, <i>italic</i> and <u>underlined</u> text with a "
                + "<span style=\"color:#ff8c33\">colored</span> word, wrapped at the width of the item.</p>"
                + "<ul><li>first item</li><li>second <b>item</b></li></ul>");
            if (family.Length > 0) cmd.SetString(t, Protocol.PropertyId.FontFamily, family);
            cmd.SetF32(t, Protocol.PropertyId.FontSize, 16);
            cmd.SetI32(t, Protocol.PropertyId.WrapMode, 1);
            cmd.SetColor(t, Protocol.PropertyId.Color, 1, 1, 1, 1);
            cmd.Reparent(t, 0, order++);
        });

        // One role style per role (slots of SET_TEXT_STYLES); the text of the roles keeps the sizes and weights of its tags where a style leaves them unset.
        Render("richtext-roles", () =>
        {
            Rect(10, 10, 380, 280, Panel, 10);
            var t = next++;
            cmd.Create(t, Protocol.ElementType.RichText);
            cmd.SetPlace(t, 24, 22, 352, 256);
            cmd.SetString(t, Protocol.PropertyId.Text,
                "<h1>Roles</h1><h2>Second level</h2>"
                + "<p>Plain text with <b>strong</b>, <em>emphasis</em>, <code>code</code> and a <a href=\"x\">link</a>.</p>"
                + "<blockquote>A quote of its own</blockquote><ul><li>a list item</li></ul>");
            if (family.Length > 0) cmd.SetString(t, Protocol.PropertyId.FontFamily, family);
            cmd.SetF32(t, Protocol.PropertyId.FontSize, 15);
            cmd.SetI32(t, Protocol.PropertyId.WrapMode, 1);
            cmd.SetColor(t, Protocol.PropertyId.Color, 1, 1, 1, 1);
            cmd.BeginTextStyles(t, 0);
            void RoleColor(ushort role, uint rgb)
            {
                var (r, g, b) = C(rgb);
                cmd.TextStyleColor(role, Protocol.TextStyleField.Color, r, g, b, 1);
            }
            RoleColor(Protocol.TextRole.H1, Orange);
            cmd.TextStyleF32(Protocol.TextRole.H1, Protocol.TextStyleField.FontSize, 30);
            RoleColor(Protocol.TextRole.H2, Cyan);
            RoleColor(Protocol.TextRole.Strong, Pink);
            RoleColor(Protocol.TextRole.Emphasis, Green);
            RoleColor(Protocol.TextRole.Code, 0xFFE066);
            cmd.TextStyleF32(Protocol.TextRole.Code, Protocol.TextStyleField.LetterSpacing, 1.5f);
            RoleColor(Protocol.TextRole.Link, Cyan);
            RoleColor(Protocol.TextRole.Quote, 0xB8A1FF);
            cmd.TextStyleBool(Protocol.TextRole.Quote, Protocol.TextStyleField.Italic, true);
            RoleColor(Protocol.TextRole.ListItem, Orange);
            cmd.EndTextStyles();
            cmd.Reparent(t, 0, order++);
        });
    }
}
