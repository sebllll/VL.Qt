using System;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;
using Rectangle = VL.Qt.Elements.Rectangle;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>Drawer node: description, EDGE and MODAL before VALUE, open state channel round trips and echo suppression.</summary>
    public class DrawerNodeTests
    {
        private static readonly Vector2 DefaultSize = new(3, 3);
        private static readonly Spread<IElement?> Content = Spread.Create<IElement?>(new Rectangle());
        private DrawerNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new DrawerNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter();
            _handle = _registry.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private Drawer Update(out bool value, out bool bang, IChannel<bool>? channel = null, DrawerEdge edge = DrawerEdge.Left, bool interactive = true,
            bool modal = true, bool enabled = true, bool autoSize = true)
            => (Drawer)_node.Update(Content, autoSize, DefaultSize, channel, edge, interactive, modal, enabled, 1, null, null, out value, out bang, out _);

        private Drawer Update(IChannel<bool>? channel = null) => Update(out _, out _, channel);

        private string[] Frame(out bool value, out bool bang, IChannel<bool>? channel = null, DrawerEdge edge = DrawerEdge.Left, bool interactive = true,
            bool modal = true, bool enabled = true, bool autoSize = true)
        {
            _sink.Clear();
            _reconciler.Update(Update(out value, out bang, channel, edge, interactive, modal, enabled, autoSize), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private string[] Frame(IChannel<bool>? channel = null) => Frame(out _, out _, channel);

        private void UserSets(bool open) => _registry.Dispatch(new FeedbackRouterTests.Poll().Value(_handle, Protocol.ValueType.Bool, new byte[] { (byte)(open ? 1 : 0) }).Bytes);

        private static string SetValue(bool v) => $"SET 1 Value bool({(v ? 1 : 0)})";

        [Test]
        public void Defaults()
        {
            var d = Update(out bool value, out bool bang);
            Assert.That(d.Type, Is.EqualTo(ElementType.Drawer));
            Assert.That((ushort)ElementType.Drawer, Is.EqualTo(Protocol.ElementType.Drawer));
            Assert.That((ushort)ElementType.Drawer, Is.EqualTo((ushort)48));
            Assert.That((d.Open, d.Edge, d.Interactive, d.Modal, d.Enabled, d.AutoSize), Is.EqualTo((false, DrawerEdge.Left, true, true, true, true)));
            Assert.That((value, bang), Is.EqualTo((false, false)));
            var raw = new Drawer();
            Assert.That((raw.Open, raw.Edge, raw.Interactive, raw.Modal, raw.Enabled, raw.AutoSize), Is.EqualTo((false, DrawerEdge.Left, true, true, true, true)), "like QtNative");
            Assert.That(d.Children.Length, Is.EqualTo(1));
            Assert.That(d.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void DrawerEdge_HasTheQtValues()
        {
            Assert.That(new[] { DrawerEdge.Top, DrawerEdge.Left, DrawerEdge.Right, DrawerEdge.Bottom }.Select(e => (int)e), Is.EqualTo(new[] { 1, 2, 4, 8 }));
        }

        [Test]
        public void Reconciler_ChangeDetection_DefaultsNotSent_ChangesAre()
        {
            var cmds = Frame();
            Assert.That(cmds, Does.Contain("CREATE 1 Drawer"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 ", StringComparison.Ordinal) && !c.StartsWith("SET 1 AutoSize ", StringComparison.Ordinal) && !c.StartsWith("SET 1 Size ", StringComparison.Ordinal)), Is.Empty, "closed, left, modal, interactive: Qt's defaults");

            Assert.That(Frame(), Is.Empty);
            Assert.That(Frame(out _, out _, null, DrawerEdge.Bottom, interactive: false, modal: false, enabled: false, autoSize: false), Is.EquivalentTo(new[]
            {
                "SET 1 AutoSize bool(0)", "SET 1 Edge i32(8)", "SET 1 Modal bool(0)", "SET 1 Interactive bool(0)", "SET 1 Enabled bool(0)",
            }));
            Assert.That(Frame(out _, out _, null, DrawerEdge.Right, interactive: false, modal: false, enabled: false, autoSize: false), Is.EqualTo(new[] { "SET 1 Edge i32(4)" }));
        }

        [Test]
        public void EdgeAndModal_AreSentBeforeValue()
        {
            var ch = Channel.Create(false);
            Frame(out _, out _, ch);
            ch.Value = true;
            var cmds = Frame(out bool value, out _, ch, DrawerEdge.Top, modal: false);
            Assert.That(value, Is.True);
            Assert.That(cmds, Is.EqualTo(new[] { "SET 1 Edge i32(1)", "SET 1 Modal bool(0)", SetValue(true) }));
        }

        [Test]
        public void OpenAtStart_IsSentOnCreate()
        {
            var cmds = Frame(Channel.Create(true));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Value ", StringComparison.Ordinal)), Is.EqualTo(new[] { SetValue(true) }));
        }

        [Test]
        public void StartValueFromPin_ThenSetFromPatch()
        {
            var ch = Channel.Create(false);
            Frame(out bool value, out bool bang, ch);
            Assert.That((value, bang), Is.EqualTo((false, false)));

            ch.Value = true;
            Assert.That(Frame(out value, out bang, ch), Is.EqualTo(new[] { SetValue(true) }));
            Assert.That((value, bang), Is.EqualTo((true, false)), "a patch change is no Has Changed");

            ch.Value = false;
            Assert.That(Frame(out value, out bang, ch), Is.EqualTo(new[] { SetValue(false) }));
        }

        [Test]
        public void UserOpens_WritesChannel_HasChanged_NoEchoAfterwards()
        {
            var ch = Channel.Create(false);
            Frame(ch);

            UserSets(true);
            var cmds = Frame(out bool value, out bool bang, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((true, true, true, "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(true) }), "the element describes the new state; QtNative does not echo it");

            cmds = Frame(out value, out bang, ch);
            Assert.That((value, bang), Is.EqualTo((true, false)), "Has Changed for one frame");
            Assert.That(cmds, Is.Empty);

            UserSets(false);
            Frame(out value, out bang, ch);
            Assert.That((value, bang, ch.Value), Is.EqualTo((false, true, false)));
        }

        [Test]
        public void ConflictInTheSameFrame_UserWins()
        {
            var ch = Channel.Create(false);
            Frame(ch);

            ch.Value = true;
            UserSets(false);
            Frame(out bool value, out bool bang, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((false, true, false, "Qt")));
        }

        [Test]
        public void WithoutChannel_ValueFollowsTheUser()
        {
            Frame();
            UserSets(true);
            Frame(out bool value, out bool bang);
            Assert.That((value, bang), Is.EqualTo((true, true)));
            Frame(out value, out bang);
            Assert.That((value, bang), Is.EqualTo((true, false)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var ch = Channel.Create(true);
            for (int i = 0; i < 100; i++) Update(ch);
            Assert.That(Allocations.Fewest(() => Update(ch)), Is.EqualTo(0));
        }
    }
}