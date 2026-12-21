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
    /// <summary>Frame and Pane node: description, type ids, Padding (Optional) / Enabled / AutoSize diff, children, allocation-free update.</summary>
    [TestFixture("Frame")]
    [TestFixture("Pane")]
    public class PaddingContainerNodeTests
    {
        private static readonly Vector2 DefaultSize = new(4, 3);
        private readonly string _kind;
        private IDisposable _node = null!;
        private Func<Spread<IElement?>, Optional<float>, bool, bool, Element> _run = null!;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        public PaddingContainerNodeTests(string kind) => _kind = kind;

        private ElementType Type => _kind == "Frame" ? ElementType.Frame : ElementType.Pane;

        [SetUp]
        public void SetUp()
        {
            var messages = new RecordingMessages().Errors;
            if (_kind == "Frame")
            {
                var n = new FrameNode(messages);
                _node = n;
                _run = (c, p, e, a) => (Element)n.Update(c, a, DefaultSize, default, RectangleAnchor.TopLeft, p, e, 1, false, false, null, null, null, out _, out _);
            }
            else
            {
                var n = new PaneNode(messages);
                _node = n;
                _run = (c, p, e, a) => (Element)n.Update(c, a, DefaultSize, default, RectangleAnchor.TopLeft, p, e, 1, false, false, null, null, null, out _, out _);
            }
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private static Spread<IElement?> Content(int count) => Enumerable.Range(0, count).Select(_ => (IElement?)new Rectangle()).ToSpread();

        private Element Describe(Spread<IElement?> children, Optional<float> padding = default, bool enabled = true, bool autoSize = false)
            => _run(children, padding, enabled, autoSize);

        private string[] Step(Spread<IElement?> children, Optional<float> padding = default, bool enabled = true, bool autoSize = false, SpaceMapping? mapping = null)
        {
            _sink.Clear();
            _reconciler.Update(Describe(children, padding, enabled, autoSize), mapping ?? SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private static Optional<float> PaddingOf(Element e) => e is Frame f ? f.Padding : ((Pane)e).Padding;

        private static bool EnabledOf(Element e) => e is Frame f ? f.Enabled : ((Pane)e).Enabled;

        private static bool AutoSizeOf(Element e) => e is Frame f ? f.AutoSize : ((Pane)e).AutoSize;

        private static string[] Props(string[] cmds, params string[] names)
            => cmds.Where(c => names.Any(n => c.StartsWith($"SET 1 {n} ", StringComparison.Ordinal))).ToArray();

        [Test]
        public void Defaults_TypeIdAndDescription()
        {
            var e = Describe(Content(2));
            Assert.That(e.Type, Is.EqualTo(Type));
            Assert.That((ushort)e.Type, Is.EqualTo(_kind == "Frame" ? Protocol.ElementType.Frame : Protocol.ElementType.Pane));
            Assert.That((ushort)e.Type, Is.EqualTo(_kind == "Frame" ? (ushort)52 : (ushort)53));
            Assert.That(((Container)e).Children, Has.Length.EqualTo(2));
            Assert.That(e.ChildItems, Is.EqualTo(((Container)e).Children));

            // The element class (the diff baseline) differs from the node's pins on AutoSize only.
            var raw = _kind == "Frame" ? (Element)new Frame() : new Pane();
            Assert.That(raw.Type, Is.EqualTo(Type));
            Assert.That((PaddingOf(raw).HasValue, EnabledOf(raw), AutoSizeOf(raw)), Is.EqualTo((false, true, true)));
            Assert.That((PaddingOf(e).HasValue, EnabledOf(e), AutoSizeOf(e)), Is.EqualTo((false, true, false)));
        }

        [Test]
        public void Padding_OptionalIsKept_UnsetIsNotZero()
        {
            var unset = Describe(Content(1));
            var zero = Describe(Content(1), 0f);
            var half = Describe(Content(1), 0.5f);
            Assert.That(PaddingOf(unset).HasValue, Is.False);
            Assert.That((PaddingOf(zero).HasValue, PaddingOf(zero).Value), Is.EqualTo((true, 0f)));
            Assert.That((PaddingOf(half).HasValue, PaddingOf(half).Value), Is.EqualTo((true, 0.5f)));
        }

        [Test]
        public void Reconciler_CreateSendsOnlyWhatDiffersFromTheElementDefaults()
        {
            var cmds = Step(Content(2));
            Assert.That(cmds, Does.Contain($"CREATE 1 {_kind}"));
            Assert.That(Props(cmds, "Padding", "Enabled"), Is.Empty, "Padding unset and Enabled true are the defaults");
            Assert.That(cmds, Does.Contain("SET 1 AutoSize bool(0)"));
            Assert.That(cmds.Count(c => c.StartsWith("REPARENT ", StringComparison.Ordinal)), Is.EqualTo(3), "the frame and two children");
        }

        [Test]
        public void Reconciler_ChangeDetection_PaddingEnabledAutoSize()
        {
            var children = Content(1);
            Step(children);
            Assert.That(Step(children), Is.Empty);

            Assert.That(Step(children, 0.5f), Is.EqualTo(new[] { "SET 1 Padding f32(50)" }), "units to logical pixels");
            Assert.That(Step(children, 0.5f), Is.Empty);
            Assert.That(Step(children, 0f), Is.EqualTo(new[] { "SET 1 Padding f32(0)" }), "an explicit 0 is no longer the style's padding");
            Assert.That(Step(children), Is.EqualTo(new[] { "SET 1 Padding f32(-1)" }), "unset again = the style's (-1)");
            Assert.That(Step(children), Is.Empty);

            Assert.That(Step(children, default, false, true), Is.EquivalentTo(new[] { "SET 1 Enabled bool(0)", "SET 1 AutoSize bool(1)" }));
            Assert.That(Step(children, default, true, true), Is.EqualTo(new[] { "SET 1 Enabled bool(1)" }));
        }

        [Test]
        public void Reconciler_NegativePadding_ClampsToZero()
        {
            var children = Content(1);
            Step(children);
            Assert.That(Step(children, -0.25f), Is.EqualTo(new[] { "SET 1 Padding f32(0)" }));
        }

        [Test]
        public void Reconciler_Padding_FollowsTheUnitScale()
        {
            var children = Content(1);
            var normalized = new SpaceMapping(Space.Normalized, new Vector2(800, 800), 1f); // 400 per unit
            var smaller = new SpaceMapping(Space.Normalized, new Vector2(800, 400), 1f);    // 200 per unit
            Assert.That(Props(Step(children, 0.5f, mapping: normalized), "Padding"), Is.EqualTo(new[] { "SET 1 Padding f32(200)" }));
            Assert.That(Props(Step(children, 0.5f, mapping: smaller), "Padding"), Is.EqualTo(new[] { "SET 1 Padding f32(100)" }));
        }

        [Test]
        public void Reconciler_UnsetPadding_IsNotWrittenOnRescale()
        {
            var children = Content(1);
            Step(children, mapping: new SpaceMapping(Space.Normalized, new Vector2(800, 800), 1f));
            Assert.That(Props(Step(children, mapping: new SpaceMapping(Space.Normalized, new Vector2(800, 400), 1f)), "Padding"), Is.Empty);
        }

        [Test]
        public void ChildrenAreReconciledAsContent()
        {
            var cmds = Step(Content(3));
            Assert.That(cmds.Where(c => c.StartsWith("CREATE ", StringComparison.Ordinal)), Is.EqualTo(new[] { $"CREATE 1 {_kind}", "CREATE 2 Rectangle", "CREATE 3 Rectangle", "CREATE 4 Rectangle" }));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var children = Content(2);
            for (int i = 0; i < 100; i++) Describe(children, 0.1f);
            Assert.That(Allocations.Fewest(() => Describe(children, 0.1f)), Is.EqualTo(0));
        }
    }
}
