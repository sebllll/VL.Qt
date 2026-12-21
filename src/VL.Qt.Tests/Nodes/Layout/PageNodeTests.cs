using System;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;
using Rectangle = VL.Qt.Elements.Rectangle;

namespace VL.Qt.Tests.Nodes.Layout
{
    /// <summary>Page node: description, type id, Title / Padding diff, HEADER and FOOTER as indices after the children, child item order.</summary>
    public class PageNodeTests
    {
        private static readonly Vector2 DefaultSize = new(4, 3);
        private PageNode _node = null!;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new PageNode(new RecordingMessages().Errors);
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private static Spread<IElement?> Content(int count) => Enumerable.Range(0, count).Select(_ => (IElement?)new Rectangle()).ToSpread();

        private Page Update(Spread<IElement?> children, string title = "", IElement? header = null, IElement? footer = null, Optional<float> padding = default, bool enabled = true, bool autoSize = false)
            => (Page)_node.Update(children, autoSize, DefaultSize, default, RectangleAnchor.TopLeft, title, header, footer, padding, enabled, 1, false, false, null, null, null, out _, out _);

        private string[] Step(Spread<IElement?> children, string title = "", IElement? header = null, IElement? footer = null, Optional<float> padding = default, bool enabled = true)
        {
            _sink.Clear();
            _reconciler.Update(Update(children, title, header, footer, padding, enabled), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private static string[] Of(string[] cmds, params string[] names)
            => cmds.Where(c => names.Any(n => c.StartsWith($"SET 1 {n} ", StringComparison.Ordinal))).ToArray();

        private static int LastReparent(string[] cmds) => Array.FindLastIndex(cmds, c => c.StartsWith("REPARENT ", StringComparison.Ordinal));

        [Test]
        public void Defaults_TypeIdAndDescription()
        {
            var p = Update(Content(2));
            Assert.That(p.Type, Is.EqualTo(ElementType.Page));
            Assert.That((ushort)ElementType.Page, Is.EqualTo(Protocol.ElementType.Page));
            Assert.That((ushort)ElementType.Page, Is.EqualTo((ushort)55));
            Assert.That((p.Title, p.Padding.HasValue, p.Enabled, p.AutoSize), Is.EqualTo(("", false, true, false)));
            Assert.That((p.Header, p.Footer), Is.EqualTo((null as Element, null as Element)));
            Assert.That((p.HeaderIndex, p.FooterIndex), Is.EqualTo((-1, -1)));
            Assert.That(p.ChildItems, Is.EqualTo(p.Children), "without header and footer the children are the items");
            var d = new Page();
            Assert.That((d.Title, d.Enabled, d.AutoSize), Is.EqualTo(("", true, true)), "like QtNative");
        }

        [Test]
        public void ChildItems_ChildrenThenHeaderThenFooter()
        {
            var header = new Rectangle();
            var footer = new Rectangle();
            var p = Update(Content(2), header: header, footer: footer);
            Assert.That(p.Children, Has.Length.EqualTo(2));
            Assert.That(p.ChildItems, Has.Length.EqualTo(4));
            Assert.That(p.ChildItems[2], Is.SameAs(header));
            Assert.That(p.ChildItems[3], Is.SameAs(footer));
            Assert.That((p.HeaderIndex, p.FooterIndex), Is.EqualTo((2, 3)));

            var onlyFooter = Update(Content(2), footer: footer);
            Assert.That((onlyFooter.HeaderIndex, onlyFooter.FooterIndex), Is.EqualTo((-1, 2)));
            Assert.That(onlyFooter.ChildItems, Has.Length.EqualTo(3));

            var onlyHeader = Update(Content(0), header: header);
            Assert.That((onlyHeader.HeaderIndex, onlyHeader.FooterIndex), Is.EqualTo((0, -1)));
        }

        [Test]
        public void Reconciler_HeaderAndFooterAreSentAfterTheChildren()
        {
            var cmds = Step(Content(2), header: new Rectangle(), footer: new Rectangle());
            Assert.That(cmds.Count(c => c.StartsWith("REPARENT ", StringComparison.Ordinal)), Is.EqualTo(5), "the page, two children, header, footer");
            Assert.That(Of(cmds, "Header", "Footer"), Is.EqualTo(new[] { "SET 1 Header i32(2)", "SET 1 Footer i32(3)" }));
            Assert.That(Array.IndexOf(cmds, "SET 1 Header i32(2)"), Is.GreaterThan(LastReparent(cmds)));
            Assert.That(Array.IndexOf(cmds, "SET 1 Footer i32(3)"), Is.GreaterThan(LastReparent(cmds)));
        }

        [Test]
        public void Reconciler_NoHeaderNoFooter_SendsNeitherAtCreate()
        {
            Assert.That(Of(Step(Content(2)), "Header", "Footer"), Is.Empty, "-1 is the default");
        }

        [Test]
        public void Reconciler_HeaderAppearsAndGoes_FooterFollowsTheIndex()
        {
            var children = Content(2);
            var header = new Rectangle();
            var footer = new Rectangle();
            Step(children, footer: footer);
            Assert.That(Step(children, footer: footer), Is.Empty);

            // the header comes: it takes index 2, the footer moves to 3
            var cmds = Step(children, header: header, footer: footer);
            Assert.That(Of(cmds, "Header", "Footer"), Is.EqualTo(new[] { "SET 1 Header i32(2)", "SET 1 Footer i32(3)" }));
            Assert.That(Step(children, header: header, footer: footer), Is.Empty);

            Assert.That(Of(Step(children, header: header), "Header", "Footer"), Is.EqualTo(new[] { "SET 1 Footer i32(-1)" }), "the footer goes");
            Assert.That(Of(Step(children), "Header", "Footer"), Is.EqualTo(new[] { "SET 1 Header i32(-1)" }), "the header goes");
        }

        [Test]
        public void Reconciler_ChildCountChange_MovesHeaderAndFooterIndex()
        {
            var header = new Rectangle();
            var footer = new Rectangle();
            Step(Content(2), header: header, footer: footer);
            var cmds = Step(Content(3), header: header, footer: footer);
            Assert.That(Of(cmds, "Header", "Footer"), Is.EqualTo(new[] { "SET 1 Header i32(3)", "SET 1 Footer i32(4)" }));
            Assert.That(Array.IndexOf(cmds, "SET 1 Header i32(3)"), Is.GreaterThan(LastReparent(cmds)));
        }

        [Test]
        public void Reconciler_ChangeDetection_TitlePaddingEnabled()
        {
            var children = Content(1);
            Assert.That(Step(children, "Home"), Does.Contain("SET 1 Title string(Home)"));
            Assert.That(Step(children, "Home"), Is.Empty);
            Assert.That(Step(children, "Settings"), Is.EqualTo(new[] { "SET 1 Title string(Settings)" }));
            Assert.That(Step(children, "", padding: 0.5f), Is.EquivalentTo(new[] { "SET 1 Title string()", "SET 1 Padding f32(50)" }));
            Assert.That(Step(children, "", padding: 0.5f, enabled: false), Is.EqualTo(new[] { "SET 1 Enabled bool(0)" }));
            Assert.That(Step(children, "", enabled: false), Is.EqualTo(new[] { "SET 1 Padding f32(-1)" }));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var children = Content(2);
            var header = new Rectangle();
            for (int i = 0; i < 100; i++) Update(children, "T", header);
            Assert.That(Allocations.Fewest(() => Update(children, "T", header)), Is.EqualTo(0));
        }
    }
}
