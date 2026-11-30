using System;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using Rectangle = VL.Qt.Elements.Rectangle;

namespace VL.Qt.Tests.Nodes.Elements
{
    /// <summary>Group/Row/Column/Grid/Flow (Spectral): one Spread input, same behavior as the pin-group variants.</summary>
    public class SpectralNodeTests
    {
        private static readonly Rectangle A = new() { Size = new Vector2(1, 0.5f) };
        private static readonly Rectangle B = new() { Size = new Vector2(2, 1) };

        private static Spread<IElement?> S(params IElement?[] e) => Spread.Create(e);

        [Test]
        public void Group_SpreadChildren_NullsSkipped_SameInstanceWhenUnchanged()
        {
            using var n = new GroupSpectralNode(UnexpectedMessages.Store());
            Element Run(Spread<IElement?> c) => (Element)n.Update(c, true, default, default, RectangleAnchor.Center, 1, false, false,
                null, null, null, true, out _, out _);
            var first = (Group)Run(S(A, null, B));
            Assert.That(first.Children, Is.EqualTo(new Element[] { A, B }));
            Assert.That(Run(S(A, null, B)), Is.SameAs(first), "new spread, same children");
            Assert.That(((Group)Run(S(B, A))).Children, Is.EqualTo(new Element[] { B, A }), "order change");
            Assert.That(((Group)Run(Spread<IElement?>.Empty)).Children.IsEmpty, Is.True);
        }

        [Test]
        public void Row_And_Column_SpreadChildren()
        {
            using var r = new RowSpectralNode(UnexpectedMessages.Store());
            var row = (Row)r.Update(S(A, B), true, default, default, RectangleAnchor.Center, 0.1f, 0, VerticalAlignment.Top, 1, false, false,
                null, null, null, true, out _, out _);
            Assert.That(row.Children, Is.EqualTo(new Element[] { A, B }));
            Assert.That(row.Spacing, Is.EqualTo(0.1f));

            using var c = new ColumnSpectralNode(UnexpectedMessages.Store());
            var col = (Column)c.Update(S(B, A), true, default, default, RectangleAnchor.Center, 0, 0.2f, HorizontalAlignment.Left, 1, false, false,
                null, null, null, true, out _, out _);
            Assert.That(col.Children, Is.EqualTo(new Element[] { B, A }));
            Assert.That(col.Padding, Is.EqualTo(0.2f));
        }

        [Test]
        public void Grid_And_Flow_SpreadChildren()
        {
            using var g = new GridSpectralNode(UnexpectedMessages.Store());
            var grid = (Grid)g.Update(S(A, null, B), true, default, default, RectangleAnchor.TopLeft, 2, 0, FlowDirection.LeftToRight,
                new Vector2(0.1f, 0.2f), 0, HorizontalAlignment.Left, VerticalAlignment.Top, 1, false, false, null, null, null, true, out _, out _);
            Assert.That(grid.Children, Is.EqualTo(new Element[] { A, B }));
            Assert.That((grid.Columns, grid.Spacing), Is.EqualTo((2, new Vector2(0.1f, 0.2f))));

            using var f = new FlowSpectralNode(UnexpectedMessages.Store());
            var flow = (Flow)f.Update(Spread.Create<Element>(B, A), true, new Vector2(2, 1), default, RectangleAnchor.TopLeft,
                FlowDirection.TopToBottom, 0.1f, 0, HorizontalAlignment.Left, VerticalAlignment.Top, 1, false, false, null, null, null, true,
                out _, out _);
            Assert.That(flow.Children, Is.EqualTo(new Element[] { B, A }));
            Assert.That((flow.Direction, flow.Spacing), Is.EqualTo((FlowDirection.TopToBottom, 0.1f)));
        }

        [Test]
        public void SpreadOfElement_IsAccepted()
        {
            // A Spread<Element> must link to the children input, not only a Spread<IElement>.
            var children = Spread.Create<Element>(A, B);

            using var g = new GroupSpectralNode(UnexpectedMessages.Store());
            var group = (Group)g.Update(children, true, default, default, RectangleAnchor.Center, 1, false, false,
                null, null, null, true, out _, out _);
            Assert.That(group.Children, Is.EqualTo(new Element[] { A, B }));

            using var r = new RowSpectralNode(UnexpectedMessages.Store());
            var row = (Row)r.Update(children, true, default, default, RectangleAnchor.Center, 0, 0, VerticalAlignment.Top, 1, false, false,
                null, null, null, true, out _, out _);
            Assert.That(row.Children, Is.EqualTo(new Element[] { A, B }));

            using var c = new ColumnSpectralNode(UnexpectedMessages.Store());
            var col = (Column)c.Update(children, true, default, default, RectangleAnchor.Center, 0, 0, HorizontalAlignment.Left, 1, false, false,
                null, null, null, true, out _, out _);
            Assert.That(col.Children, Is.EqualTo(new Element[] { A, B }));
        }
    }
}
