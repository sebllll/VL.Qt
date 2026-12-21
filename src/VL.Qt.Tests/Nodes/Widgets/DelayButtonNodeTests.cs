using System;
using System.Linq;
using System.Reactive;
using NUnit.Framework;
using Stride.Core.Mathematics;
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
    /// <summary>DelayButton node: description, property diff (Delay), activations as Bang / On Activated and Progress.</summary>
    public class DelayButtonNodeTests
    {
        private static readonly Vector2 DefaultSize = new(1, 0.4f);
        private DelayButtonNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new DelayButtonNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter();
            _handle = _registry.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        // Pin defaults as declared on Update.
        private DelayButton Update(out bool bang, out float progress, string text = "DelayButton", float delay = 0.3f,
            bool enabled = true, bool autoSize = true, IChannel<Unit>? onActivated = null)
            => (DelayButton)_node.Update(autoSize, DefaultSize, default, RectangleAnchor.Center, onActivated, text, delay, enabled,
                1, false, false, null, null, null, out bang, out progress, out _, out _);

        private DelayButton Update(string text = "DelayButton", float delay = 0.3f, bool enabled = true, bool autoSize = true)
            => Update(out _, out _, text, delay, enabled, autoSize);

        private string[] Frame(string text = "DelayButton", float delay = 0.3f)
        {
            _sink.Clear();
            _reconciler.Update(Update(text, delay), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private void Activated(uint times = 1) => _registry.Dispatch(new FeedbackRouterTests.Poll().Click(_handle, times).Bytes);

        private void Progress(float p) => _registry.Dispatch(new FeedbackRouterTests.Poll().Value(_handle, Protocol.ValueType.F32, BitConverter.GetBytes(p)).Bytes);

        [Test]
        public void Defaults()
        {
            var d = Update(out bool bang, out float progress);
            Assert.That(d.Type, Is.EqualTo(ElementType.DelayButton));
            Assert.That((ushort)ElementType.DelayButton, Is.EqualTo(Protocol.ElementType.DelayButton));
            Assert.That((d.Text, d.Delay, d.Enabled, d.AutoSize), Is.EqualTo(("DelayButton", 0.3f, true, true)));
            Assert.That((bang, progress), Is.EqualTo((false, 0f)));
            Assert.That(d.Interaction, Is.Null);
            Assert.That(d.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void Props_ChangeDetection()
        {
            var a = Update();
            Assert.That(Update(), Is.SameAs(a));
            var b = Update(text: "Hold", delay: 1.5f, enabled: false, autoSize: false);
            Assert.That(b, Is.Not.SameAs(a));
            Assert.That((b.Text, b.Delay, b.Enabled, b.AutoSize), Is.EqualTo(("Hold", 1.5f, false, false)));
            Assert.That(Update(text: null!).Text, Is.Empty, "null text → empty");
            Assert.That(Update(delay: -1).Delay, Is.EqualTo(0f), "a negative delay counts as 0");
        }

        [Test]
        public void Reconciler_DelayOnlyWhenItDiffersFromTheDefault()
        {
            var cmds = Frame();
            Assert.That(cmds, Does.Contain("CREATE 1 DelayButton"));
            Assert.That(cmds, Does.Contain("SET 1 Text string(DelayButton)"));
            Assert.That(cmds.Any(c => c.StartsWith("SET 1 Delay ") || c.StartsWith("SET 1 Enabled ") || c.StartsWith("SET 1 AutoSize ")),
                Is.False, "QtNative defaults (delay 0.3 s) are not sent");

            Assert.That(Frame(), Is.Empty, "unchanged: nothing");
            Assert.That(Frame(delay: 1.5f), Is.EqualTo(new[] { "SET 1 Delay f32(1.5)" }), "seconds, not converted to units");
            Assert.That(Frame(delay: 1.5f), Is.Empty);
            Assert.That(Frame(delay: 0.3f), Is.EqualTo(new[] { "SET 1 Delay f32(0.3)" }), "back to the default is sent once");

            _sink.Clear();
            _reconciler.Update(Update(text: "Hold", enabled: false, autoSize: false), SpaceMapping.Default);
            Assert.That(_sink.Commands, Is.EquivalentTo(new[] { "SET 1 AutoSize bool(0)", "SET 1 Text string(Hold)", "SET 1 Enabled bool(0)" }));
        }

        [Test]
        public void FirstFrame_NonDefaultDelay_IsSent()
        {
            Assert.That(Frame(delay: 2f), Does.Contain("SET 1 Delay f32(2)"));
        }

        [Test]
        public void Activation_Bang_OneUpdatePerBatch_OnActivatedChannel()
        {
            var activated = Channel.Create(Unit.Default);
            int count = 0;
            using var c = activated.Subscribe(_ => count++);
            count = 0; // ignore the replay on subscribe

            var d = Update(out bool bang, out _, onActivated: activated);
            Assert.That(bang, Is.False);
            Assert.That(d.Interaction, Is.Null, "activations come from the button itself, no handler");

            Activated(2);
            Update(out bang, out _, onActivated: activated);
            Assert.That((bang, count, activated.LatestAuthor), Is.EqualTo((true, 2, "Qt")));
            Update(out bang, out _, onActivated: activated);
            Assert.That((bang, count), Is.EqualTo((false, 2)), "true for exactly one Update");
        }

        [Test]
        public void Activation_WithoutChannel_StillBangs()
        {
            Activated();
            Update(out bool bang, out _);
            Assert.That(bang, Is.True);
        }

        [Test]
        public void Progress_FromEventValueF32_LastOfTheFrameCounts_KeptUntilNext()
        {
            Update(out _, out float progress);
            Assert.That(progress, Is.EqualTo(0f));

            Progress(0.25f);
            Progress(0.5f);
            Update(out _, out progress);
            Assert.That(progress, Is.EqualTo(0.5f));

            Update(out _, out progress);
            Assert.That(progress, Is.EqualTo(0.5f), "no new event: the last value stays");

            Progress(0f); // released, runs back to 0
            Update(out _, out progress);
            Assert.That(progress, Is.EqualTo(0f));
        }

        [Test]
        public void ActivationAndProgressInOneFrame()
        {
            Progress(1f);
            Activated();
            Update(out bool bang, out float progress);
            Assert.That((bang, progress), Is.EqualTo((true, 1f)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var activated = Channel.Create(Unit.Default);
            for (int i = 0; i < 100; i++) Update(out _, out _, onActivated: activated);
            Assert.That(Allocations.Fewest(() => Update(out _, out _, onActivated: activated)), Is.EqualTo(0));
        }
    }
}
