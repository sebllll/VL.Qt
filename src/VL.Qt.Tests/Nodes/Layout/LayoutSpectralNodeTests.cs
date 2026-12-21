using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using Rectangle = VL.Qt.Elements.Rectangle;

namespace VL.Qt.Tests.Nodes.Layout
{
    /// <summary>Frame, Pane, GroupBox, Page, ScrollView and SplitView (Spectral): one Spread input, same elements as the pin-group variants.</summary>
    public class LayoutSpectralNodeTests
    {
        private static readonly Rectangle A = new() { Size = new Vector2(1, 0.5f) };
        private static readonly Rectangle B = new() { Size = new Vector2(2, 1) };
        private static readonly Vector2 Size = new(4, 3);

        private static Spread<IElement?> S(params IElement?[] e) => Spread.Create(e);

        [Test]
        public void Frame_SpreadChildren_NullsSkipped_PinsAndSameInstance()
        {
            using var n = new FrameSpectralNode(UnexpectedMessages.Store());
            Element Run(Spread<IElement?> c, Optional<float> padding = default, bool enabled = true) => (Element)n.Update(c, false, Size, default, RectangleAnchor.TopLeft, padding, enabled,
                1, false, false, null, null, null, out _, out _);
            var first = (Frame)Run(S(A, null, B), 0.25f, false);
            Assert.That(first.Type, Is.EqualTo(ElementType.Frame));
            Assert.That(first.Children, Is.EqualTo(new Element[] { A, B }));
            Assert.That((first.Padding.HasValue, first.Padding.Value, first.Enabled, first.AutoSize), Is.EqualTo((true, 0.25f, false, false)));
            Assert.That(Run(S(A, null, B), 0.25f, false), Is.SameAs(first));
            Assert.That(((Frame)Run(Spread<IElement?>.Empty)).Children, Is.Empty);
        }

        [Test]
        public void Pane_SpreadChildren_AndPins()
        {
            using var n = new PaneSpectralNode(UnexpectedMessages.Store());
            var p = (Pane)n.Update(S(B, null, A), true, Size, default, RectangleAnchor.TopLeft, default, true, 1, false, false, null, null, null, out _, out _);
            Assert.That(p.Type, Is.EqualTo(ElementType.Pane));
            Assert.That(p.Children, Is.EqualTo(new Element[] { B, A }));
            Assert.That((p.Padding.HasValue, p.Enabled, p.AutoSize), Is.EqualTo((false, true, true)));
        }

        [Test]
        public void GroupBox_SpreadChildren_AndPins()
        {
            using var n = new GroupBoxSpectralNode(UnexpectedMessages.Store());
            var g = (GroupBox)n.Update(S(A, null, B), false, Size, default, RectangleAnchor.TopLeft, "Options", 0.1f, true, 1, false, false, null, null, null, out _, out _);
            Assert.That(g.Type, Is.EqualTo(ElementType.GroupBox));
            Assert.That(g.Children, Is.EqualTo(new Element[] { A, B }));
            Assert.That((g.Title, g.Padding.Value, g.Enabled), Is.EqualTo(("Options", 0.1f, true)));
            Assert.That(((GroupBox)n.Update(S(A), false, Size, default, RectangleAnchor.TopLeft, null!, default, true, 1, false, false, null, null, null, out _, out _)).Title, Is.EqualTo(""));
        }

        [Test]
        public void Page_SpreadChildren_HeaderFooterAndPins()
        {
            using var n = new PageSpectralNode(UnexpectedMessages.Store());
            var header = new Rectangle();
            var footer = new Rectangle();
            var p = (Page)n.Update(S(A, null, B), false, Size, default, RectangleAnchor.TopLeft, "Home", header, footer, 0.1f, true, 1, false, false, null, null, null, out _, out _);
            Assert.That(p.Type, Is.EqualTo(ElementType.Page));
            Assert.That(p.Children, Is.EqualTo(new Element[] { A, B }));
            Assert.That((p.Title, p.Header, p.Footer, p.Padding.Value, p.HeaderIndex, p.FooterIndex), Is.EqualTo(("Home", header, footer, 0.1f, 2, 3)));
            Assert.That(p.ChildItems, Is.EqualTo(new Element[] { A, B, header, footer }));
        }

        [Test]
        public void ScrollView_SpreadChildren_AndChannel()
        {
            using var n = new ScrollViewSpectralNode(UnexpectedMessages.Store());
            var ch = Channel.Create(new Vector2(0.5f, 1));
            var s = (ScrollView)n.Update(S(A, null, B), false, Size, default, RectangleAnchor.TopLeft, ch, ScrollBarPolicy.AlwaysOn, ScrollBarPolicy.AlwaysOff, ScrollBarKind.Indicator,
                0.2f, false, 1, false, false, null, null, null, out var value, out bool bang, out _, out _);
            Assert.That(s.Type, Is.EqualTo(ElementType.ScrollView));
            Assert.That(s.Children, Is.EqualTo(new Element[] { A, B }));
            Assert.That((s.ScrollPosition, s.HorizontalScrollBar, s.VerticalScrollBar, s.ScrollBarKind, s.Padding.Value, s.Enabled),
                Is.EqualTo((new Vector2(0.5f, 1), ScrollBarPolicy.AlwaysOn, ScrollBarPolicy.AlwaysOff, ScrollBarKind.Indicator, 0.2f, false)));
            Assert.That((value, bang), Is.EqualTo((new Vector2(0.5f, 1), false)));
        }

        [Test]
        public void SplitView_SpreadChildren_AndChannel()
        {
            using var n = new SplitViewSpectralNode(UnexpectedMessages.Store());
            var ch = Channel.Create(Spread.Create(0.5f, 1f));
            var s = (SplitView)n.Update(S(A, null, B), false, Size, default, RectangleAnchor.TopLeft, SplitOrientation.Vertical, ch, false, 1, false, false, null, null, null,
                out var value, out bool bang, out _, out _);
            Assert.That(s.Type, Is.EqualTo(ElementType.SplitView));
            Assert.That(s.Children, Is.EqualTo(new Element[] { A, B }));
            Assert.That((s.Orientation, s.Sizes.ToArray(), s.Enabled), Is.EqualTo((SplitOrientation.Vertical, new[] { 0.5f, 1f }, false)));
            Assert.That((value.ToArray(), bang), Is.EqualTo((new[] { 0.5f, 1f }, false)));
        }
    }
}
