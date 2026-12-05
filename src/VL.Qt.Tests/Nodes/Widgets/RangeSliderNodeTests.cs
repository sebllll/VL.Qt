using System;
using System.Buffers.Binary;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>RangeSlider node: description, vec2 value diff, From &lt;= To within the bounds, bound order and vec2 feedback.</summary>
    public class RangeSliderNodeTests
    {
        private static readonly Vector2 DefaultSize = new(2, 0.28f);
        private RangeSliderNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new RangeSliderNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter();
            _handle = _registry.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private RangeSlider Update(out Vector2 value, out bool bang, IChannel<Vector2>? channel = null, Optional<float> min = default, Optional<float> max = default,
            float step = 0, SliderOrientation orientation = SliderOrientation.Horizontal, bool enabled = true, bool autoSize = true)
            => (RangeSlider)_node.Update(autoSize, DefaultSize, default, RectangleAnchor.Center, channel, min, max, step, orientation, enabled,
                1, false, false, null, null, null, out value, out bang, out _, out _);

        private RangeSlider Update(IChannel<Vector2>? channel = null, Optional<float> min = default, Optional<float> max = default)
            => Update(out _, out _, channel, min, max);

        private string[] Frame(out Vector2 value, out bool bang, IChannel<Vector2>? channel = null, Optional<float> min = default, Optional<float> max = default)
        {
            _sink.Clear();
            _reconciler.Update(Update(out value, out bang, channel, min, max), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private string[] Frame(IChannel<Vector2>? channel = null, Optional<float> min = default, Optional<float> max = default)
            => Frame(out _, out _, channel, min, max);

        // EVENT_VALUE with a vec2: two f32.
        private void UserChanges(float from, float to)
        {
            var b = new byte[8];
            BinaryPrimitives.WriteSingleLittleEndian(b, from);
            BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(4), to);
            _registry.Dispatch(new FeedbackRouterTests.Poll().Value(_handle, Protocol.ValueType.Vec2, b).Bytes);
        }

        private static string F(float v) => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        private static string SetValue(float from, float to) => $"SET 1 Value vec2({F(from)},{F(to)})";

        [Test]
        public void Defaults_FullRange()
        {
            var s = Update(out Vector2 value, out bool bang);
            Assert.That(s.Type, Is.EqualTo(ElementType.RangeSlider));
            Assert.That((ushort)ElementType.RangeSlider, Is.EqualTo(Protocol.ElementType.RangeSlider));
            Assert.That((ushort)ElementType.RangeSlider, Is.EqualTo((ushort)30));
            Assert.That((s.Value, s.Minimum, s.Maximum, s.Step, s.Orientation, s.Enabled, s.AutoSize),
                Is.EqualTo((new Vector2(0, 1), 0f, 1f, 0f, SliderOrientation.Horizontal, true, true)));
            Assert.That((value, bang), Is.EqualTo((new Vector2(0, 1), false)));
            Assert.That(s.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void Reconciler_SendsOnlyNonDefaults_ChangeDetection()
        {
            var cmds = Frame();
            Assert.That(cmds, Does.Contain("CREATE 1 RangeSlider"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Value ", StringComparison.Ordinal) || c.StartsWith("SET 1 AutoSize ", StringComparison.Ordinal)),
                Is.Empty, "QtNative defaults (0…1, range 0…1) are not sent");

            var a = Update();
            Assert.That(Update(), Is.SameAs(a));

            _sink.Clear();
            _reconciler.Update(Update(out _, out _, step: 0.25f, orientation: SliderOrientation.Vertical, enabled: false, autoSize: false), SpaceMapping.Default);
            Assert.That(_sink.Commands, Is.EquivalentTo(new[]
            {
                "SET 1 AutoSize bool(0)", "SET 1 Step f32(0.25)", "SET 1 Orientation i32(2)", "SET 1 Enabled bool(0)",
            }));
        }

        [Test]
        public void StartValueFromPin_ThenBothHandlesInOneSet()
        {
            var ch = Channel.Create(new Vector2(0.25f, 0.75f));
            Assert.That(Frame(out Vector2 value, out bool bang, ch), Does.Contain(SetValue(0.25f, 0.75f)));
            Assert.That((value, bang), Is.EqualTo((new Vector2(0.25f, 0.75f), false)));
            Assert.That(Frame(ch).Where(c => c.StartsWith("SET", StringComparison.Ordinal)), Is.Empty);

            ch.Value = new Vector2(0.1f, 0.9f);
            Assert.That(Frame(out value, out bang, ch), Is.EqualTo(new[] { SetValue(0.1f, 0.9f) }));
            Assert.That((value, bang), Is.EqualTo((new Vector2(0.1f, 0.9f), false)), "a patch change is no Bang");

            // only one handle changes: still one vec2
            ch.Value = new Vector2(0.1f, 0.5f);
            Assert.That(Frame(ch), Is.EqualTo(new[] { SetValue(0.1f, 0.5f) }));
        }

        [Test]
        public void FromIsNeverAboveTo_AndBothAreInTheBounds()
        {
            var ch = Channel.Create(new Vector2(0.8f, 0.2f));
            var cmds = Frame(out Vector2 value, out _, ch);
            Assert.That(value, Is.EqualTo(new Vector2(0.2f, 0.2f)), "To first, then From not above To");
            Assert.That(ch.Value, Is.EqualTo(new Vector2(0.8f, 0.2f)), "the channel keeps the patch's value");
            Assert.That(cmds, Does.Contain(SetValue(0.2f, 0.2f)));

            ch.Value = new Vector2(-5, 7);
            Frame(out value, out _, ch);
            Assert.That(value, Is.EqualTo(new Vector2(0, 1)));

            ch.Value = new Vector2(-5, -3);
            Frame(out value, out _, ch);
            Assert.That(value, Is.EqualTo(new Vector2(0, 0)), "both below the minimum");

            ch.Value = new Vector2(3, 4);
            Frame(out value, out _, ch);
            Assert.That(value, Is.EqualTo(new Vector2(1, 1)), "both above the maximum");
        }

        [Test]
        public void Clamp_ReturnsTheRangeAsQtShowsIt()
        {
            Assert.That(RangeSliderNode.Clamp(new Vector2(0.2f, 0.6f), 0, 1), Is.EqualTo(new Vector2(0.2f, 0.6f)));
            Assert.That(RangeSliderNode.Clamp(new Vector2(0.6f, 0.2f), 0, 1), Is.EqualTo(new Vector2(0.2f, 0.2f)));
            Assert.That(RangeSliderNode.Clamp(new Vector2(-1, 2), 0, 1), Is.EqualTo(new Vector2(0, 1)));
            Assert.That(RangeSliderNode.Clamp(new Vector2(2, 8), 10, 0), Is.EqualTo(new Vector2(2, 8)), "bounds in any order");
            Assert.That(RangeSliderNode.Clamp(new Vector2(0, 100), 10, 0), Is.EqualTo(new Vector2(0, 10)));
        }

        [Test]
        public void BoundChange_ResendsValueAfterTheBounds_AsVec2()
        {
            var ch = Channel.Create(new Vector2(20, 80));
            Frame(out _, out _, ch, 0f, 100f);

            var cmds = Frame(out Vector2 value, out _, ch, 0f, 50f);
            Assert.That(value, Is.EqualTo(new Vector2(20, 50)));
            Assert.That(cmds, Is.EqualTo(new[] { "SET 1 Maximum f32(50)", SetValue(20, 50) }), "Maximum before Value");

            // widened again: the channel's 80 shows again
            cmds = Frame(out value, out _, ch, 0f, 100f);
            Assert.That(value, Is.EqualTo(new Vector2(20, 80)));
            Assert.That(cmds, Is.EqualTo(new[] { "SET 1 Maximum f32(100)", SetValue(20, 80) }));

            // a bound change resends Value even if it stayed the same
            cmds = Frame(out value, out _, ch, -10f, 100f);
            Assert.That(cmds, Is.EqualTo(new[] { "SET 1 Minimum f32(-10)", SetValue(20, 80) }));
        }

        [Test]
        public void BoundsAreSentBeforeValue_InTheFirstFrame()
        {
            var ch = Channel.Create(new Vector2(-2, 7));
            var cmds = Frame(out Vector2 value, out _, ch, -10f, 10f);
            Assert.That(value, Is.EqualTo(new Vector2(-2, 7)));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Minimum ", StringComparison.Ordinal) || c.StartsWith("SET 1 Maximum ", StringComparison.Ordinal)
                    || c.StartsWith("SET 1 Value ", StringComparison.Ordinal)),
                Is.EqualTo(new[] { "SET 1 Minimum f32(-10)", "SET 1 Maximum f32(10)", SetValue(-2, 7) }));
        }

        [Test]
        public void UserChange_Vec2Feedback_WritesChannel_Bang_NoEchoAfterwards()
        {
            var ch = Channel.Create(new Vector2(0.25f, 0.75f));
            Frame(ch);

            UserChanges(0.3f, 0.6f);
            var cmds = Frame(out Vector2 value, out bool bang, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((new Vector2(0.3f, 0.6f), true, new Vector2(0.3f, 0.6f), "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(0.3f, 0.6f) }), "no-op in Qt, repairs a stale SET");

            cmds = Frame(out value, out bang, ch);
            Assert.That((value, bang), Is.EqualTo((new Vector2(0.3f, 0.6f), false)));
            Assert.That(cmds, Is.Empty, "the channel write of Qt is not seen as a patch change");
        }

        [Test]
        public void ConflictInTheSameFrame_UserWins()
        {
            var ch = Channel.Create(new Vector2(0.25f, 0.75f));
            Frame(ch);

            ch.Value = new Vector2(0.1f, 0.2f);
            UserChanges(0.4f, 0.9f);
            var cmds = Frame(out Vector2 value, out bool bang, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((new Vector2(0.4f, 0.9f), true, new Vector2(0.4f, 0.9f), "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(0.4f, 0.9f) }));
        }

        [Test]
        public void WithoutChannel_ValueFollowsTheUser()
        {
            Frame();
            UserChanges(0.2f, 0.4f);
            Frame(out Vector2 value, out bool bang);
            Assert.That((value, bang), Is.EqualTo((new Vector2(0.2f, 0.4f), true)));
            Frame(out value, out bang);
            Assert.That((value, bang), Is.EqualTo((new Vector2(0.2f, 0.4f), false)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var ch = Channel.Create(new Vector2(0.25f, 0.75f));
            for (int i = 0; i < 100; i++) { Update(ch); Update(); }
            Assert.That(Allocations.Fewest(() => Update(ch)), Is.EqualTo(0), "connected");
            Assert.That(Allocations.Fewest(() => Update()), Is.EqualTo(0), "unconnected");
        }
    }
}
