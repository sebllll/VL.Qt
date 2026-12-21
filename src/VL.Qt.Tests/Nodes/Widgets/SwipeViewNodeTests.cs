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
    /// <summary>SwipeView node: description, Interactive/Orientation diff, VALUE after the pages, index resend on page count change, clamp, swipes.</summary>
    public class SwipeViewNodeTests
    {
        private static readonly Vector2 DefaultSize = new(4, 3);
        private SwipeViewNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new SwipeViewNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter();
            _handle = _registry.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private static Spread<IElement?> Pages(int count) => Enumerable.Range(0, count).Select(_ => (IElement?)new Rectangle()).ToSpread();

        private SwipeView Update(out int value, out bool bang, Spread<IElement?> pages, IChannel<int>? channel = null, bool interactive = true,
            SwipeOrientation orientation = SwipeOrientation.Horizontal, bool enabled = true, bool autoSize = false)
            => (SwipeView)_node.Update(pages, autoSize, DefaultSize, default, RectangleAnchor.TopLeft, channel, interactive, orientation, enabled,
                1, false, false, null, null, null, out value, out bang, out _, out _);

        private SwipeView Update(Spread<IElement?> pages, IChannel<int>? channel = null) => Update(out _, out _, pages, channel);

        private string[] Frame(out int value, out bool bang, Spread<IElement?> pages, IChannel<int>? channel = null, bool interactive = true,
            SwipeOrientation orientation = SwipeOrientation.Horizontal, bool enabled = true, bool autoSize = false)
        {
            _sink.Clear();
            _reconciler.Update(Update(out value, out bang, pages, channel, interactive, orientation, enabled, autoSize), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private string[] Frame(Spread<IElement?> pages, IChannel<int>? channel = null) => Frame(out _, out _, pages, channel);

        private void UserSwipes(int index) => _registry.Dispatch(new FeedbackRouterTests.Poll().ValueI32(_handle, index).Bytes);

        private static string SetValue(int v) => $"SET 1 Value i32({v})";

        private static string[] Values(string[] cmds) => cmds.Where(c => c.StartsWith("SET 1 Value ", StringComparison.Ordinal)).ToArray();

        private static int LastReparent(string[] cmds) => Array.FindLastIndex(cmds, c => c.StartsWith("REPARENT ", StringComparison.Ordinal));

        [Test]
        public void Defaults_NoPages()
        {
            var s = Update(out int value, out bool bang, Spread<IElement?>.Empty);
            Assert.That(s.Type, Is.EqualTo(ElementType.SwipeView));
            Assert.That((ushort)ElementType.SwipeView, Is.EqualTo(Protocol.ElementType.SwipeView));
            Assert.That((ushort)ElementType.SwipeView, Is.EqualTo((ushort)46));
            Assert.That((s.Index, s.Interactive, s.Orientation, s.Enabled, s.AutoSize), Is.EqualTo((-1, true, SwipeOrientation.Horizontal, true, false)));
            Assert.That((value, bang), Is.EqualTo((-1, false)));
            var d = new SwipeView();
            Assert.That((d.Index, d.Interactive, d.Orientation, d.Enabled, d.AutoSize), Is.EqualTo((0, true, SwipeOrientation.Horizontal, true, true)), "like QtNative");
            Assert.That((int)SwipeOrientation.Horizontal, Is.EqualTo(1));
            Assert.That((int)SwipeOrientation.Vertical, Is.EqualTo(2));
            Assert.That(s.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void Reconciler_ChangeDetection_InteractiveOrientationEnabled()
        {
            var pages = Pages(2);
            var cmds = Frame(pages);
            Assert.That(cmds, Does.Contain("CREATE 1 SwipeView"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Interactive ", StringComparison.Ordinal) || c.StartsWith("SET 1 Orientation ", StringComparison.Ordinal)
                || c.StartsWith("SET 1 Enabled ", StringComparison.Ordinal)), Is.Empty, "defaults are not sent");

            Assert.That(Frame(pages), Is.Empty);
            Assert.That(Frame(out _, out _, pages, null, interactive: false, orientation: SwipeOrientation.Vertical, enabled: false), Is.EquivalentTo(new[]
            {
                "SET 1 Interactive bool(0)", "SET 1 Orientation i32(2)", "SET 1 Enabled bool(0)",
            }));
            Assert.That(Frame(out _, out _, pages, null, interactive: true, orientation: SwipeOrientation.Horizontal, enabled: false), Is.EquivalentTo(new[]
            {
                "SET 1 Interactive bool(1)", "SET 1 Orientation i32(1)",
            }));
        }

        [Test]
        public void Index_IsSentAfterThePages_InTheFirstFrame()
        {
            var cmds = Frame(Pages(3), Channel.Create(2));
            Assert.That(cmds.Count(c => c.StartsWith("REPARENT ", StringComparison.Ordinal)), Is.EqualTo(4), "the view and three pages");
            Assert.That(Values(cmds), Is.EqualTo(new[] { SetValue(2) }));
            Assert.That(Array.IndexOf(cmds, SetValue(2)), Is.GreaterThan(LastReparent(cmds)));
        }

        [Test]
        public void PageCountChange_ResendsTheIndexAfterThePages()
        {
            var ch = Channel.Create(1);
            Frame(Pages(3), ch);
            Assert.That(Frame(Pages(3), ch), Is.Empty);

            var more = Frame(Pages(4), ch);
            Assert.That(Values(more), Is.EqualTo(new[] { SetValue(1) }));
            Assert.That(Array.IndexOf(more, SetValue(1)), Is.GreaterThan(LastReparent(more)));
            Assert.That(Values(Frame(Pages(2), ch)), Is.EqualTo(new[] { SetValue(1) }));
        }

        [Test]
        public void Index_IsClampedToThePages_MinusOneWithout_TheChannelKeepsItsValue()
        {
            var ch = Channel.Create(9);
            var pages = Pages(3);
            Frame(out int value, out _, pages, ch);
            Assert.That((value, ch.Value), Is.EqualTo((2, 9)));

            ch.Value = -4;
            Frame(out value, out _, pages, ch);
            Assert.That((value, ch.Value), Is.EqualTo((0, -4)));

            ch.Value = 2;
            var cmds = Frame(out value, out _, Spread<IElement?>.Empty, ch);
            Assert.That((value, ch.Value), Is.EqualTo((-1, 2)));
            Assert.That(Values(cmds), Is.EqualTo(new[] { SetValue(-1) }));

            Frame(out value, out _, Pages(4), ch);
            Assert.That(value, Is.EqualTo(2));
        }

        [Test]
        public void StartValueFromPin_ThenSetFromPatch()
        {
            var ch = Channel.Create(1);
            var pages = Pages(3);
            Frame(out int value, out bool bang, pages, ch);
            Assert.That((value, bang), Is.EqualTo((1, false)));

            ch.Value = 2;
            Assert.That(Frame(out value, out bang, pages, ch), Is.EqualTo(new[] { SetValue(2) }));
            Assert.That((value, bang), Is.EqualTo((2, false)));
        }

        [Test]
        public void UserSwipe_WritesChannel_HasChanged_NoEchoAfterwards()
        {
            var ch = Channel.Create(0);
            var pages = Pages(3);
            Frame(pages, ch);

            UserSwipes(2);
            var cmds = Frame(out int value, out bool bang, pages, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((2, true, 2, "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(2) }));

            cmds = Frame(out value, out bang, pages, ch);
            Assert.That((value, bang), Is.EqualTo((2, false)));
            Assert.That(cmds, Is.Empty);
        }

        [Test]
        public void ConflictInTheSameFrame_UserWins()
        {
            var ch = Channel.Create(0);
            var pages = Pages(3);
            Frame(pages, ch);

            ch.Value = 1;
            UserSwipes(2);
            Frame(out int value, out bool bang, pages, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((2, true, 2, "Qt")));
        }

        [Test]
        public void WithoutChannel_ValueFollowsTheUser()
        {
            var pages = Pages(3);
            Frame(pages);
            UserSwipes(1);
            Frame(out int value, out bool bang, pages);
            Assert.That((value, bang), Is.EqualTo((1, true)));
            Frame(out value, out bang, pages);
            Assert.That((value, bang), Is.EqualTo((1, false)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var ch = Channel.Create(1);
            var pages = Pages(3);
            for (int i = 0; i < 100; i++) Update(pages, ch);
            Assert.That(Allocations.Fewest(() => Update(pages, ch)), Is.EqualTo(0));
        }
    }
}