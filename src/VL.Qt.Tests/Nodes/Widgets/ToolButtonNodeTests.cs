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
using VL.Qt.Tests.Support;
using VL.Qt.Wire;

namespace VL.Qt.Tests.Nodes.Widgets
{
    using Interaction = VL.Qt.Elements.Interaction;

    /// <summary>ToolButton node: description, property diff and clicks, like the Button node.</summary>
    public class ToolButtonNodeTests
    {
        private static readonly Vector2 DefaultSize = new(1f, 0.4f);
        private ToolButtonNode _node = null!;

        [SetUp]
        public void SetUp() => _node = new ToolButtonNode(new RecordingMessages().Errors);

        [TearDown]
        public void TearDown() => _node.Dispose();

        // Pin defaults as declared on Update.
        private ToolButton Update(out bool bang, string text = "ToolButton", bool enabled = true, bool autoRepeat = false, bool autoSize = true,
            IChannel<Unit>? onClick = null, Interaction? interaction = null)
            => (ToolButton)_node.Update(autoSize, DefaultSize, default, RectangleAnchor.Center, onClick, text, enabled, autoRepeat,
                1, false, false, interaction, null, null, out bang, out _, out _);

        private ToolButton Update(string text = "ToolButton", bool enabled = true, bool autoRepeat = false, bool autoSize = true)
            => Update(out _, text, enabled, autoRepeat, autoSize);

        [Test]
        public void Defaults()
        {
            var b = Update();
            Assert.That(b.Type, Is.EqualTo(ElementType.ToolButton));
            Assert.That((ushort)ElementType.ToolButton, Is.EqualTo(Protocol.ElementType.ToolButton));
            Assert.That(b, Is.InstanceOf<ButtonBase>());
            Assert.That((b.Text, b.Enabled, b.AutoRepeat, b.AutoSize), Is.EqualTo(("ToolButton", true, false, true)));
            Assert.That(b.Interaction, Is.Null);
            Assert.That(b.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void Props_ChangeDetection()
        {
            var a = Update();
            Assert.That(Update(), Is.SameAs(a));
            var b = Update(text: "OK", enabled: false, autoRepeat: true, autoSize: false);
            Assert.That(b, Is.Not.SameAs(a));
            Assert.That((b.Text, b.Enabled, b.AutoRepeat, b.AutoSize), Is.EqualTo(("OK", false, true, false)));
            Assert.That(Update(text: null!).Text, Is.Empty, "null text → empty");
        }

        [Test]
        public void Reconciler_SendsTypeAndChangedProps()
        {
            var sink = new RecordingSink();
            var rec = new Reconciler(sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
            rec.Update(Update(), SpaceMapping.Default);
            Assert.That(sink.Commands, Does.Contain("CREATE 1 ToolButton"));
            Assert.That(sink.Commands, Does.Contain("SET 1 Text string(ToolButton)"));
            Assert.That(sink.Commands.Any(c => c.StartsWith("SET 1 Enabled ") || c.StartsWith("SET 1 AutoRepeat ")
                || c.StartsWith("SET 1 AutoSize ")), Is.False, "Qt defaults are not sent");
            Assert.That(sink.Commands.Single(c => c.StartsWith("BIND 1 ")), Does.Match(@"^BIND 1 \d+$"), "BIND carries only id and feedback id");

            sink.Clear();
            rec.Update(Update(text: "OK", enabled: false, autoRepeat: true, autoSize: false), SpaceMapping.Default);
            Assert.That(sink.Commands, Is.EquivalentTo(new[]
            {
                "SET 1 AutoSize bool(0)", "SET 1 Text string(OK)", "SET 1 Enabled bool(0)", "SET 1 AutoRepeat bool(1)",
            }));
        }

        [Test]
        public void Bang_OneUpdatePerClickBatch()
        {
            Update(out bool bang);
            Assert.That(bang, Is.False);
            _node.Core.Feedback[0].PendingClicks = 2;
            Update(out bang);
            Assert.That(bang, Is.True);
            Update(out bang);
            Assert.That(bang, Is.False, "true for exactly one Update");
        }

        [Test]
        public void OnClick_OneValuePerClick_NoInteractionNeeded()
        {
            var clicked = Channel.Create(Unit.Default);
            int clicks = 0;
            using var c = clicked.Subscribe(_ => clicks++);
            clicks = 0; // ignore the replay on subscribe

            var b = Update(out _, onClick: clicked);
            Assert.That(b.Interaction, Is.Null, "clicks come from Qt clicked, no handler");

            _node.Core.Feedback[0].PendingClicks = 3;
            Update(out bool bang, onClick: clicked);
            Assert.That(clicks, Is.EqualTo(3));
            Assert.That(bang, Is.True);
            Assert.That(clicked.LatestAuthor, Is.EqualTo("Qt"));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var clicked = Channel.Create(Unit.Default);
            for (int i = 0; i < 100; i++) Update(out _, onClick: clicked);
            Assert.That(Allocations.Fewest(() => Update(out _, onClick: clicked)), Is.EqualTo(0));
        }
    }
}
