using System;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Mathematics;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>TabButton node: description and property diff (Text, Enabled, AutoSize); no events.</summary>
    public class TabButtonNodeTests
    {
        private static readonly Vector2 DefaultSize = new(1, 0.4f);
        private TabButtonNode _node = null!;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new TabButtonNode(new RecordingMessages().Errors);
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private TabButton Update(string text = "Tab", bool enabled = true, bool autoSize = true)
            => (TabButton)_node.Update(autoSize, DefaultSize, default, RectangleAnchor.TopLeft, text, enabled, 1, false, false, null, null, null, out _, out _);

        private string[] Frame(string text = "Tab", bool enabled = true, bool autoSize = true)
        {
            _sink.Clear();
            _reconciler.Update(Update(text, enabled, autoSize), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        [Test]
        public void Defaults()
        {
            var t = Update();
            Assert.That(t.Type, Is.EqualTo(ElementType.TabButton));
            Assert.That((ushort)ElementType.TabButton, Is.EqualTo(Protocol.ElementType.TabButton));
            Assert.That((ushort)ElementType.TabButton, Is.EqualTo((ushort)45));
            Assert.That((t.Text, t.Enabled, t.AutoSize), Is.EqualTo(("Tab", true, true)));
            var d = new TabButton();
            Assert.That((d.Text, d.Enabled, d.AutoSize), Is.EqualTo(("", true, true)), "like QtNative");
        }

        [Test]
        public void NullText_IsEmpty()
        {
            Assert.That(Update(null!).Text, Is.EqualTo(string.Empty));
        }

        [Test]
        public void Reconciler_ChangeDetection_OnlyChangedProps()
        {
            var cmds = Frame();
            Assert.That(cmds, Does.Contain("CREATE 1 TabButton"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Enabled ", StringComparison.Ordinal) || c.StartsWith("SET 1 AutoSize ", StringComparison.Ordinal)), Is.Empty);

            Assert.That(Update(), Is.SameAs(Update()));
            Assert.That(Frame(), Is.Empty);
            Assert.That(Frame("Home", enabled: false, autoSize: false), Is.EquivalentTo(new[]
            {
                "SET 1 AutoSize bool(0)", "SET 1 Text string(Home)", "SET 1 Enabled bool(0)",
            }));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            for (int i = 0; i < 100; i++) Update();
            Assert.That(Allocations.Fewest(() => Update()), Is.EqualTo(0));
        }
    }
}