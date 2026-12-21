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
    /// <summary>ToolSeparator and MenuSeparator nodes: description, property diff, display only (no interaction).</summary>
    public class SeparatorNodeTests
    {
        private static readonly Vector2 ToolSize = new(0.1f, 0.4f);
        private static readonly Vector2 MenuSize = new(2, 0.1f);

        private static Reconciler NewReconciler(RecordingSink sink) => new(sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());

        private static ToolSeparator Tool(ToolSeparatorNode node, SeparatorOrientation orientation = SeparatorOrientation.Vertical, bool autoSize = true)
            => (ToolSeparator)node.Update(autoSize, ToolSize, default, RectangleAnchor.TopLeft, orientation, 1, false, false, null, null, null, out _, out _);

        private static MenuSeparator Menu(MenuSeparatorNode node, bool autoSize = true)
            => (MenuSeparator)node.Update(autoSize, MenuSize, default, RectangleAnchor.TopLeft, 1, false, false, null, null, null, out _, out _);

        [Test]
        public void ToolSeparator_Defaults_VerticalLikeQt()
        {
            using var node = new ToolSeparatorNode(new RecordingMessages().Errors);
            var s = Tool(node);
            Assert.That(s.Type, Is.EqualTo(ElementType.ToolSeparator));
            Assert.That((ushort)ElementType.ToolSeparator, Is.EqualTo(Protocol.ElementType.ToolSeparator));
            Assert.That((ushort)ElementType.ToolSeparator, Is.EqualTo((ushort)62));
            Assert.That((s.Orientation, s.AutoSize), Is.EqualTo((SeparatorOrientation.Vertical, true)));
            var raw = new ToolSeparator();
            Assert.That((raw.Orientation, raw.AutoSize), Is.EqualTo((SeparatorOrientation.Vertical, true)), "like QtNative (ORIENTATION 2)");
            Assert.That((int)SeparatorOrientation.Horizontal, Is.EqualTo(1));
            Assert.That((int)SeparatorOrientation.Vertical, Is.EqualTo(2));
            Assert.That(s.Interaction, Is.Null);
        }

        [Test]
        public void ToolSeparator_Orientation_ChangeDetection_AndOrientationSet()
        {
            using var node = new ToolSeparatorNode(new RecordingMessages().Errors);
            var sink = new RecordingSink();
            var rec = NewReconciler(sink);
            var a = Tool(node);
            Assert.That(Tool(node), Is.SameAs(a));

            rec.Update(a, SpaceMapping.Default);
            Assert.That(sink.Commands, Does.Contain("CREATE 1 ToolSeparator"));
            Assert.That(sink.Commands.Any(c => c.StartsWith("SET 1 Orientation ") || c.StartsWith("SET 1 AutoSize ")), Is.False, "QtNative's defaults are not sent");

            sink.Clear();
            rec.Update(Tool(node, SeparatorOrientation.Horizontal), SpaceMapping.Default);
            Assert.That(sink.Commands, Is.EqualTo(new[] { "SET 1 Orientation i32(1)" }));

            sink.Clear();
            rec.Update(Tool(node, SeparatorOrientation.Horizontal, autoSize: false), SpaceMapping.Default);
            Assert.That(sink.Commands, Is.EqualTo(new[] { "SET 1 AutoSize bool(0)" }));

            sink.Clear();
            rec.Update(Tool(node, SeparatorOrientation.Vertical, autoSize: false), SpaceMapping.Default);
            Assert.That(sink.Commands, Is.EqualTo(new[] { "SET 1 Orientation i32(2)" }));
        }

        [Test]
        public void MenuSeparator_Defaults_AndAutoSize()
        {
            using var node = new MenuSeparatorNode(new RecordingMessages().Errors);
            var a = Menu(node);
            Assert.That(a.Type, Is.EqualTo(ElementType.MenuSeparator));
            Assert.That((ushort)ElementType.MenuSeparator, Is.EqualTo(Protocol.ElementType.MenuSeparator));
            Assert.That((ushort)ElementType.MenuSeparator, Is.EqualTo((ushort)61));
            Assert.That(a.AutoSize, Is.True);
            Assert.That(new MenuSeparator().AutoSize, Is.True, "like QtNative");
            Assert.That(a.Interaction, Is.Null);
            Assert.That(Menu(node), Is.SameAs(a));

            var sink = new RecordingSink();
            var rec = NewReconciler(sink);
            rec.Update(a, SpaceMapping.Default);
            Assert.That(sink.Commands, Does.Contain("CREATE 1 MenuSeparator"));
            Assert.That(sink.Commands.Any(c => c.StartsWith("SET 1 AutoSize ")), Is.False);

            sink.Clear();
            rec.Update(Menu(node, autoSize: false), SpaceMapping.Default);
            Assert.That(sink.Commands, Is.EqualTo(new[] { "SET 1 AutoSize bool(0)" }));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            using var tool = new ToolSeparatorNode(new RecordingMessages().Errors);
            using var menu = new MenuSeparatorNode(new RecordingMessages().Errors);
            for (int i = 0; i < 100; i++)
            {
                Tool(tool);
                Menu(menu);
            }
            Assert.That(Allocations.Fewest(() => Tool(tool)), Is.EqualTo(0));
            Assert.That(Allocations.Fewest(() => Menu(menu)), Is.EqualTo(0));
        }
    }
}
