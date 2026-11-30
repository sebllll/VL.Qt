using System;
using NUnit.Framework;
using System.Drawing;
using Stride.Core.Mathematics;
using VL.Qt.Interop;
using VL.Qt.Wire;
using VL.Qt;
using Color = System.Drawing.Color;
using RectangleF = System.Drawing.RectangleF;
using static Pixels;

// Grid and Flow in QtNative: Qt positioners plus the line alignment of FlowAlign. The children are colored rectangles
// (one color per index inside a container); the scenario checks where each of them is drawn: the center and the inside of
// the expected rectangle have its color, the pixels just outside its left and top edge do not. Values are DIP, children
// get Bounds (0, 0, w, h) like the reconciler sends them. Grabs go to <OutDir>/05_gridflow*.png.
[TestFixture, NonParallelizable]
public static class GridFlowTest
{
    private static readonly (int R, int G, int B)[] s_palette =
    [
        (255, 0, 0), (0, 255, 0), (0, 0, 255), (255, 255, 0), (0, 255, 255), (255, 0, 255),
    ];

    private static bool Is(Color c, int color) => Near(c, s_palette[color].R, s_palette[color].G, s_palette[color].B);

    /// <summary>Grid and Flow layout.</summary>
    [Test, Category("gridflow")]
    public static void GridFlow() => Scenario.Run(s => Run(s));

    private static void Run(Scenario s)
    {
        var w = NativeCalls.CreateWindow(800, 600, "VL.Qt grid/flow test");
        s.Check(w != SceneHandle.Null, "window_create");
        Native.vlqt_window_show(w);
        var cmd = new CommandWriter();
        Native.Result Apply() => Native.Apply(w, cmd.EndFrame());
        void CheckApply(string what)
        {
            var rc = Apply();
            s.Check(rc == 0, $"{what} ({rc}) {(rc != 0 ? Native.LastError() : "")}");
        }

        uint next = 1;
        // A container at the top level (parent 0) or inside another one; bounds only where the size counts.
        uint Container(ushort type, uint parent, float x, float y, float width = 0, float height = 0, bool autoSize = true)
        {
            var id = next++;
            cmd.Create(id, type);
            if (!autoSize)
                cmd.SetBool(id, Protocol.PropertyId.AutoSize, false);
            if (width != 0 || height != 0 || x != 0 || y != 0)
                cmd.SetPlace(id, x, y, width, height);
            cmd.Reparent(id, parent, 1000);
            return id;
        }
        uint Rect(uint parent, float width, float height, int color)
        {
            var id = next++;
            cmd.Create(id, Protocol.ElementType.Rectangle);
            cmd.SetPlace(id, 0, 0, width, height);
            cmd.SetColor(id, Protocol.PropertyId.Color, s_palette[color].R / 255f, s_palette[color].G / 255f, s_palette[color].B / 255f, 1);
            cmd.Reparent(id, parent, 1000);
            return id;
        }
        const int Left = 0x1, Right = 0x2, HCenter = 0x4, Top = 0x20, Bottom = 0x40, VCenter = 0x80;
        void Align(uint id, int horizontal, int vertical)
        {
            cmd.SetI32(id, Protocol.PropertyId.HorizontalAlignment, horizontal);
            cmd.SetI32(id, Protocol.PropertyId.VerticalAlignment, vertical);
        }
        // Where the rectangle of a color should be drawn (x, y, width, height).
        void Box(Bitmap a, float x, float y, float width, float height, int color, string what)
        {
            int px = (int)x, py = (int)y, pw = (int)width, ph = (int)height;
            var inside = new[]
            {
                Px(a, px + pw / 2, py + ph / 2), Px(a, px + 2, py + 2), Px(a, px + pw - 3, py + 2),
                Px(a, px + 2, py + ph - 3), Px(a, px + pw - 3, py + ph - 3),
            };
            var outside = new[] { Px(a, px - 3, py + ph / 2), Px(a, px + pw / 2, py - 3), Px(a, px + pw + 2, py + ph / 2), Px(a, px + pw / 2, py + ph + 2) };
            var ok = Array.TrueForAll(inside, c => Is(c, color)) && Array.TrueForAll(outside, c => !Is(c, color));
            s.Check(ok, $"{what}: ({px}, {py}, {pw} x {ph}) inside {inside[0]}, {inside[1]}, {inside[4]} outside {outside[0]}, {outside[1]}, {outside[2]}, {outside[3]}");
        }

        cmd.Clear();
        cmd.ClearColor(0x20 / 255f, 0x20 / 255f, 0x20 / 255f, 1);
        var G = Protocol.ElementType.Grid;
        var F = Protocol.ElementType.Flow;

        // A: Grid, 2 columns, spacing (10, 20), padding 5, default alignment (Left, Top), Auto Size.
        var gridA = Container(G, 0, 10, 10);
        cmd.SetI32(gridA, Protocol.PropertyId.Columns, 2);
        cmd.SetVec2(gridA, Protocol.PropertyId.Spacing, 10, 20);
        cmd.SetF32(gridA, Protocol.PropertyId.Padding, 5);
        Rect(gridA, 40, 20, 0); Rect(gridA, 60, 30, 1); Rect(gridA, 30, 40, 2); Rect(gridA, 20, 10, 3);
        // B: Grid filled top to bottom, 2 rows, Columns 0 (from Rows and the number of children), no spacing.
        var gridB = Container(G, 0, 200, 10);
        cmd.SetI32(gridB, Protocol.PropertyId.Columns, 0);
        cmd.SetI32(gridB, Protocol.PropertyId.Rows, 2);
        cmd.SetI32(gridB, Protocol.PropertyId.FlowDirection, 1);
        cmd.SetVec2(gridB, Protocol.PropertyId.Spacing, 0, 0);
        Rect(gridB, 30, 20, 0); Rect(gridB, 30, 20, 1); Rect(gridB, 30, 20, 2); Rect(gridB, 30, 20, 3);
        // C: Columns 0 and Rows 0: one row.
        var gridC = Container(G, 0, 380, 10);
        cmd.SetI32(gridC, Protocol.PropertyId.Columns, 0);
        cmd.SetI32(gridC, Protocol.PropertyId.Rows, 0);
        cmd.SetVec2(gridC, Protocol.PropertyId.Spacing, 5, 5);
        Rect(gridC, 30, 20, 0); Rect(gridC, 30, 20, 1); Rect(gridC, 30, 20, 2); Rect(gridC, 30, 20, 3);
        // K: a Column with a Grid (Auto Size) and a rectangle: the rectangle sits under the content size of the grid.
        var colK = Container(Protocol.ElementType.Column, 0, 560, 10);
        var gridK = Container(G, colK, 0, 0);
        cmd.SetI32(gridK, Protocol.PropertyId.Columns, 2);
        cmd.SetVec2(gridK, Protocol.PropertyId.Spacing, 10, 20);
        cmd.SetF32(gridK, Protocol.PropertyId.Padding, 5);
        Rect(gridK, 40, 20, 0); Rect(gridK, 60, 30, 1); Rect(gridK, 30, 40, 2);
        Rect(colK, 20, 20, 5);
        // D: cell alignment Right, Bottom; E: Center, Center. Columns 100 wide, rows 60 high.
        var gridD = Container(G, 0, 10, 150);
        cmd.SetI32(gridD, Protocol.PropertyId.Columns, 2);
        cmd.SetVec2(gridD, Protocol.PropertyId.Spacing, 0, 0);
        Align(gridD, Right, Bottom);
        Rect(gridD, 100, 60, 0); Rect(gridD, 40, 20, 1); Rect(gridD, 40, 20, 2); Rect(gridD, 100, 60, 3);
        var gridE = Container(G, 0, 300, 150);
        cmd.SetI32(gridE, Protocol.PropertyId.Columns, 2);
        cmd.SetVec2(gridE, Protocol.PropertyId.Spacing, 0, 0);
        Align(gridE, HCenter, VCenter);
        Rect(gridE, 100, 60, 0); Rect(gridE, 40, 20, 1); Rect(gridE, 40, 20, 2); Rect(gridE, 100, 60, 3);

        // F: Flow wrapping at Size.X 200 (Auto Size on: the width counts, the height follows the content), spacing 10,
        // padding 10: content width 180, two children of 60 per line.
        var flowF = Container(F, 0, 10, 300, 200, 0);
        cmd.SetF32(flowF, Protocol.PropertyId.Spacing, 10);
        cmd.SetF32(flowF, Protocol.PropertyId.Padding, 10);
        for (var i = 0; i < 4; i++) Rect(flowF, 60, 30, i);
        // W: the same Flow in a Column with a rectangle under it: the rectangle follows the implicit height (10+30+10+30+10).
        var colW = Container(Protocol.ElementType.Column, 0, 250, 300);
        var flowW = Container(F, colW, 0, 0, 200, 0);
        cmd.SetF32(flowW, Protocol.PropertyId.Spacing, 10);
        cmd.SetF32(flowW, Protocol.PropertyId.Padding, 10);
        for (var i = 0; i < 4; i++) Rect(flowW, 60, 30, i);
        Rect(colW, 20, 20, 5);
        // V: Auto Size off: Size counts on both sides (100 x 120), also if the content (10 + 30 + 10 + 30 + 10) is smaller.
        var colV = Container(Protocol.ElementType.Column, 0, 680, 150);
        var flowV = Container(F, colV, 0, 0, 100, 120, autoSize: false);
        cmd.SetF32(flowV, Protocol.PropertyId.Spacing, 10);
        cmd.SetF32(flowV, Protocol.PropertyId.Padding, 10);
        for (var i = 0; i < 2; i++) Rect(flowV, 60, 30, i);
        Rect(colV, 20, 20, 5);

        // G: line alignment Right / Bottom in 150 width: lines [60x20, 60x40] and [60x30].
        var flowG = Container(F, 0, 10, 420, 150, 0);
        Align(flowG, Right, Bottom);
        Rect(flowG, 60, 20, 0); Rect(flowG, 60, 40, 1); Rect(flowG, 60, 30, 2);
        // H: Center / Center, the second child is hidden (no space, no alignment): lines [c0, c2] and [c3].
        var flowH = Container(F, 0, 250, 420, 150, 0);
        Align(flowH, HCenter, VCenter);
        Rect(flowH, 60, 20, 0);
        var hidden = Rect(flowH, 60, 40, 5);
        cmd.SetBool(hidden, Protocol.PropertyId.Visible, false);
        Rect(flowH, 60, 40, 1); Rect(flowH, 60, 30, 2);
        // I: Top To Bottom wrapping at Size.Y 100, spacing 5, alignment Right (child in its column), Bottom (column in height).
        var flowI = Container(F, 0, 480, 420, 0, 100);
        cmd.SetI32(flowI, Protocol.PropertyId.FlowDirection, 1);
        cmd.SetF32(flowI, Protocol.PropertyId.Spacing, 5);
        Align(flowI, Right, Bottom);
        Rect(flowI, 30, 40, 0); Rect(flowI, 20, 40, 1); Rect(flowI, 30, 30, 2);
        // R: Row with a Top To Bottom Flow (Auto Size: the height counts, the width follows the content) and a rectangle.
        var rowR = Container(Protocol.ElementType.Row, 0, 650, 420);
        var flowR = Container(F, rowR, 0, 0, 0, 100);
        cmd.SetI32(flowR, Protocol.PropertyId.FlowDirection, 1);
        cmd.SetF32(flowR, Protocol.PropertyId.Spacing, 5);
        Rect(flowR, 30, 40, 0); Rect(flowR, 20, 40, 1); Rect(flowR, 30, 30, 2);
        Rect(rowR, 20, 20, 5);
        CheckApply("grid/flow scene");
        s.Pump(3);

        using (var a = s.Grab(w, "05_gridflow.png"))
        {
            // A: content origin (15, 15); columns 40 and 60 wide, rows 30 and 40 high, gaps 10 and 20.
            Box(a, 15, 15, 40, 20, 0, "grid A red");
            Box(a, 65, 15, 60, 30, 1, "grid A green");
            Box(a, 15, 65, 30, 40, 2, "grid A blue (row gap 20)");
            Box(a, 65, 65, 20, 10, 3, "grid A yellow");
            // B: top to bottom, 2 rows: column by column.
            Box(a, 200, 10, 30, 20, 0, "grid B red");
            Box(a, 200, 30, 30, 20, 1, "grid B green");
            Box(a, 230, 10, 30, 20, 2, "grid B blue");
            Box(a, 230, 30, 30, 20, 3, "grid B yellow");
            // C: one row.
            Box(a, 380, 10, 30, 20, 0, "grid C red");
            Box(a, 415, 10, 30, 20, 1, "grid C green");
            Box(a, 450, 10, 30, 20, 2, "grid C blue");
            Box(a, 485, 10, 30, 20, 3, "grid C yellow (one row)");
            // K: grid height 5 + 30 + 20 + 40 + 5 = 100, the rectangle is at y 110 (grid starts at y 10).
            Box(a, 565, 15, 40, 20, 0, "column K grid red");
            Box(a, 560, 110, 20, 20, 5, "column K rectangle under the grid (Auto Size)");
            // D: cells 100 x 60, Right/Bottom: green in the cell (110, 150) and blue in (10, 210).
            Box(a, 10, 150, 100, 60, 0, "grid D red");
            Box(a, 170, 190, 40, 20, 1, "grid D green right/bottom of its cell");
            Box(a, 70, 250, 40, 20, 2, "grid D blue right/bottom of its cell");
            Box(a, 110, 210, 100, 60, 3, "grid D yellow");
            // E: Center/Center: offsets (30, 20) in the 100 x 60 cell.
            Box(a, 430, 170, 40, 20, 1, "grid E green centered");
            Box(a, 330, 230, 40, 20, 2, "grid E blue centered");
            // F: line 0 at y 310, line 1 at y 350, x 20 and 90.
            Box(a, 20, 310, 60, 30, 0, "flow F red");
            Box(a, 90, 310, 60, 30, 1, "flow F green");
            Box(a, 20, 350, 60, 30, 2, "flow F blue (wrapped at the width)");
            Box(a, 90, 350, 60, 30, 3, "flow F yellow");
            // W: the rectangle follows the implicit height 90.
            Box(a, 250, 390, 20, 20, 5, "column W rectangle under the Auto Size flow");
            // V: Size counts: rectangle at 150 + 120; the content wraps at the width 100 - 20 (one child per line).
            Box(a, 690, 160, 60, 30, 0, "flow V red");
            Box(a, 690, 200, 60, 30, 1, "flow V green (wrapped at the width)");
            Box(a, 680, 270, 20, 20, 5, "column V rectangle under the flow of fixed size");
            // G: Right in 150: line 0 (120 wide) from x 40, line 1 from x 100; Bottom in a line of thickness 40.
            Box(a, 40, 440, 60, 20, 0, "flow G red right/bottom");
            Box(a, 100, 420, 60, 40, 1, "flow G green right");
            Box(a, 100, 460, 60, 30, 2, "flow G blue (second line) right");
            // H: Center in 150: line 0 from x 265, line 1 from x 295 (hidden child: no space); Center in the line.
            Box(a, 265, 430, 60, 20, 0, "flow H red centered");
            Box(a, 325, 420, 60, 40, 1, "flow H green centered (hidden sibling takes no space)");
            Box(a, 295, 460, 60, 30, 2, "flow H blue centered (second line)");
            // I: columns [30x40, 20x40] (85 high) and [30x30]; Bottom: column 0 from y 435, column 1 from y 490; Right in a 30 wide column.
            Box(a, 480, 435, 30, 40, 0, "flow I red column bottom");
            Box(a, 490, 480, 20, 40, 1, "flow I green right in its column");
            Box(a, 515, 490, 30, 30, 2, "flow I blue (second column) bottom");
            // R: Top To Bottom, Left/Top: columns at x 650 and 685, the rectangle follows the content width 65.
            Box(a, 650, 420, 30, 40, 0, "flow R red");
            Box(a, 650, 465, 20, 40, 1, "flow R green");
            Box(a, 685, 420, 30, 30, 2, "flow R blue (wrapped at the height)");
            Box(a, 715, 420, 20, 20, 5, "row R rectangle next to the Auto Size flow");
        }

        // Updates: Grid A to top to bottom, Flow G wider with another alignment, Flow F spacing, hidden child back in H.
        cmd.Clear();
        cmd.SetI32(gridA, Protocol.PropertyId.FlowDirection, 1);
        cmd.SetPlace(flowG, 10, 420, 250, 0);
        Align(flowG, HCenter, Top);
        cmd.SetBool(hidden, Protocol.PropertyId.Visible, true);
        CheckApply("grid/flow updates");
        s.Pump(3);
        using (var a = s.Grab(w, "05_gridflow_update.png"))
        {
            // A: top to bottom with 2 columns (2 rows): column 0 [red, green] 60 wide, column 1 [blue, yellow]; rows 40 and 30 high.
            Box(a, 15, 15, 40, 20, 0, "grid A top to bottom red");
            Box(a, 15, 75, 60, 30, 1, "grid A top to bottom green");
            Box(a, 85, 15, 30, 40, 2, "grid A top to bottom blue");
            Box(a, 85, 75, 20, 10, 3, "grid A top to bottom yellow");
            // G: all three children in one line of 180 in 250: centered from x 45, Top in a line of thickness 40.
            Box(a, 45, 420, 60, 20, 0, "flow G wider, centered, top");
            Box(a, 105, 420, 60, 40, 1, "flow G wider, one line");
            Box(a, 165, 420, 60, 30, 2, "flow G wider, third child on the line");
            // H: the hidden child is back (magenta, 60 x 40): lines [red, magenta] and [green, blue], each 120 wide, from x 265.
            Box(a, 265, 430, 60, 20, 0, "flow H shown child: red");
            Box(a, 325, 420, 60, 40, 5, "flow H shown child: magenta at its place");
            Box(a, 265, 460, 60, 40, 1, "flow H second line starts at x 265");
            Box(a, 325, 465, 60, 30, 2, "flow H second line, centered in its thickness");
        }

        // Errors: an alignment flag of the wrong axis -> BadArgument; Columns on a Flow -> UnknownProperty.
        void Expect(Native.Result expected, string what)
        {
            var rc = Apply();
            s.Check(rc == expected, $"{what} -> {expected} ({rc}: {Native.LastError()})");
            cmd.Clear();
        }
        cmd.Clear();
        cmd.SetI32(flowG, Protocol.PropertyId.HorizontalAlignment, Top);
        Expect(Native.Result.BadArgument, "flow horizontal alignment AlignTop");
        cmd.SetI32(flowG, Protocol.PropertyId.VerticalAlignment, Left);
        Expect(Native.Result.BadArgument, "flow vertical alignment AlignLeft");
        cmd.SetI32(flowG, Protocol.PropertyId.Columns, 2);
        Expect(Native.Result.UnknownProperty, "columns on a flow");
        cmd.SetI32(flowG, Protocol.PropertyId.FlowDirection, 2);
        Expect(Native.Result.BadArgument, "flow direction 2");

        Native.vlqt_scene_destroy(w);
    }
}
