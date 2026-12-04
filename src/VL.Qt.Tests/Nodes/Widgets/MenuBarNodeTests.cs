using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>MenuBar node: description, property diff, children are its menus, Spectral variant.</summary>
    public class MenuBarNodeTests
    {
        private static readonly Vector2 DefaultSize = new(4, 0.4f);
        private MenuBarNode _node = null!;

        [SetUp]
        public void SetUp() => _node = new MenuBarNode(new RecordingMessages().Errors);

        [TearDown]
        public void TearDown() => _node.Dispose();

        private MenuBar Update(Spread<IElement?>? children = null, bool enabled = true, bool autoSize = true)
            => (MenuBar)_node.Update(children ?? Spread.Create<IElement?>(new Menu { Title = "File" }), autoSize, DefaultSize, default, RectangleAnchor.TopLeft, enabled,
                1, false, false, null, null, null, out _, out _);

        [Test]
        public void Defaults()
        {
            var b = Update();
            Assert.That(b.Type, Is.EqualTo(ElementType.MenuBar));
            Assert.That((ushort)ElementType.MenuBar, Is.EqualTo(Protocol.ElementType.MenuBar));
            Assert.That((ushort)ElementType.MenuBar, Is.EqualTo((ushort)60));
            Assert.That((b.Enabled, b.AutoSize), Is.EqualTo((true, true)));
            Assert.That(b.Children.Length, Is.EqualTo(1));
            var raw = new MenuBar();
            Assert.That((raw.Enabled, raw.AutoSize), Is.EqualTo((true, true)), "like QtNative");
            Assert.That(b.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void Props_ChangeDetection()
        {
            var children = Spread.Create<IElement?>(new Menu { Title = "File" });
            var a = Update(children);
            Assert.That(Update(children), Is.SameAs(a));
            var b = Update(children, enabled: false, autoSize: false);
            Assert.That(b, Is.Not.SameAs(a));
            Assert.That((b.Enabled, b.AutoSize), Is.EqualTo((false, false)));
        }

        [Test]
        public void Children_AreItsMenus_UnconnectedAreSkipped()
        {
            var file = new Menu { Title = "File" };
            var edit = new Menu { Title = "Edit" };
            var b = Update(Spread.Create<IElement?>(file, null, edit));
            Assert.That(b.Children, Is.EqualTo(new Element[] { file, edit }));
        }

        [Test]
        public void Reconciler_SendsTypeChildrenAndChangedProps()
        {
            var sink = new RecordingSink();
            var rec = new Reconciler(sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
            var children = Spread.Create<IElement?>(new Menu { Title = "File" });
            rec.Update(Update(children), SpaceMapping.Default);
            Assert.That(sink.Commands, Does.Contain("CREATE 1 MenuBar"));
            Assert.That(sink.Commands.Any(c => c.StartsWith("CREATE ") && c.EndsWith(" Menu")), Is.True);
            Assert.That(sink.Commands, Does.Contain("SET 2 Title string(File)"));
            Assert.That(sink.Commands.Any(c => c.StartsWith("SET 1 Enabled ") || c.StartsWith("SET 1 AutoSize ")), Is.False, "QtNative's defaults are not sent");

            sink.Clear();
            rec.Update(Update(children), SpaceMapping.Default);
            Assert.That(sink.Commands, Is.Empty);

            rec.Update(Update(children, enabled: false, autoSize: false), SpaceMapping.Default);
            Assert.That(sink.Commands, Is.EquivalentTo(new[] { "SET 1 AutoSize bool(0)", "SET 1 Enabled bool(0)" }));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var children = Spread.Create<IElement?>(new Menu { Title = "File" });
            for (int i = 0; i < 100; i++) Update(children);
            Assert.That(Allocations.Fewest(() => Update(children)), Is.EqualTo(0));
        }

        [Test]
        public void Spectral_SpreadChildren_AndPins()
        {
            var a = new Menu { Title = "File" };
            var b = new Menu { Title = "Edit" };
            using var n = new MenuBarSpectralNode(UnexpectedMessages.Store());
            var bar = (MenuBar)n.Update(Spread.Create<IElement?>(a, null, b), false, new Vector2(6, 1), Matrix.Identity, RectangleAnchor.BottomRight, false,
                0.5f, false, false, null, null, null, out _, out _);
            Assert.That(bar.Children, Is.EqualTo(new Element[] { a, b }));
            Assert.That((bar.Enabled, bar.AutoSize, bar.Anchor), Is.EqualTo((false, false, RectangleAnchor.BottomRight)));
            Assert.That(bar.Type, Is.EqualTo(ElementType.MenuBar));
        }
    }
}
