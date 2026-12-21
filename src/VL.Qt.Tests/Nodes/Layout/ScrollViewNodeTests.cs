using System;
using System.Buffers.Binary;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;
using Rectangle = VL.Qt.Elements.Rectangle;

namespace VL.Qt.Tests.Nodes.Layout
{
    /// <summary>ScrollView node: description, scroll bar and Padding diff, VALUE after the children, pixels to units, channel round trips, no echo.</summary>
    public class ScrollViewNodeTests
    {
        private static readonly Vector2 DefaultSize = new(4, 3);
        // 400 logical pixels per unit: 200 px = 0.5, 100 px = 0.25, 600 px = 1.5, all exact in float
        private static readonly SpaceMapping Normalized = new(Space.Normalized, new Vector2(1000, 800), 1f);
        private static readonly Spread<IElement?> Content = Spread.Create<IElement?>(new Rectangle(), new Rectangle());
        private ScrollViewNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new ScrollViewNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter { Mapping = Normalized };
            _handle = _registry.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private ScrollView Update(out Vector2 value, out bool bang, Spread<IElement?>? children = null, IChannel<Vector2>? channel = null,
            ScrollBarPolicy horizontal = ScrollBarPolicy.AsNeeded, ScrollBarPolicy vertical = ScrollBarPolicy.AsNeeded, ScrollBarKind kind = ScrollBarKind.Bar,
            Optional<float> padding = default, bool enabled = true, bool autoSize = false)
            => (ScrollView)_node.Update(children ?? Content, autoSize, DefaultSize, default, RectangleAnchor.TopLeft, channel, horizontal, vertical, kind, padding, enabled,
                1, false, false, null, null, null, out value, out bang, out _, out _);

        private string[] Step(out Vector2 value, out bool bang, Spread<IElement?>? children = null, IChannel<Vector2>? channel = null,
            ScrollBarPolicy horizontal = ScrollBarPolicy.AsNeeded, ScrollBarPolicy vertical = ScrollBarPolicy.AsNeeded, ScrollBarKind kind = ScrollBarKind.Bar,
            Optional<float> padding = default, bool enabled = true)
        {
            _sink.Clear();
            _reconciler.Update(Update(out value, out bang, children, channel, horizontal, vertical, kind, padding, enabled), Normalized);
            return _sink.Commands.ToArray();
        }

        private string[] Step(IChannel<Vector2>? channel = null, Spread<IElement?>? children = null) => Step(out _, out _, children, channel);

        // EVENT_VALUE with a vec2 in logical pixels: two f32.
        private void UserScrolls(float x, float y)
        {
            var b = new byte[8];
            BinaryPrimitives.WriteSingleLittleEndian(b, x);
            BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(4), y);
            _registry.Dispatch(new FeedbackRouterTests.Poll().Value(_handle, Protocol.ValueType.Vec2, b).Bytes);
        }

        private static string SetValue(float x, float y)
            => $"SET 1 Value vec2({x.ToString("R", System.Globalization.CultureInfo.InvariantCulture)},{y.ToString("R", System.Globalization.CultureInfo.InvariantCulture)})";

        private static string[] Values(string[] cmds) => cmds.Where(c => c.StartsWith("SET 1 Value ", StringComparison.Ordinal)).ToArray();

        private static int LastReparent(string[] cmds) => Array.FindLastIndex(cmds, c => c.StartsWith("REPARENT ", StringComparison.Ordinal));

        [Test]
        public void Defaults_TypeIdAndDescription()
        {
            var s = Update(out var value, out bool bang);
            Assert.That(s.Type, Is.EqualTo(ElementType.ScrollView));
            Assert.That((ushort)ElementType.ScrollView, Is.EqualTo(Protocol.ElementType.ScrollView));
            Assert.That((ushort)ElementType.ScrollView, Is.EqualTo((ushort)56));
            Assert.That((s.ScrollPosition, s.HorizontalScrollBar, s.VerticalScrollBar, s.ScrollBarKind, s.Padding.HasValue, s.Enabled, s.AutoSize),
                Is.EqualTo((Vector2.Zero, ScrollBarPolicy.AsNeeded, ScrollBarPolicy.AsNeeded, ScrollBarKind.Bar, false, true, false)));
            Assert.That((value, bang), Is.EqualTo((Vector2.Zero, false)));
            Assert.That(s.Children, Has.Length.EqualTo(2));
            Assert.That(s.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
            var d = new ScrollView();
            Assert.That((d.ScrollPosition, d.AutoSize, d.Enabled), Is.EqualTo((Vector2.Zero, true, true)), "like QtNative");
        }

        [Test]
        public void EnumValuesMatchQt()
        {
            Assert.That((int)ScrollBarPolicy.AsNeeded, Is.EqualTo(0));
            Assert.That((int)ScrollBarPolicy.AlwaysOff, Is.EqualTo(1));
            Assert.That((int)ScrollBarPolicy.AlwaysOn, Is.EqualTo(2));
            Assert.That((int)ScrollBarKind.Bar, Is.EqualTo(0));
            Assert.That((int)ScrollBarKind.Indicator, Is.EqualTo(1));
        }

        [Test]
        public void Reconciler_CreateSendsOnlyWhatDiffersFromTheDefaults()
        {
            var cmds = Step();
            Assert.That(cmds, Does.Contain("CREATE 1 ScrollView"));
            Assert.That(cmds, Does.Contain("SET 1 AutoSize bool(0)"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 HorizontalScrollBar ", StringComparison.Ordinal) || c.StartsWith("SET 1 VerticalScrollBar ", StringComparison.Ordinal)
                || c.StartsWith("SET 1 ScrollBarKind ", StringComparison.Ordinal) || c.StartsWith("SET 1 Padding ", StringComparison.Ordinal) || c.StartsWith("SET 1 Enabled ", StringComparison.Ordinal)), Is.Empty);
            Assert.That(Values(cmds), Is.Empty, "the scroll position 0, 0 is the default");
            Assert.That(cmds.Count(c => c.StartsWith("REPARENT ", StringComparison.Ordinal)), Is.EqualTo(3));
            Assert.That(Step(), Is.Empty);
        }

        [Test]
        public void Reconciler_ChangeDetection_ScrollBarPoliciesKindPaddingEnabled()
        {
            Step();
            Assert.That(Step(out _, out _, null, null, ScrollBarPolicy.AlwaysOn, ScrollBarPolicy.AlwaysOff, ScrollBarKind.Indicator, 0.5f, false), Is.EquivalentTo(new[]
            {
                "SET 1 HorizontalScrollBar i32(2)", "SET 1 VerticalScrollBar i32(1)", "SET 1 ScrollBarKind i32(1)", "SET 1 Padding f32(200)", "SET 1 Enabled bool(0)",
            }));
            Assert.That(Step(out _, out _, null, null, ScrollBarPolicy.AlwaysOn, ScrollBarPolicy.AlwaysOff, ScrollBarKind.Indicator, 0.5f, false), Is.Empty);
            Assert.That(Step(out _, out _, null, null, ScrollBarPolicy.AsNeeded, ScrollBarPolicy.AlwaysOff, ScrollBarKind.Bar, 0.5f, false), Is.EquivalentTo(new[]
            {
                "SET 1 HorizontalScrollBar i32(0)", "SET 1 ScrollBarKind i32(0)",
            }));
            Assert.That(Step(out _, out _, null, null, ScrollBarPolicy.AsNeeded, ScrollBarPolicy.AlwaysOff, ScrollBarKind.Bar, default, true), Is.EquivalentTo(new[]
            {
                "SET 1 Padding f32(-1)", "SET 1 Enabled bool(1)",
            }));
        }

        [Test]
        public void Reconciler_Padding_FollowsTheUnitScale()
        {
            Step(out _, out _, padding: 0.25f);
            _sink.Clear();
            _reconciler.Update(Update(out _, out _, padding: 0.25f), new SpaceMapping(Space.Normalized, new Vector2(1000, 400), 1f));
            Assert.That(_sink.Commands.Where(c => c.StartsWith("SET 1 Padding ", StringComparison.Ordinal)), Is.EqualTo(new[] { "SET 1 Padding f32(50)" }));
        }

        [Test]
        public void ScrollPosition_IsSentAfterTheChildren_InLogicalPixels()
        {
            var ch = Channel.Create(new Vector2(0.5f, 0.25f));
            var cmds = Step(ch);
            Assert.That(Values(cmds), Is.EqualTo(new[] { SetValue(200, 100) }));
            Assert.That(Array.IndexOf(cmds, SetValue(200, 100)), Is.GreaterThan(LastReparent(cmds)), "Qt keeps the position inside the content just placed");
            Assert.That(Step(ch), Is.Empty);
        }

        [Test]
        public void ScrollPosition_FromThePatch_IsSentOnChange_NoBang()
        {
            var ch = Channel.Create(Vector2.Zero);
            Step(ch);
            ch.Value = new Vector2(0.25f, 1.5f);
            var cmds = Step(out var value, out bool bang, null, ch);
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(100, 600) }));
            Assert.That((value, bang), Is.EqualTo((new Vector2(0.25f, 1.5f), false)));
            Assert.That(Step(ch), Is.Empty);
        }

        [Test]
        public void UserScroll_WritesChannelInUnits_AuthorQt_HasChanged_NoEchoAfterwards()
        {
            var ch = Channel.Create(Vector2.Zero);
            Step(ch);

            UserScrolls(200, 600);
            var cmds = Step(out var value, out bool bang, null, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((new Vector2(0.5f, 1.5f), true, new Vector2(0.5f, 1.5f), "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(200, 600) }), "the same position goes back to Qt, which never echoes a SET");

            cmds = Step(out value, out bang, null, ch);
            Assert.That((value, bang), Is.EqualTo((new Vector2(0.5f, 1.5f), false)));
            Assert.That(cmds, Is.Empty);
        }

        [Test]
        public void UserScroll_IsConvertedWithTheMappingOfTheDispatch()
        {
            var ch = Channel.Create(Vector2.Zero);
            Step(ch);
            _registry.Mapping = new SpaceMapping(Space.Normalized, new Vector2(1000, 400), 1f); // 200 per unit
            UserScrolls(100, 300);
            Step(out var value, out _, null, ch);
            Assert.That(value, Is.EqualTo(new Vector2(0.5f, 1.5f)));
        }

        [Test]
        public void ConflictInTheSameFrame_UserWins()
        {
            var ch = Channel.Create(Vector2.Zero);
            Step(ch);
            ch.Value = new Vector2(0.25f, 0.25f);
            UserScrolls(200, 200);
            Step(out var value, out bool bang, null, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((new Vector2(0.5f, 0.5f), true, new Vector2(0.5f, 0.5f), "Qt")));
        }

        [Test]
        public void WithoutChannel_ValueFollowsTheUser()
        {
            Step();
            UserScrolls(400, 800);
            var cmds = Step(out var value, out bool bang);
            Assert.That((value, bang), Is.EqualTo((new Vector2(1, 2), true)));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(400, 800) }));
            Step(out value, out bang);
            Assert.That((value, bang), Is.EqualTo((new Vector2(1, 2), false)));
        }

        [Test]
        public void WrongValueType_IsDropped()
        {
            var ch = Channel.Create(new Vector2(0.25f, 0.25f));
            Step(ch);
            _registry.Dispatch(new FeedbackRouterTests.Poll().ValueI32(_handle, 5).Bytes);
            Step(out var value, out bool bang, null, ch);
            Assert.That((value, bang, ch.Value), Is.EqualTo((new Vector2(0.25f, 0.25f), false, new Vector2(0.25f, 0.25f))));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var ch = Channel.Create(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < 100; i++) Update(out _, out _, null, ch);
            Assert.That(Allocations.Fewest(() => Update(out _, out _, null, ch)), Is.EqualTo(0));
        }
    }
}
