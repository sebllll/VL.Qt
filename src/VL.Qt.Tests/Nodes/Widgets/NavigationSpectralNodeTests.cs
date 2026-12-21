using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using Rectangle = VL.Qt.Elements.Rectangle;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>TabBar, SwipeView, StackView and Drawer (Spectral): one Spread input, same elements as the pin-group variants.</summary>
    public class NavigationSpectralNodeTests
    {
        private static readonly Rectangle A = new() { Size = new Vector2(1, 0.5f) };
        private static readonly Rectangle B = new() { Size = new Vector2(2, 1) };

        private static Spread<IElement?> S(params IElement?[] e) => Spread.Create(e);

        [Test]
        public void TabBar_SpreadChildren_NullsSkipped_ClampAndSameInstance()
        {
            using var n = new TabBarSpectralNode(UnexpectedMessages.Store());
            var ch = Channel.Create(5);
            Element Run(Spread<IElement?> c, out int value) => (Element)n.Update(c, true, new Vector2(4, 0.4f), default, RectangleAnchor.TopLeft, ch, true,
                1, false, false, null, null, null, out value, out _, out _, out _);
            var first = (TabBar)Run(S(A, null, B), out int v);
            Assert.That(first.Children, Is.EqualTo(new Element[] { A, B }));
            Assert.That((first.Index, v, ch.Value), Is.EqualTo((1, 1, 5)));
            Assert.That(Run(S(A, null, B), out _), Is.SameAs(first));
            Assert.That(((TabBar)Run(Spread<IElement?>.Empty, out v)).Index, Is.EqualTo(-1));
            Assert.That(v, Is.EqualTo(-1));
            Assert.That(first.Type, Is.EqualTo(ElementType.TabBar));
        }

        [Test]
        public void SwipeView_SpreadChildren_AndPins()
        {
            using var n = new SwipeViewSpectralNode(UnexpectedMessages.Store());
            var ch = Channel.Create(1);
            var v = (SwipeView)n.Update(S(B, A), false, new Vector2(4, 3), default, RectangleAnchor.TopLeft, ch, false, SwipeOrientation.Vertical, true,
                1, false, false, null, null, null, out int value, out bool bang, out _, out _);
            Assert.That(v.Children, Is.EqualTo(new Element[] { B, A }));
            Assert.That((v.Index, v.Interactive, v.Orientation, v.AutoSize, value, bang), Is.EqualTo((1, false, SwipeOrientation.Vertical, false, 1, false)));
        }

        [Test]
        public void StackView_SpreadChildren()
        {
            using var n = new StackViewSpectralNode(UnexpectedMessages.Store());
            var ch = Channel.Create(0);
            var v = (StackView)n.Update(S(A, null, B), false, new Vector2(4, 3), default, RectangleAnchor.TopLeft, ch, true,
                1, false, false, null, null, null, out int value, out _, out _);
            Assert.That(v.Children, Is.EqualTo(new Element[] { A, B }));
            Assert.That((v.Index, value), Is.EqualTo((0, 0)));
        }

        [Test]
        public void Drawer_SpreadChildren_AndPins()
        {
            using var n = new DrawerSpectralNode(UnexpectedMessages.Store());
            var ch = Channel.Create(true);
            var d = (Drawer)n.Update(S(A, null, B), true, new Vector2(3, 3), ch, DrawerEdge.Right, false, false, true,
                1, null, null, out bool value, out bool bang, out _);
            Assert.That(d.Children, Is.EqualTo(new Element[] { A, B }));
            Assert.That((d.Open, d.Edge, d.Interactive, d.Modal, value, bang), Is.EqualTo((true, DrawerEdge.Right, false, false, true, false)));
        }
    }
}