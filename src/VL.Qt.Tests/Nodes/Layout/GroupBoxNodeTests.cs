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
    /// <summary>GroupBox node: description, type id, Title / Padding / Enabled / AutoSize diff, children.</summary>
    public class GroupBoxNodeTests
    {
        private static readonly Vector2 DefaultSize = new(4, 3);
        private static readonly Spread<IElement?> Content = Spread.Create<IElement?>(new Rectangle(), new Rectangle());
        private GroupBoxNode _node = null!;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new GroupBoxNode(new RecordingMessages().Errors);
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private GroupBox Update(string title = "Group", Optional<float> padding = default, bool enabled = true, bool autoSize = false)
            => (GroupBox)_node.Update(Content, autoSize, DefaultSize, default, RectangleAnchor.TopLeft, title, padding, enabled, 1, false, false, null, null, null, out _, out _);

        private string[] Step(string title = "Group", Optional<float> padding = default, bool enabled = true, bool autoSize = false)
        {
            _sink.Clear();
            _reconciler.Update(Update(title, padding, enabled, autoSize), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        [Test]
        public void Defaults_TypeIdAndDescription()
        {
            var g = Update();
            Assert.That(g.Type, Is.EqualTo(ElementType.GroupBox));
            Assert.That((ushort)ElementType.GroupBox, Is.EqualTo(Protocol.ElementType.GroupBox));
            Assert.That((ushort)ElementType.GroupBox, Is.EqualTo((ushort)54));
            Assert.That((g.Title, g.Padding.HasValue, g.Enabled, g.AutoSize), Is.EqualTo(("Group", false, true, false)));
            Assert.That(g.Children, Has.Length.EqualTo(2));
            var d = new GroupBox();
            Assert.That((d.Title, d.Padding.HasValue, d.Enabled, d.AutoSize), Is.EqualTo(("", false, true, true)), "like QtNative");
        }

        [Test]
        public void Title_NullBecomesEmpty()
            => Assert.That(Update(null!).Title, Is.EqualTo(""));

        [Test]
        public void Reconciler_CreateSendsTitleAndAutoSize_NotTheDefaults()
        {
            var cmds = Step();
            Assert.That(cmds, Does.Contain("CREATE 1 GroupBox"));
            Assert.That(cmds, Does.Contain("SET 1 Title string(Group)"));
            Assert.That(cmds, Does.Contain("SET 1 AutoSize bool(0)"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Padding ", StringComparison.Ordinal) || c.StartsWith("SET 1 Enabled ", StringComparison.Ordinal)), Is.Empty);
            Assert.That(cmds.Count(c => c.StartsWith("REPARENT ", StringComparison.Ordinal)), Is.EqualTo(3));
            Assert.That(Step(title: ""), Is.EqualTo(new[] { "SET 1 Title string()" }));
        }

        [Test]
        public void Reconciler_ChangeDetection_TitlePaddingEnabled()
        {
            Step();
            Assert.That(Step(), Is.Empty);
            Assert.That(Step("Settings"), Is.EqualTo(new[] { "SET 1 Title string(Settings)" }));
            Assert.That(Step("Settings"), Is.Empty);
            Assert.That(Step("Settings", 0.25f), Is.EqualTo(new[] { "SET 1 Padding f32(25)" }));
            Assert.That(Step("Settings", 0.25f, false), Is.EqualTo(new[] { "SET 1 Enabled bool(0)" }));
            Assert.That(Step("Settings", default, false), Is.EqualTo(new[] { "SET 1 Padding f32(-1)" }));
            Assert.That(Step("Settings", default, true, true), Is.EquivalentTo(new[] { "SET 1 Enabled bool(1)", "SET 1 AutoSize bool(1)" }));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            for (int i = 0; i < 100; i++) Update();
            Assert.That(Allocations.Fewest(() => Update()), Is.EqualTo(0));
        }
    }
}
