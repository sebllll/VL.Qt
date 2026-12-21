using System;
using System.Buffers.Binary;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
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
    /// <summary>SplitView node: description, Orientation diff, SIZES after the panes, array feedback in units, channel round trips, no echo.</summary>
    public class SplitViewNodeTests
    {
        private static readonly Vector2 DefaultSize = new(4, 3);
        // 400 logical pixels per unit: 200 px = 0.5, 400 px = 1, 100 px = 0.25, all exact in float
        private static readonly SpaceMapping Normalized = new(Space.Normalized, new Vector2(1000, 800), 1f);
        private SplitViewNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new SplitViewNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter { Mapping = Normalized };
            _handle = _registry.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private static Spread<IElement?> Panes(int count) => Enumerable.Range(0, count).Select(_ => (IElement?)new Rectangle()).ToSpread();

        private SplitView Update(out Spread<float> value, out bool bang, Spread<IElement?> panes, IChannel<Spread<float>>? channel = null,
            SplitOrientation orientation = SplitOrientation.Horizontal, bool enabled = true, bool autoSize = false)
            => (SplitView)_node.Update(panes, autoSize, DefaultSize, default, RectangleAnchor.TopLeft, orientation, channel, enabled,
                1, false, false, null, null, null, out value, out bang, out _, out _);

        private string[] Step(out Spread<float> value, out bool bang, Spread<IElement?> panes, IChannel<Spread<float>>? channel = null,
            SplitOrientation orientation = SplitOrientation.Horizontal, bool enabled = true)
        {
            _sink.Clear();
            _reconciler.Update(Update(out value, out bang, panes, channel, orientation, enabled), Normalized);
            return _sink.Commands.ToArray();
        }

        private string[] Step(Spread<IElement?> panes, IChannel<Spread<float>>? channel = null) => Step(out _, out _, panes, channel);

        // EVENT_VALUE with an f32 array in logical pixels: u32 count, floats.
        private void UserDrags(params float[] sizes)
        {
            var b = new byte[4 + 4 * sizes.Length];
            BinaryPrimitives.WriteUInt32LittleEndian(b, (uint)sizes.Length);
            for (int i = 0; i < sizes.Length; i++)
                BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(4 + 4 * i), sizes[i]);
            _registry.Dispatch(new FeedbackRouterTests.Poll().Value(_handle, Protocol.ValueType.F32Array, b).Bytes);
        }

        private static string SetSizes(params float[] px) => "SET 1 Sizes f32array(" + string.Join(",", px.Select(v => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture))) + ")";

        private static string[] Sizes(string[] cmds) => cmds.Where(c => c.StartsWith("SET 1 Sizes ", StringComparison.Ordinal)).ToArray();

        private static int LastReparent(string[] cmds) => Array.FindLastIndex(cmds, c => c.StartsWith("REPARENT ", StringComparison.Ordinal));

        private static Spread<float> S(params float[] v) => Spread.Create(v);

        [Test]
        public void Defaults_TypeIdAndDescription()
        {
            var s = Update(out var value, out bool bang, Panes(2));
            Assert.That(s.Type, Is.EqualTo(ElementType.SplitView));
            Assert.That((ushort)ElementType.SplitView, Is.EqualTo(Protocol.ElementType.SplitView));
            Assert.That((ushort)ElementType.SplitView, Is.EqualTo((ushort)57));
            Assert.That((s.Orientation, s.Sizes.Count, s.Enabled, s.AutoSize), Is.EqualTo((SplitOrientation.Horizontal, 0, true, false)));
            Assert.That((value.Count, bang), Is.EqualTo((0, false)));
            Assert.That(s.Children, Has.Length.EqualTo(2));
            Assert.That(s.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
            var d = new SplitView();
            Assert.That((d.Orientation, d.Sizes.Count, d.Enabled, d.AutoSize), Is.EqualTo((SplitOrientation.Horizontal, 0, true, true)), "like QtNative");
            Assert.That((int)SplitOrientation.Horizontal, Is.EqualTo(1));
            Assert.That((int)SplitOrientation.Vertical, Is.EqualTo(2));
        }

        [Test]
        public void Reconciler_CreateSendsOnlyWhatDiffersFromTheDefaults()
        {
            var cmds = Step(Panes(2));
            Assert.That(cmds, Does.Contain("CREATE 1 SplitView"));
            Assert.That(cmds, Does.Contain("SET 1 AutoSize bool(0)"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Orientation ", StringComparison.Ordinal) || c.StartsWith("SET 1 Enabled ", StringComparison.Ordinal)), Is.Empty);
            Assert.That(Sizes(cmds), Is.Empty, "no sizes: Qt decides");
            Assert.That(cmds.Count(c => c.StartsWith("REPARENT ", StringComparison.Ordinal)), Is.EqualTo(3), "the view and two panes");
        }

        [Test]
        public void Reconciler_ChangeDetection_OrientationEnabled()
        {
            var panes = Panes(2);
            Step(panes);
            Assert.That(Step(panes), Is.Empty);
            Assert.That(Step(out _, out _, panes, null, SplitOrientation.Vertical, false), Is.EquivalentTo(new[] { "SET 1 Orientation i32(2)", "SET 1 Enabled bool(0)" }));
            Assert.That(Step(out _, out _, panes, null, SplitOrientation.Vertical, false), Is.Empty);
            Assert.That(Step(out _, out _, panes, null, SplitOrientation.Horizontal, true), Is.EquivalentTo(new[] { "SET 1 Orientation i32(1)", "SET 1 Enabled bool(1)" }));
        }

        [Test]
        public void Sizes_AreSentAfterThePanes_InLogicalPixels_NonPositiveBecomesZero()
        {
            var cmds = Step(Panes(3), Channel.Create(S(0.5f, 0, 1)));
            Assert.That(Sizes(cmds), Is.EqualTo(new[] { SetSizes(200, 0, 400) }));
            Assert.That(Array.IndexOf(cmds, SetSizes(200, 0, 400)), Is.GreaterThan(LastReparent(cmds)));

            var negative = Step(Panes(3), Channel.Create(S(0.25f, -1, 0.5f)));
            Assert.That(Sizes(negative), Is.EqualTo(new[] { SetSizes(100, 0, 200) }));
        }

        [Test]
        public void Sizes_ChangeFromThePatch_IsSentOnce()
        {
            var panes = Panes(2);
            var ch = Channel.Create(S(0.5f, 0.5f));
            Step(panes, ch);
            Assert.That(Step(panes, ch), Is.Empty);

            ch.Value = S(0.25f, 0.75f);
            var cmds = Step(out var value, out bool bang, panes, ch);
            Assert.That(Sizes(cmds), Is.EqualTo(new[] { SetSizes(100, 300) }));
            Assert.That((value.ToArray(), bang), Is.EqualTo((new[] { 0.25f, 0.75f }, false)));
            Assert.That(Step(panes, ch), Is.Empty);

            ch.Value = S(0.25f, 0.75f);
            Assert.That(Step(panes, ch), Is.Empty, "equal content is no change");

            ch.Value = Spread<float>.Empty;
            Assert.That(Sizes(Step(panes, ch)), Is.EqualTo(new[] { SetSizes() }), "empty gives all panes back to Qt");
            Assert.That(Step(panes, ch), Is.Empty);
        }

        [Test]
        public void PaneCountChange_ResendsTheSizesAfterThePanes()
        {
            var ch = Channel.Create(S(0.5f, 1));
            Step(Panes(2), ch);
            Assert.That(Step(Panes(2), ch), Is.Empty);

            var more = Step(Panes(3), ch);
            Assert.That(Sizes(more), Is.EqualTo(new[] { SetSizes(200, 400) }));
            Assert.That(Array.IndexOf(more, SetSizes(200, 400)), Is.GreaterThan(LastReparent(more)));
            Assert.That(Sizes(Step(Panes(1), ch)), Is.EqualTo(new[] { SetSizes(200, 400) }));
        }

        [Test]
        public void PaneCountChange_WithoutSizes_SendsNothing()
        {
            Step(Panes(2));
            Assert.That(Sizes(Step(Panes(3))), Is.Empty);
        }

        [Test]
        public void Sizes_FollowTheUnitScale()
        {
            var panes = Panes(2);
            var ch = Channel.Create(S(0.5f, 1));
            Step(panes, ch);
            _sink.Clear();
            _reconciler.Update(Update(out _, out _, panes, ch), new SpaceMapping(Space.Normalized, new Vector2(1000, 400), 1f)); // 200 per unit
            Assert.That(_sink.Commands.Where(c => c.StartsWith("SET 1 Sizes ", StringComparison.Ordinal)), Is.EqualTo(new[] { SetSizes(100, 200) }));
        }

        [Test]
        public void UserDrag_WritesChannelInUnits_AuthorQt_HasChanged_NoEchoAfterwards()
        {
            var panes = Panes(3);
            var ch = Channel.Create(S(0.5f, 0.5f, 0.5f));
            Step(panes, ch);

            UserDrags(100, 200, 400);
            var cmds = Step(out var value, out bool bang, panes, ch);
            Assert.That((value.ToArray(), bang), Is.EqualTo((new[] { 0.25f, 0.5f, 1f }, true)));
            Assert.That((ch.Value!.ToArray(), ch.LatestAuthor), Is.EqualTo((new[] { 0.25f, 0.5f, 1f }, "Qt")));
            Assert.That(Sizes(cmds), Is.EqualTo(new[] { SetSizes(100, 200, 400) }), "the same sizes go back to Qt, which never echoes a SET");

            cmds = Step(out value, out bang, panes, ch);
            Assert.That((value.ToArray(), bang), Is.EqualTo((new[] { 0.25f, 0.5f, 1f }, false)));
            Assert.That(cmds, Is.Empty);
        }

        [Test]
        public void UserDrag_IsConvertedWithTheMappingOfTheDispatch()
        {
            var panes = Panes(2);
            var ch = Channel.Create(Spread<float>.Empty);
            Step(panes, ch);
            _registry.Mapping = new SpaceMapping(Space.Normalized, new Vector2(1000, 400), 1f); // 200 per unit
            UserDrags(100, 300);
            Step(out var value, out _, panes, ch);
            Assert.That(value.ToArray(), Is.EqualTo(new[] { 0.5f, 1.5f }));
        }

        [Test]
        public void ConflictInTheSameFrame_UserWins()
        {
            var panes = Panes(2);
            var ch = Channel.Create(S(0.5f, 0.5f));
            Step(panes, ch);
            ch.Value = S(1, 1);
            UserDrags(200, 600);
            Step(out var value, out bool bang, panes, ch);
            Assert.That((value.ToArray(), bang, ch.LatestAuthor), Is.EqualTo((new[] { 0.5f, 1.5f }, true, "Qt")));
        }

        [Test]
        public void WithoutChannel_ValueFollowsTheUser()
        {
            var panes = Panes(2);
            Step(panes);
            UserDrags(400, 800);
            var cmds = Step(out var value, out bool bang, panes);
            Assert.That((value.ToArray(), bang), Is.EqualTo((new[] { 1f, 2f }, true)));
            Assert.That(Sizes(cmds), Is.EqualTo(new[] { SetSizes(400, 800) }));
            Step(out value, out bang, panes);
            Assert.That((value.ToArray(), bang), Is.EqualTo((new[] { 1f, 2f }, false)));
        }

        [Test]
        public void EmptyArrayFromQt_IsAnEmptyValue()
        {
            var panes = Panes(2);
            var ch = Channel.Create(S(0.5f, 0.5f));
            Step(panes, ch);
            UserDrags();
            Step(out var value, out bool bang, panes, ch);
            Assert.That((value.Count, bang, ch.Value!.Count), Is.EqualTo((0, true, 0)));
        }

        [Test]
        public void WrongValueType_IsDropped()
        {
            var panes = Panes(2);
            var ch = Channel.Create(S(0.5f, 0.5f));
            Step(panes, ch);
            var b = new byte[8];
            _registry.Dispatch(new FeedbackRouterTests.Poll().Value(_handle, Protocol.ValueType.Vec2, b).Bytes);
            Step(out var value, out bool bang, panes, ch);
            Assert.That((value.ToArray(), bang), Is.EqualTo((new[] { 0.5f, 0.5f }, false)));
        }

        [Test]
        public void TooShortArrayPayload_IsIgnoredByTheRouter()
        {
            // count says 3 floats, the record carries 1
            var b = new byte[8];
            BinaryPrimitives.WriteUInt32LittleEndian(b, 3);
            var result = _registry.Dispatch(new FeedbackRouterTests.Poll().Value(_handle, Protocol.ValueType.F32Array, b).Bytes);
            Assert.That((result.Applied, result.Ignored), Is.EqualTo((0, 1)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var panes = Panes(2);
            var ch = Channel.Create(S(0.5f, 0.5f));
            for (int i = 0; i < 100; i++) Update(out _, out _, panes, ch);
            Assert.That(Allocations.Fewest(() => Update(out _, out _, panes, ch)), Is.EqualTo(0));
        }
    }
}
