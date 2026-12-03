using System;
using System.Globalization;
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
    /// <summary>ProgressBar node: description, property diff (From/To before Value, Value after a bound change), indeterminate and no events.</summary>
    public class ProgressBarNodeTests
    {
        private static readonly Vector2 DefaultSize = new(2, 0.12f);
        private ProgressBarNode _node = null!;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new ProgressBarNode(new RecordingMessages().Errors);
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private ProgressBar Update(float value = 0, float from = 0, float to = 1, bool indeterminate = false, bool enabled = true, bool autoSize = true)
            => (ProgressBar)_node.Update(autoSize, DefaultSize, default, RectangleAnchor.TopLeft, value, from, to, indeterminate, enabled,
                1, false, false, null, null, null, out _, out _);

        private string[] Frame(float value = 0, float from = 0, float to = 1, bool indeterminate = false, bool enabled = true, bool autoSize = true)
        {
            _sink.Clear();
            _reconciler.Update(Update(value, from, to, indeterminate, enabled, autoSize), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private static string SetValue(float v) => $"SET 1 Value f32({v.ToString("R", CultureInfo.InvariantCulture)})";

        [Test]
        public void Defaults_ZeroToOne_Determinate()
        {
            var p = Update();
            Assert.That(p.Type, Is.EqualTo(ElementType.ProgressBar));
            Assert.That((ushort)ElementType.ProgressBar, Is.EqualTo(Protocol.ElementType.ProgressBar));
            Assert.That((ushort)ElementType.ProgressBar, Is.EqualTo((ushort)41));
            Assert.That((p.Value, p.From, p.To, p.Indeterminate, p.Enabled, p.AutoSize), Is.EqualTo((0f, 0f, 1f, false, true, true)));
            var d = new ProgressBar();
            Assert.That((d.Value, d.From, d.To, d.Indeterminate, d.Enabled, d.AutoSize), Is.EqualTo((0f, 0f, 1f, false, true, true)), "like QtNative");
            Assert.That(p.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void Reconciler_SendsOnlyNonDefaults_ChangeDetection()
        {
            var cmds = Frame();
            Assert.That(cmds, Does.Contain("CREATE 1 ProgressBar"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 ", StringComparison.Ordinal) && !c.StartsWith("SET 1 Size ", StringComparison.Ordinal)), Is.Empty,
                "QtNative defaults are not sent");

            var a = Update(0.5f);
            Assert.That(Update(0.5f), Is.SameAs(a));

            Frame(0.5f);
            Assert.That(Frame(0.5f), Is.Empty);

            Assert.That(Frame(0.5f, indeterminate: true, enabled: false, autoSize: false), Is.EquivalentTo(new[]
            {
                "SET 1 AutoSize bool(0)", "SET 1 Indeterminate bool(1)", "SET 1 Enabled bool(0)",
            }));
            Assert.That(Frame(0.5f), Is.EquivalentTo(new[]
            {
                "SET 1 AutoSize bool(1)", "SET 1 Indeterminate bool(0)", "SET 1 Enabled bool(1)",
            }));
        }

        [Test]
        public void Value_IsSentOnChange_NotClamped()
        {
            Frame(0.25f);
            Assert.That(Frame(0.75f), Is.EqualTo(new[] { SetValue(0.75f) }));
            Assert.That(Frame(7f), Is.EqualTo(new[] { SetValue(7f) }), "QtNative clamps, the node does not");
            Assert.That(Frame(7f), Is.Empty);
        }

        [Test]
        public void BoundsAreSentBeforeValue_InTheFirstFrame()
        {
            var cmds = Frame(30f, -10f, 100f);
            var sets = cmds.Where(c => c.StartsWith("SET 1 Minimum ", StringComparison.Ordinal) || c.StartsWith("SET 1 Maximum ", StringComparison.Ordinal)
                || c.StartsWith("SET 1 Value ", StringComparison.Ordinal)).ToArray();
            Assert.That(sets, Is.EqualTo(new[] { "SET 1 Minimum f32(-10)", "SET 1 Maximum f32(100)", SetValue(30f) }));
        }

        [Test]
        public void BoundChange_ResendsValueAfterTheBounds()
        {
            Frame(5f, 0f, 10f);
            Assert.That(Frame(5f, 0f, 20f), Is.EqualTo(new[] { "SET 1 Maximum f32(20)", SetValue(5f) }), "Value stayed, but follows Maximum");
            Assert.That(Frame(5f, -1f, 20f), Is.EqualTo(new[] { "SET 1 Minimum f32(-1)", SetValue(5f) }));
            Assert.That(Frame(6f, -2f, 30f), Is.EqualTo(new[] { "SET 1 Minimum f32(-2)", "SET 1 Maximum f32(30)", SetValue(6f) }), "one VALUE for all changes");
        }

        [Test]
        public void ProgressBar_SendsNoEvents()
        {
            Frame(0.5f);
            Assert.That(_node.Core.Feedback.TakeValue<float>(out _), Is.False);
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            for (int i = 0; i < 100; i++) { Update(0.5f); Update(0.5f, 0, 2); }
            Assert.That(Allocations.Fewest(() => Update(0.5f)), Is.EqualTo(0));
        }
    }
}
