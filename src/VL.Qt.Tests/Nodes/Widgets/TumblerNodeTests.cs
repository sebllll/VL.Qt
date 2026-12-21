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

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>Tumbler node: description, ITEMS diff, index resend after ITEMS, index clamp, visible item count, wrap and user moves.</summary>
    public class TumblerNodeTests
    {
        private static readonly Vector2 DefaultSize = new(0.6f, 1.4f);
        private static readonly Spread<string> Abc = new[] { "a", "b", "c" }.ToSpread();
        private TumblerNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new TumblerNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter();
            _handle = _registry.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private Tumbler Update(out int value, out string selected, out bool bang, Spread<string>? items, IChannel<int>? channel = null,
            int visibleItemCount = 5, bool wrap = true, bool enabled = true, bool autoSize = true)
            => (Tumbler)_node.Update(autoSize, DefaultSize, default, RectangleAnchor.Center, items, channel, visibleItemCount, wrap, enabled,
                1, false, false, null, null, null, out value, out selected, out bang, out _, out _);

        private Tumbler Update(Spread<string>? items, IChannel<int>? channel = null) => Update(out _, out _, out _, items, channel);

        private string[] Frame(out int value, out string selected, out bool bang, Spread<string>? items, IChannel<int>? channel = null,
            int visibleItemCount = 5, bool wrap = true)
        {
            _sink.Clear();
            _reconciler.Update(Update(out value, out selected, out bang, items, channel, visibleItemCount, wrap), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private string[] Frame(Spread<string>? items, IChannel<int>? channel = null) => Frame(out _, out _, out _, items, channel);

        private void UserMoves(int index) => _registry.Dispatch(new FeedbackRouterTests.Poll().ValueI32(_handle, index).Bytes);

        private static string SetValue(int v) => $"SET 1 Value i32({v})";

        [Test]
        public void Defaults_NoEntries()
        {
            var t = Update(out int value, out string selected, out bool bang, null);
            Assert.That(t.Type, Is.EqualTo(ElementType.Tumbler));
            Assert.That((ushort)ElementType.Tumbler, Is.EqualTo(Protocol.ElementType.Tumbler));
            Assert.That((ushort)ElementType.Tumbler, Is.EqualTo((ushort)31));
            Assert.That(t.Items, Is.Empty);
            Assert.That((t.Index, t.VisibleItemCount, t.Wrap, t.Enabled, t.AutoSize), Is.EqualTo((-1, 5, true, true, true)));
            Assert.That((value, selected, bang), Is.EqualTo((-1, "", false)), "-1 only without entries");
            Assert.That(t.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void Reconciler_ChangeDetection_OnlyChangedProps()
        {
            var cmds = Frame(null);
            Assert.That(cmds, Does.Contain("CREATE 1 Tumbler"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Items ", StringComparison.Ordinal) || c.StartsWith("SET 1 Value ", StringComparison.Ordinal)
                || c.StartsWith("SET 1 VisibleItemCount ", StringComparison.Ordinal) || c.StartsWith("SET 1 Wrap ", StringComparison.Ordinal)), Is.Empty);

            var a = Update(null);
            Assert.That(Update(null), Is.SameAs(a));

            _sink.Clear();
            _reconciler.Update((Tumbler)_node.Update(false, DefaultSize, default, RectangleAnchor.Center, null, null, 3, false, false, 1, false, false, null, null, null,
                out _, out _, out _, out _, out _), SpaceMapping.Default);
            Assert.That(_sink.Commands, Is.EquivalentTo(new[]
            {
                "SET 1 AutoSize bool(0)", "SET 1 VisibleItemCount i32(3)", "SET 1 Wrap bool(0)", "SET 1 Enabled bool(0)",
            }));
        }

        [Test]
        public void Items_AreSentAsStringList_ThenTheIndexAgain()
        {
            var ch = Channel.Create(1);
            var cmds = Frame(Abc, ch);
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Items ", StringComparison.Ordinal) || c.StartsWith("SET 1 Value ", StringComparison.Ordinal)),
                Is.EqualTo(new[] { "SET 1 Items strings(a,b,c)", SetValue(1) }), "ITEMS before VALUE");

            Assert.That(Frame(Abc, ch), Is.Empty);

            // Qt resets the current index when the model changes, so VALUE follows ITEMS although the index stayed.
            cmds = Frame(new[] { "a", "b", "c", "d" }.ToSpread(), ch);
            Assert.That(cmds, Is.EqualTo(new[] { "SET 1 Items strings(a,b,c,d)", SetValue(1) }));

            Assert.That(Frame(new[] { "a", "b", "c", "d" }.ToSpread(), ch), Is.Empty, "same entries, new spread");
        }

        [Test]
        public void Index_IsClampedToTheEntries_TheChannelKeepsItsValue()
        {
            var ch = Channel.Create(9);
            var cmds = Frame(out int value, out string selected, out _, Abc, ch);
            Assert.That((value, selected, ch.Value), Is.EqualTo((2, "c", 9)));
            Assert.That(cmds, Does.Contain(SetValue(2)));

            ch.Value = -4;
            Frame(out value, out selected, out _, Abc, ch);
            Assert.That((value, selected, ch.Value), Is.EqualTo((0, "a", -4)));

            // more entries: the channel's 9 shows again
            ch.Value = 9;
            cmds = Frame(out value, out _, out _, Enumerable.Range(0, 12).Select(i => i.ToString()).ToSpread(), ch);
            Assert.That(value, Is.EqualTo(9));
            Assert.That(cmds.Last(), Is.EqualTo(SetValue(9)));

            // no entries: -1
            Frame(out value, out selected, out _, null, ch);
            Assert.That((value, selected, ch.Value), Is.EqualTo((-1, "", 9)));
        }

        [Test]
        public void VisibleItemCount_AtLeastOne()
        {
            Assert.That(Update(out _, out _, out _, Abc, visibleItemCount: 0).VisibleItemCount, Is.EqualTo(1));
            Assert.That(Update(out _, out _, out _, Abc, visibleItemCount: -3).VisibleItemCount, Is.EqualTo(1));
            Assert.That(Update(out _, out _, out _, Abc, visibleItemCount: 7).VisibleItemCount, Is.EqualTo(7));
        }

        [Test]
        public void VisibleItemCountAndWrap_AreDiffed()
        {
            Frame(out _, out _, out _, Abc, visibleItemCount: 5, wrap: true);
            Assert.That(Frame(out _, out _, out _, Abc, visibleItemCount: 3, wrap: true), Is.EqualTo(new[] { "SET 1 VisibleItemCount i32(3)" }));
            Assert.That(Frame(out _, out _, out _, Abc, visibleItemCount: 3, wrap: false), Is.EqualTo(new[] { "SET 1 Wrap bool(0)" }));
            Assert.That(Frame(out _, out _, out _, Abc, visibleItemCount: 3, wrap: true), Is.EqualTo(new[] { "SET 1 Wrap bool(1)" }));
        }

        [Test]
        public void UserMove_WritesChannel_Bang_NoEchoAfterwards()
        {
            var ch = Channel.Create(0);
            Frame(Abc, ch);

            UserMoves(2);
            var cmds = Frame(out int value, out string selected, out bool bang, Abc, ch);
            Assert.That((value, selected, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((2, "c", true, 2, "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(2) }));

            cmds = Frame(out value, out _, out bang, Abc, ch);
            Assert.That((value, bang), Is.EqualTo((2, false)));
            Assert.That(cmds, Is.Empty);
        }

        [Test]
        public void ConflictInTheSameFrame_UserWins()
        {
            var ch = Channel.Create(0);
            Frame(Abc, ch);

            ch.Value = 1;
            UserMoves(2);
            Frame(out int value, out _, out bool bang, Abc, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((2, true, 2, "Qt")));
        }

        [Test]
        public void WithoutChannel_ValueFollowsTheUser()
        {
            Frame(Abc);
            UserMoves(1);
            Frame(out int value, out string selected, out bool bang, Abc);
            Assert.That((value, selected, bang), Is.EqualTo((1, "b", true)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var ch = Channel.Create(1);
            var other = new[] { "a", "b", "c" }.ToSpread();
            for (int i = 0; i < 100; i++) { Update(Abc, ch); Update(other, ch); }
            Assert.That(Allocations.Fewest(() => Update(other, ch)), Is.EqualTo(0));
        }
    }
}
