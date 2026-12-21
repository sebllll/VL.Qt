using System;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>PageIndicator node: description, COUNT before VALUE, index resend after COUNT, index clamp, Interactive and user clicks.</summary>
    public class PageIndicatorNodeTests
    {
        private static readonly Vector2 DefaultSize = new(1, 0.28f);
        private PageIndicatorNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new PageIndicatorNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter();
            _handle = _registry.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private PageIndicator Update(out int value, out bool bang, int count, IChannel<int>? channel = null, bool interactive = false, bool enabled = true, bool autoSize = true)
            => (PageIndicator)_node.Update(autoSize, DefaultSize, default, RectangleAnchor.TopLeft, count, channel, interactive, enabled,
                1, false, false, null, null, null, out value, out bang, out _, out _);

        private PageIndicator Update(int count, IChannel<int>? channel = null) => Update(out _, out _, count, channel);

        private string[] Frame(out int value, out bool bang, int count, IChannel<int>? channel = null, bool interactive = false, bool enabled = true, bool autoSize = true)
        {
            _sink.Clear();
            _reconciler.Update(Update(out value, out bang, count, channel, interactive, enabled, autoSize), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private string[] Frame(int count, IChannel<int>? channel = null) => Frame(out _, out _, count, channel);

        private void UserClicks(int index) => _registry.Dispatch(new FeedbackRouterTests.Poll().ValueI32(_handle, index).Bytes);

        private static string SetValue(int v) => $"SET 1 Value i32({v})";

        private static string[] CountAndValue(string[] cmds)
            => cmds.Where(c => c.StartsWith("SET 1 Count ", StringComparison.Ordinal) || c.StartsWith("SET 1 Value ", StringComparison.Ordinal)).ToArray();

        [Test]
        public void Defaults_NoDots()
        {
            var p = Update(out int value, out bool bang, 0);
            Assert.That(p.Type, Is.EqualTo(ElementType.PageIndicator));
            Assert.That((ushort)ElementType.PageIndicator, Is.EqualTo(Protocol.ElementType.PageIndicator));
            Assert.That((ushort)ElementType.PageIndicator, Is.EqualTo((ushort)43));
            Assert.That((p.Count, p.Index, p.Interactive, p.Enabled, p.AutoSize), Is.EqualTo((0, -1, false, true, true)), "-1 only without dots");
            Assert.That((value, bang), Is.EqualTo((-1, false)));
            var d = new PageIndicator();
            Assert.That((d.Count, d.Index, d.Interactive, d.Enabled, d.AutoSize), Is.EqualTo((0, 0, false, true, true)), "like QtNative");
            Assert.That(p.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void Reconciler_ChangeDetection_OnlyChangedProps()
        {
            var cmds = Frame(3);
            Assert.That(cmds, Does.Contain("CREATE 1 PageIndicator"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Interactive ", StringComparison.Ordinal) || c.StartsWith("SET 1 Enabled ", StringComparison.Ordinal)
                || c.StartsWith("SET 1 AutoSize ", StringComparison.Ordinal)), Is.Empty);

            var a = Update(3);
            Assert.That(Update(3), Is.SameAs(a));
            Assert.That(Frame(3), Is.Empty);

            Assert.That(Frame(out _, out _, 3, null, interactive: true, enabled: false, autoSize: false), Is.EquivalentTo(new[]
            {
                "SET 1 AutoSize bool(0)", "SET 1 Interactive bool(1)", "SET 1 Enabled bool(0)",
            }));
        }

        [Test]
        public void Count_IsSentBeforeValue_InTheFirstFrame()
        {
            var ch = Channel.Create(2);
            var cmds = Frame(5, ch);
            Assert.That(CountAndValue(cmds), Is.EqualTo(new[] { "SET 1 Count i32(5)", SetValue(2) }), "COUNT before VALUE");
        }

        [Test]
        public void CountChange_ResendsTheIndexAfterwards()
        {
            var ch = Channel.Create(1);
            Frame(3, ch);
            Assert.That(Frame(3, ch), Is.Empty);

            // Qt resets the current index when the number of dots changes, so VALUE follows COUNT although the index stayed.
            Assert.That(Frame(4, ch), Is.EqualTo(new[] { "SET 1 Count i32(4)", SetValue(1) }));
            Assert.That(Frame(2, ch), Is.EqualTo(new[] { "SET 1 Count i32(2)", SetValue(1) }));
        }

        [Test]
        public void Index_IsClampedToTheDots_TheChannelKeepsItsValue()
        {
            var ch = Channel.Create(9);
            var cmds = Frame(out int value, out _, 3, ch);
            Assert.That((value, ch.Value), Is.EqualTo((2, 9)));
            Assert.That(cmds, Does.Contain(SetValue(2)));

            ch.Value = -4;
            Frame(out value, out _, 3, ch);
            Assert.That((value, ch.Value), Is.EqualTo((0, -4)));

            // more dots: the channel's 9 shows again
            ch.Value = 9;
            cmds = Frame(out value, out _, 12, ch);
            Assert.That(value, Is.EqualTo(9));
            Assert.That(CountAndValue(cmds).Last(), Is.EqualTo(SetValue(9)));
        }

        [Test]
        public void WithoutDots_IndexIsMinusOne_CountBelowZeroIsZero()
        {
            var ch = Channel.Create(2);
            var cmds = Frame(out int value, out _, 0, ch);
            Assert.That((value, ch.Value), Is.EqualTo((-1, 2)));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Count ", StringComparison.Ordinal)), Is.Empty, "0 is Qt's default");

            Assert.That(Update(out value, out _, -3, ch).Count, Is.EqualTo(0));
            Assert.That(value, Is.EqualTo(-1));

            // dots again: the index is shown
            Frame(out value, out _, 4, ch);
            Assert.That(value, Is.EqualTo(2));
        }

        [Test]
        public void StartValueFromPin_ThenSetFromPatch()
        {
            var ch = Channel.Create(1);
            Frame(out int value, out bool bang, 3, ch);
            Assert.That((value, bang), Is.EqualTo((1, false)));

            ch.Value = 2;
            Assert.That(Frame(out value, out bang, 3, ch), Is.EqualTo(new[] { SetValue(2) }));
            Assert.That((value, bang), Is.EqualTo((2, false)), "a patch change is no Has Changed");
        }

        [Test]
        public void UserClick_WritesChannel_HasChanged_NoEchoAfterwards()
        {
            var ch = Channel.Create(0);
            Frame(3, ch);

            UserClicks(2);
            var cmds = Frame(out int value, out bool bang, 3, ch, interactive: true);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((2, true, 2, "Qt")));
            Assert.That(cmds, Is.EquivalentTo(new[] { "SET 1 Interactive bool(1)", SetValue(2) }));

            cmds = Frame(out value, out bang, 3, ch, interactive: true);
            Assert.That((value, bang), Is.EqualTo((2, false)), "Has Changed for one frame");
            Assert.That(cmds, Is.Empty);
        }

        [Test]
        public void ConflictInTheSameFrame_UserWins()
        {
            var ch = Channel.Create(0);
            Frame(3, ch);

            ch.Value = 1;
            UserClicks(2);
            Frame(out int value, out bool bang, 3, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((2, true, 2, "Qt")));
        }

        [Test]
        public void WithoutChannel_ValueFollowsTheUser()
        {
            Frame(3);
            UserClicks(1);
            Frame(out int value, out bool bang, 3);
            Assert.That((value, bang), Is.EqualTo((1, true)));
            Frame(out value, out bang, 3);
            Assert.That((value, bang), Is.EqualTo((1, false)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var ch = Channel.Create(1);
            for (int i = 0; i < 100; i++) { Update(3, ch); Update(0, ch); }
            Assert.That(Allocations.Fewest(() => Update(3, ch)), Is.EqualTo(0));
        }
    }
}
