using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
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
    using Interaction = VL.Qt.Elements.Interaction;

    /// <summary>ToolTip node: the handler and its properties (VALUE after TEXT), the Visible channel and the router's value event.</summary>
    public class ToolTipNodeTests
    {
        private ToolTipNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new ToolTipNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter();
            _handle = _registry.Acquire(_node.Core.Slot);
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private ToolTipInteraction Chain(string text = "", float delay = ToolTipInteraction.DefaultDelay, float timeout = 0, IChannel<bool>? visible = null, Interaction? input = null)
            => (ToolTipInteraction)_node.Update(input, text, delay, timeout, visible);

        private string[] Frame(Interaction interaction)
        {
            _sink.Clear();
            _reconciler.Update(new Rectangle { Interaction = interaction }, SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private void QtSets(bool visible) => _registry.Dispatch(new FeedbackRouterTests.Poll().Value(_handle, Protocol.ValueType.Bool, new byte[] { (byte)(visible ? 1 : 0) }).Bytes);

        private static IChannel<bool> Connected(bool initial, out List<bool> values)
        {
            var channel = Channel.Create(initial);
            var list = new List<bool>();
            channel.Subscribe(v => list.Add(v));
            list.Clear();
            values = list;
            return channel;
        }

        [Test]
        public void Handler_Created_DefaultsNotSent()
        {
            var cmds = Frame(Chain());
            Assert.That(cmds.Where(c => c.StartsWith("CREATE", StringComparison.Ordinal)), Is.EqualTo(new[] { "CREATE 1 Rectangle", $"CREATE 2 {nameof(Protocol.ElementType.ToolTipHandler)}" }));
            Assert.That(Protocol.ElementType.ToolTipHandler, Is.EqualTo((ushort)51));
            Assert.That(cmds.Where(c => c.StartsWith("SET 2", StringComparison.Ordinal)), Is.Empty, "empty text, delay 0.5 s, no timeout, hidden = QtNative defaults");
            Assert.That(Frame(Chain()), Is.Empty);
        }

        [Test]
        public void Properties_OnlyChangesAreSet()
        {
            Frame(Chain());
            Assert.That(Frame(Chain("Hint", 1.5f, 4)), Is.EqualTo(new[] { "SET 2 Text string(Hint)", "SET 2 Delay f32(1.5)", "SET 2 Timeout f32(4)" }));
            Assert.That(Frame(Chain("Hint", 1.5f, 4)), Is.Empty);
            Assert.That(Frame(Chain("Other", 1.5f, 0)), Is.EqualTo(new[] { "SET 2 Text string(Other)", "SET 2 Timeout f32(0)" }));
            Assert.That(Frame(Chain("Other", ToolTipInteraction.DefaultDelay, 0)), Is.EqualTo(new[] { "SET 2 Delay f32(0.5)" }));
        }

        [Test]
        public void ShownFromThePatch_ValueComesAfterTextInTheSameFrame()
        {
            var ch = Channel.Create(false);
            Frame(Chain(visible: ch));
            ch.Value = true;
            Assert.That(Frame(Chain("Hint", visible: ch)), Is.EqualTo(new[] { "SET 2 Text string(Hint)", "SET 2 Value bool(1)" }));
            ch.Value = false;
            Assert.That(Frame(Chain("Hint", visible: ch)), Is.EqualTo(new[] { "SET 2 Value bool(0)" }));
        }

        [Test]
        public void NegativeDelayAndTimeout_AreClampedToZero_NullTextIsEmpty()
        {
            Frame(Chain());
            var tip = Chain(null!, -2, -3);
            Assert.That((tip.Text, tip.Delay, tip.Timeout), Is.EqualTo(("", 0f, 0f)));
            Assert.That(Frame(tip), Is.EqualTo(new[] { "SET 2 Delay f32(0)" }));
        }

        [Test]
        public void Chain_KeepsThePreviousLink_AndReturnsTheSameInstanceWhenUnchanged()
        {
            var first = Chain("Hint");
            Assert.That(Chain("Hint"), Is.SameAs(first));
            using var other = new ToolTipNode(new RecordingMessages().Errors);
            var tip = (ToolTipInteraction)other.Update(first, "More", 0.5f, 0, null);
            Assert.That(tip.Previous, Is.SameAs(first));
        }

        [Test]
        public void QtShowsAndHides_WritesVisibleChannel_AuthorQt_AndTheDescriptionFollows()
        {
            var ch = Connected(false, out var written);
            Frame(Chain(visible: ch));

            QtSets(true);
            var tip = Chain(visible: ch);
            Assert.That((tip.Visible, ch.Value, ch.LatestAuthor), Is.EqualTo((true, true, "Qt")));
            Assert.That(written, Is.EqualTo(new[] { true }));
            Assert.That(Frame(tip), Is.EqualTo(new[] { "SET 2 Value bool(1)" }), "the description follows; QtNative does not echo it");

            QtSets(false);
            tip = Chain(visible: ch);
            Assert.That((tip.Visible, ch.Value), Is.EqualTo((false, false)));
            Assert.That(Frame(tip), Is.EqualTo(new[] { "SET 2 Value bool(0)" }));
            Assert.That(Frame(Chain(visible: ch)), Is.Empty);
        }

        [Test]
        public void ConflictInTheSameFrame_QtWins()
        {
            var ch = Channel.Create(true);
            Frame(Chain(visible: ch));
            ch.Value = true;
            QtSets(false);
            var tip = Chain(visible: ch);
            Assert.That((tip.Visible, ch.Value, ch.LatestAuthor), Is.EqualTo((false, false, "Qt")));
        }

        [Test]
        public void WithoutChannel_VisibleFollowsQt()
        {
            Assert.That(Chain().Visible, Is.False);
            QtSets(true);
            Assert.That(Chain().Visible, Is.True);
            Assert.That(Chain().Visible, Is.True);
            QtSets(false);
            Assert.That(Chain().Visible, Is.False);
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var ch = Channel.Create(false);
            for (int i = 0; i < 100; i++) Chain("Hint", 1, 2, ch);
            Assert.That(Allocations.Fewest(() => Chain("Hint", 1, 2, ch)), Is.EqualTo(0));
        }
    }
}
