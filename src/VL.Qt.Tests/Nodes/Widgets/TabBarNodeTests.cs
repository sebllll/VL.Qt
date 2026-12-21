using System;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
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
    /// <summary>TabBar node: description, VALUE after the children, index resend when the tab count changes, index clamp, channel round trips.</summary>
    public class TabBarNodeTests
    {
        private static readonly Vector2 DefaultSize = new(4, 0.4f);
        private TabBarNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new TabBarNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter();
            _handle = _registry.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private static Spread<IElement?> Tabs(int count) => Enumerable.Range(0, count).Select(_ => (IElement?)new TabButton()).ToSpread();

        private TabBar Update(out int value, out bool bang, Spread<IElement?> tabs, IChannel<int>? channel = null, bool enabled = true, bool autoSize = true)
            => (TabBar)_node.Update(tabs, autoSize, DefaultSize, default, RectangleAnchor.TopLeft, channel, enabled,
                1, false, false, null, null, null, out value, out bang, out _, out _);

        private TabBar Update(Spread<IElement?> tabs, IChannel<int>? channel = null) => Update(out _, out _, tabs, channel);

        private string[] Frame(out int value, out bool bang, Spread<IElement?> tabs, IChannel<int>? channel = null, bool enabled = true, bool autoSize = true)
        {
            _sink.Clear();
            _reconciler.Update(Update(out value, out bang, tabs, channel, enabled, autoSize), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private string[] Frame(Spread<IElement?> tabs, IChannel<int>? channel = null) => Frame(out _, out _, tabs, channel);

        private void UserChooses(int index) => _registry.Dispatch(new FeedbackRouterTests.Poll().ValueI32(_handle, index).Bytes);

        private static string SetValue(int v) => $"SET 1 Value i32({v})";

        private static string[] Values(string[] cmds) => cmds.Where(c => c.StartsWith("SET 1 Value ", StringComparison.Ordinal)).ToArray();

        [Test]
        public void Defaults_NoTabs()
        {
            var t = Update(out int value, out bool bang, Spread<IElement?>.Empty);
            Assert.That(t.Type, Is.EqualTo(ElementType.TabBar));
            Assert.That((ushort)ElementType.TabBar, Is.EqualTo(Protocol.ElementType.TabBar));
            Assert.That((ushort)ElementType.TabBar, Is.EqualTo((ushort)44));
            Assert.That((t.Index, t.Enabled, t.AutoSize, t.Children.IsEmpty), Is.EqualTo((-1, true, true, true)), "-1 only without tabs");
            Assert.That((value, bang), Is.EqualTo((-1, false)));
            var d = new TabBar();
            Assert.That((d.Index, d.Enabled, d.AutoSize), Is.EqualTo((0, true, true)), "like QtNative");
            Assert.That(t.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void Reconciler_ChangeDetection_OnlyChangedProps()
        {
            var tabs = Tabs(2);
            var cmds = Frame(tabs);
            Assert.That(cmds, Does.Contain("CREATE 1 TabBar"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Enabled ", StringComparison.Ordinal) || c.StartsWith("SET 1 AutoSize ", StringComparison.Ordinal)), Is.Empty);

            Assert.That(Frame(tabs), Is.Empty);
            Assert.That(Frame(out _, out _, tabs, null, enabled: false, autoSize: false), Is.EquivalentTo(new[]
            {
                "SET 1 AutoSize bool(0)", "SET 1 Enabled bool(0)",
            }));
        }

        [Test]
        public void SameChildren_SameInstance()
        {
            var tabs = Tabs(2);
            var a = Update(tabs);
            Assert.That(Update(tabs), Is.SameAs(a));
        }

        [Test]
        public void Index_IsSentAfterTheChildren_InTheFirstFrame()
        {
            var ch = Channel.Create(1);
            var cmds = Frame(Tabs(3), ch);
            int lastReparent = Array.FindLastIndex(cmds, c => c.StartsWith("REPARENT ", StringComparison.Ordinal));
            int value = Array.IndexOf(cmds, SetValue(1));
            Assert.That(cmds.Count(c => c.StartsWith("REPARENT ", StringComparison.Ordinal)), Is.EqualTo(4), "the bar and three tabs");
            Assert.That(value, Is.GreaterThan(lastReparent), "VALUE after the REPARENT of the last tab");
            Assert.That(Values(cmds), Is.EqualTo(new[] { SetValue(1) }));
        }

        [Test]
        public void IndexZeroWithTabs_IsSentOnCreate_BecauseTheChildrenAreNew()
        {
            // A new TabBar holds no tabs in QtNative: VALUE 0 follows the first tabs even though it is the default.
            Assert.That(Values(Frame(Tabs(2))), Is.EqualTo(new[] { SetValue(0) }));
        }

        [Test]
        public void ChildCountChange_ResendsTheIndexAfterTheChildren()
        {
            var ch = Channel.Create(1);
            Frame(Tabs(3), ch);
            Assert.That(Frame(Tabs(3), ch), Is.Empty);

            var more = Frame(Tabs(4), ch);
            Assert.That(Values(more), Is.EqualTo(new[] { SetValue(1) }), "index unchanged, count changed");
            Assert.That(Array.IndexOf(more, SetValue(1)), Is.GreaterThan(Array.FindLastIndex(more, c => c.StartsWith("REPARENT ", StringComparison.Ordinal))));

            Assert.That(Values(Frame(Tabs(2), ch)), Is.EqualTo(new[] { SetValue(1) }));
        }

        [Test]
        public void SameCountOtherChildren_NoResend()
        {
            var ch = Channel.Create(1);
            Frame(Tabs(3), ch);
            Assert.That(Values(Frame(Tabs(3), ch)), Is.Empty);
        }

        [Test]
        public void Index_IsClampedToTheTabs_TheChannelKeepsItsValue()
        {
            var ch = Channel.Create(9);
            var tabs = Tabs(3);
            var cmds = Frame(out int value, out _, tabs, ch);
            Assert.That((value, ch.Value), Is.EqualTo((2, 9)));
            Assert.That(Values(cmds), Is.EqualTo(new[] { SetValue(2) }));

            ch.Value = -4;
            Assert.That(Values(Frame(out value, out _, tabs, ch)), Is.EqualTo(new[] { SetValue(0) }));
            Assert.That((value, ch.Value), Is.EqualTo((0, -4)));

            // more tabs: the channel's 9 shows again
            ch.Value = 9;
            var cmds2 = Frame(out value, out _, Tabs(12), ch);
            Assert.That(value, Is.EqualTo(9));
            Assert.That(Values(cmds2), Is.EqualTo(new[] { SetValue(9) }));
        }

        [Test]
        public void WithoutTabs_IndexIsMinusOne_ChannelKeepsItsValue()
        {
            var ch = Channel.Create(2);
            var cmds = Frame(out int value, out _, Spread<IElement?>.Empty, ch);
            Assert.That((value, ch.Value), Is.EqualTo((-1, 2)));
            Assert.That(Values(cmds), Is.EqualTo(new[] { SetValue(-1) }));

            // tabs again: the index is shown
            Frame(out value, out _, Tabs(4), ch);
            Assert.That(value, Is.EqualTo(2));
        }

        [Test]
        public void StartValueFromPin_ThenSetFromPatch()
        {
            var ch = Channel.Create(1);
            var tabs = Tabs(3);
            Frame(out int value, out bool bang, tabs, ch);
            Assert.That((value, bang), Is.EqualTo((1, false)));

            ch.Value = 2;
            Assert.That(Frame(out value, out bang, tabs, ch), Is.EqualTo(new[] { SetValue(2) }));
            Assert.That((value, bang), Is.EqualTo((2, false)), "a patch change is no Has Changed");
        }

        [Test]
        public void UserChoice_WritesChannel_HasChanged_NoEchoAfterwards()
        {
            var ch = Channel.Create(0);
            var tabs = Tabs(3);
            Frame(tabs, ch);

            UserChooses(2);
            var cmds = Frame(out int value, out bool bang, tabs, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((2, true, 2, "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(2) }), "the user's index is also what the element describes");

            cmds = Frame(out value, out bang, tabs, ch);
            Assert.That((value, bang), Is.EqualTo((2, false)), "Has Changed for one frame");
            Assert.That(cmds, Is.Empty);
        }

        [Test]
        public void ConflictInTheSameFrame_UserWins()
        {
            var ch = Channel.Create(0);
            var tabs = Tabs(3);
            Frame(tabs, ch);

            ch.Value = 1;
            UserChooses(2);
            Frame(out int value, out bool bang, tabs, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((2, true, 2, "Qt")));
        }

        [Test]
        public void WithoutChannel_ValueFollowsTheUser()
        {
            var tabs = Tabs(3);
            Frame(tabs);
            UserChooses(1);
            Frame(out int value, out bool bang, tabs);
            Assert.That((value, bang), Is.EqualTo((1, true)));
            Frame(out value, out bang, tabs);
            Assert.That((value, bang), Is.EqualTo((1, false)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var ch = Channel.Create(1);
            var tabs = Tabs(3);
            for (int i = 0; i < 100; i++) Update(tabs, ch);
            Assert.That(Allocations.Fewest(() => Update(tabs, ch)), Is.EqualTo(0));
        }
    }
}