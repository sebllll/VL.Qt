using System;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Mathematics;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>BusyIndicator node: description, defaults (running) and property diff.</summary>
    public class BusyIndicatorNodeTests
    {
        private static readonly Vector2 DefaultSize = new(0.64f, 0.64f);
        private BusyIndicatorNode _node = null!;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new BusyIndicatorNode(new RecordingMessages().Errors);
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private BusyIndicator Update(bool running = true, bool enabled = true, bool autoSize = true)
            => (BusyIndicator)_node.Update(autoSize, DefaultSize, default, RectangleAnchor.TopLeft, running, enabled, 1, false, false, null, null, null, out _, out _);

        private string[] Frame(bool running = true, bool enabled = true, bool autoSize = true)
        {
            _sink.Clear();
            _reconciler.Update(Update(running, enabled, autoSize), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        [Test]
        public void Defaults_Running()
        {
            var b = Update();
            Assert.That(b.Type, Is.EqualTo(ElementType.BusyIndicator));
            Assert.That((ushort)ElementType.BusyIndicator, Is.EqualTo(Protocol.ElementType.BusyIndicator));
            Assert.That((ushort)ElementType.BusyIndicator, Is.EqualTo((ushort)42));
            Assert.That((b.Running, b.Enabled, b.AutoSize), Is.EqualTo((true, true, true)));
            Assert.That(new BusyIndicator().Running, Is.True, "like QtNative");
            Assert.That(b.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void Reconciler_SendsOnlyNonDefaults_ChangeDetection()
        {
            var cmds = Frame();
            Assert.That(cmds, Does.Contain("CREATE 1 BusyIndicator"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 ", StringComparison.Ordinal) && !c.StartsWith("SET 1 Size ", StringComparison.Ordinal)), Is.Empty,
                "QtNative defaults are not sent");

            var a = Update();
            Assert.That(Update(), Is.SameAs(a));
            Assert.That(Frame(), Is.Empty);

            Assert.That(Frame(false, false, false), Is.EquivalentTo(new[] { "SET 1 AutoSize bool(0)", "SET 1 Running bool(0)", "SET 1 Enabled bool(0)" }));
            Assert.That(Frame(true, false, false), Is.EqualTo(new[] { "SET 1 Running bool(1)" }));
        }

        [Test]
        public void NotRunning_IsSentInTheFirstFrame()
        {
            Assert.That(Frame(running: false), Does.Contain("SET 1 Running bool(0)"));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            for (int i = 0; i < 100; i++) { Update(); Update(false); }
            Assert.That(Allocations.Fewest(() => Update()), Is.EqualTo(0));
        }
    }
}
