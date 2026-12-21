using System;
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
    /// <summary>Dial node: description, property diff (Wrap, Input Mode), value channel (f32), clamp and bound order.</summary>
    public class DialNodeTests
    {
        private static readonly Vector2 DefaultSize = new(1, 1);
        private DialNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new DialNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter();
            _handle = _registry.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private Dial Update(out float value, out bool bang, IChannel<float>? channel = null, Optional<float> min = default, Optional<float> max = default,
            float step = 0, bool wrap = false, DialInputMode inputMode = DialInputMode.Circular, bool enabled = true, bool autoSize = true)
            => (Dial)_node.Update(autoSize, DefaultSize, default, RectangleAnchor.Center, channel, min, max, step, wrap, inputMode, enabled,
                1, false, false, null, null, null, out value, out bang, out _, out _);

        private Dial Update(IChannel<float>? channel = null, Optional<float> min = default, Optional<float> max = default)
            => Update(out _, out _, channel, min, max);

        private string[] Frame(out float value, out bool bang, IChannel<float>? channel = null, Optional<float> min = default, Optional<float> max = default)
        {
            _sink.Clear();
            _reconciler.Update(Update(out value, out bang, channel, min, max), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private string[] Frame(IChannel<float>? channel = null, Optional<float> min = default, Optional<float> max = default)
            => Frame(out _, out _, channel, min, max);

        private void UserChanges(float value) => _registry.Dispatch(new FeedbackRouterTests.Poll().Value(_handle, Protocol.ValueType.F32, BitConverter.GetBytes(value)).Bytes);

        private static string SetValue(float v) => $"SET 1 Value f32({v.ToString("R", System.Globalization.CultureInfo.InvariantCulture)})";

        [Test]
        public void Defaults_ZeroToOne_Continuous_NoWrap_Circular()
        {
            var d = Update(out float value, out bool bang);
            Assert.That(d.Type, Is.EqualTo(ElementType.Dial));
            Assert.That((ushort)ElementType.Dial, Is.EqualTo(Protocol.ElementType.Dial));
            Assert.That((ushort)ElementType.Dial, Is.EqualTo((ushort)29));
            Assert.That((d.Value, d.Minimum, d.Maximum, d.Step, d.Wrap, d.InputMode, d.Enabled, d.AutoSize),
                Is.EqualTo((0f, 0f, 1f, 0f, false, DialInputMode.Circular, true, true)));
            Assert.That((value, bang), Is.EqualTo((0f, false)));
            Assert.That(d.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void InputModeValues_MatchTheProtocol()
        {
            Assert.That(((int)DialInputMode.Circular, (int)DialInputMode.Horizontal, (int)DialInputMode.Vertical), Is.EqualTo((0, 1, 2)));
            Assert.That((Protocol.PropertyId.Wrap, Protocol.PropertyId.InputMode), Is.EqualTo(((ushort)714, (ushort)715)));
        }

        [Test]
        public void Reconciler_SendsOnlyNonDefaults_ChangeDetection()
        {
            var cmds = Frame();
            Assert.That(cmds, Does.Contain("CREATE 1 Dial"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Wrap ", StringComparison.Ordinal) || c.StartsWith("SET 1 InputMode ", StringComparison.Ordinal)
                || c.StartsWith("SET 1 AutoSize ", StringComparison.Ordinal)), Is.Empty, "QtNative defaults are not sent");

            var a = Update();
            Assert.That(Update(), Is.SameAs(a));

            _sink.Clear();
            _reconciler.Update(Update(out _, out _, step: 0.25f, wrap: true, inputMode: DialInputMode.Vertical, enabled: false, autoSize: false), SpaceMapping.Default);
            Assert.That(_sink.Commands, Is.EquivalentTo(new[]
            {
                "SET 1 AutoSize bool(0)", "SET 1 Step f32(0.25)", "SET 1 Wrap bool(1)", "SET 1 InputMode i32(2)", "SET 1 Enabled bool(0)",
            }));
        }

        [Test]
        public void WrapAndInputMode_AreDiffedAlone()
        {
            _reconciler.Update(Update(out _, out _), SpaceMapping.Default);

            _sink.Clear();
            _reconciler.Update(Update(out _, out _, wrap: true), SpaceMapping.Default);
            Assert.That(_sink.Commands, Is.EqualTo(new[] { "SET 1 Wrap bool(1)" }));

            _sink.Clear();
            _reconciler.Update(Update(out _, out _, wrap: true, inputMode: DialInputMode.Horizontal), SpaceMapping.Default);
            Assert.That(_sink.Commands, Is.EqualTo(new[] { "SET 1 InputMode i32(1)" }));

            _sink.Clear();
            _reconciler.Update(Update(out _, out _, wrap: false, inputMode: DialInputMode.Circular), SpaceMapping.Default);
            Assert.That(_sink.Commands, Is.EquivalentTo(new[] { "SET 1 Wrap bool(0)", "SET 1 InputMode i32(0)" }));
        }

        [Test]
        public void StartValueFromPin_ThenSetFromPatch()
        {
            var ch = Channel.Create(0.5f);
            Assert.That(Frame(out float value, out bool bang, ch), Does.Contain(SetValue(0.5f)));
            Assert.That((value, bang), Is.EqualTo((0.5f, false)));
            Assert.That(Frame(ch).Where(c => c.StartsWith("SET", StringComparison.Ordinal)), Is.Empty);

            ch.Value = 0.25f;
            Assert.That(Frame(out value, out bang, ch), Is.EqualTo(new[] { SetValue(0.25f) }));
            Assert.That((value, bang), Is.EqualTo((0.25f, false)));
        }

        [Test]
        public void UserChange_WritesChannel_Bang_NoEchoAfterwards()
        {
            var ch = Channel.Create(0.5f);
            Frame(ch);

            UserChanges(0.75f);
            var cmds = Frame(out float value, out bool bang, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((0.75f, true, 0.75f, "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(0.75f) }));

            cmds = Frame(out value, out bang, ch);
            Assert.That((value, bang), Is.EqualTo((0.75f, false)));
            Assert.That(cmds, Is.Empty);
        }

        [Test]
        public void ConflictInTheSameFrame_UserWins()
        {
            var ch = Channel.Create(0.5f);
            Frame(ch);

            ch.Value = 0.1f;
            UserChanges(0.9f);
            Frame(out float value, out bool bang, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((0.9f, true, 0.9f, "Qt")));
        }

        [Test]
        public void Clamp_ShownOnly_BoundChangeResendsValueAfterTheBounds()
        {
            var ch = Channel.Create(5f);
            var cmds = Frame(out float value, out _, ch);
            Assert.That((value, ch.Value), Is.EqualTo((1f, 5f)), "clamped to the default 0…1, the channel keeps 5");
            Assert.That(cmds, Does.Contain(SetValue(1f)));

            cmds = Frame(out value, out _, ch, 0f, 10f);
            Assert.That(value, Is.EqualTo(5f));
            Assert.That(cmds, Is.EqualTo(new[] { "SET 1 Maximum f32(10)", SetValue(5f) }), "Maximum before Value");

            Frame(out value, out _, ch, 10f, 0f);
            Assert.That(value, Is.EqualTo(5f), "bounds in any order");
        }

        [Test]
        public void WithoutChannel_ValueFollowsTheUser()
        {
            Frame();
            UserChanges(0.3f);
            Frame(out float value, out bool bang);
            Assert.That((value, bang), Is.EqualTo((0.3f, true)));
            Frame(out value, out bang);
            Assert.That((value, bang), Is.EqualTo((0.3f, false)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var ch = Channel.Create(0.5f);
            for (int i = 0; i < 100; i++) { Update(ch); Update(); }
            Assert.That(Allocations.Fewest(() => Update(ch)), Is.EqualTo(0), "connected");
            Assert.That(Allocations.Fewest(() => Update()), Is.EqualTo(0), "unconnected");
        }
    }
}
