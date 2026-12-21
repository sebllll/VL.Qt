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
    /// <summary>ComboBox node: description, ITEMS diff, index resend after ITEMS, index channel (-1 outside the items) and Selected Item.</summary>
    public class ComboBoxNodeTests
    {
        private static readonly Vector2 DefaultSize = new(2, 0.4f);
        private static readonly Spread<string> Abc = new[] { "a", "b", "c" }.ToSpread();
        private ComboBoxNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new ComboBoxNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter();
            _handle = _registry.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private ComboBox Update(out int value, out string selected, out bool bang, Spread<string>? items, IChannel<int>? channel = null,
            bool enabled = true, bool autoSize = true)
            => (ComboBox)_node.Update(autoSize, DefaultSize, default, RectangleAnchor.Center, items, channel, enabled,
                1, false, false, null, null, null, out value, out selected, out bang, out _, out _);

        private ComboBox Update(Spread<string>? items, IChannel<int>? channel = null) => Update(out _, out _, out _, items, channel);

        private string[] Frame(out int value, out string selected, out bool bang, Spread<string>? items, IChannel<int>? channel = null)
        {
            _sink.Clear();
            _reconciler.Update(Update(out value, out selected, out bang, items, channel), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private string[] Frame(Spread<string>? items, IChannel<int>? channel = null) => Frame(out _, out _, out _, items, channel);

        private void UserChooses(int index) => _registry.Dispatch(new FeedbackRouterTests.Poll().ValueI32(_handle, index).Bytes);

        private static string SetValue(int v) => $"SET 1 Value i32({v})";

        [Test]
        public void Defaults_NothingChosen()
        {
            var c = Update(out int value, out string selected, out bool bang, null);
            Assert.That(c.Type, Is.EqualTo(ElementType.ComboBox));
            Assert.That((ushort)ElementType.ComboBox, Is.EqualTo(Protocol.ElementType.ComboBox));
            Assert.That((ushort)ElementType.ComboBox, Is.EqualTo((ushort)28));
            Assert.That(c.Items, Is.Empty);
            Assert.That((c.Index, c.Enabled, c.AutoSize), Is.EqualTo((-1, true, true)));
            Assert.That((value, selected, bang), Is.EqualTo((-1, "", false)));
            Assert.That(c.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void Reconciler_NothingSentForDefaults_ChangeDetection()
        {
            var cmds = Frame(null);
            Assert.That(cmds, Does.Contain("CREATE 1 ComboBox"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Items ", StringComparison.Ordinal) || c.StartsWith("SET 1 Value ", StringComparison.Ordinal)
                || c.StartsWith("SET 1 AutoSize ", StringComparison.Ordinal) || c.StartsWith("SET 1 Enabled ", StringComparison.Ordinal)), Is.Empty);

            var a = Update(null);
            Assert.That(Update(null), Is.SameAs(a));

            _sink.Clear();
            _reconciler.Update((ComboBox)_node.Update(false, DefaultSize, default, RectangleAnchor.Center, null, null, false, 1, false, false, null, null, null,
                out _, out _, out _, out _, out _), SpaceMapping.Default);
            Assert.That(_sink.Commands, Is.EquivalentTo(new[] { "SET 1 AutoSize bool(0)", "SET 1 Enabled bool(0)" }));
        }

        [Test]
        public void Items_AreSentAsStringList_ThenTheIndexAgain()
        {
            var ch = Channel.Create(1);
            var cmds = Frame(Abc, ch);
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Items ", StringComparison.Ordinal) || c.StartsWith("SET 1 Value ", StringComparison.Ordinal)),
                Is.EqualTo(new[] { "SET 1 Items strings(a,b,c)", SetValue(1) }), "ITEMS before VALUE");

            Assert.That(Frame(Abc, ch), Is.Empty, "unchanged: nothing");

            // Qt resets the current index when the model changes, so VALUE follows ITEMS although the index stayed.
            cmds = Frame(new[] { "a", "b", "c", "d" }.ToSpread(), ch);
            Assert.That(cmds, Is.EqualTo(new[] { "SET 1 Items strings(a,b,c,d)", SetValue(1) }));

            // the same entries in a new spread send nothing
            Assert.That(Frame(new[] { "a", "b", "c", "d" }.ToSpread(), ch), Is.Empty);

            cmds = Frame(Spread<string>.Empty, ch);
            Assert.That(cmds, Is.EqualTo(new[] { "SET 1 Items strings()", SetValue(-1) }), "no entries: nothing chosen");
        }

        [Test]
        public void IndexOutsideTheItems_IsMinusOne_TheChannelKeepsItsValue()
        {
            var ch = Channel.Create(5);
            var cmds = Frame(out int value, out string selected, out _, Abc, ch);
            Assert.That((value, selected, ch.Value), Is.EqualTo((-1, "", 5)));
            Assert.That(cmds, Does.Not.Contain(SetValue(5)));

            ch.Value = -7;
            Frame(out value, out selected, out _, Abc, ch);
            Assert.That((value, selected), Is.EqualTo((-1, "")), "below -1 too");

            // the entries grow so that the channel's 5 is valid again
            ch.Value = 5;
            cmds = Frame(out value, out selected, out _, new[] { "a", "b", "c", "d", "e", "f" }.ToSpread(), ch);
            Assert.That((value, selected), Is.EqualTo((5, "f")));
            Assert.That(cmds, Is.EqualTo(new[] { "SET 1 Items strings(a,b,c,d,e,f)", SetValue(5) }));
        }

        [Test]
        public void SelectedItem_FollowsValue_NullEntryIsEmpty()
        {
            var ch = Channel.Create(2);
            Update(out int value, out string selected, out _, Abc, ch);
            Assert.That((value, selected), Is.EqualTo((2, "c")));

            ch.Value = 0;
            Update(out value, out selected, out _, new[] { null!, "x" }.ToSpread(), ch);
            Assert.That((value, selected), Is.EqualTo((0, "")));
        }

        [Test]
        public void StartValueFromPin_ThenSetFromPatch()
        {
            var ch = Channel.Create(2);
            Frame(out int value, out _, out bool bang, Abc, ch);
            Assert.That((value, bang), Is.EqualTo((2, false)));

            ch.Value = 0;
            var cmds = Frame(out value, out _, out bang, Abc, ch);
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(0) }), "only VALUE, the items are unchanged");
            Assert.That((value, bang), Is.EqualTo((0, false)), "a patch change is no Bang");
        }

        [Test]
        public void UserChoice_WritesChannel_Bang_NoEchoAfterwards()
        {
            var ch = Channel.Create(0);
            Frame(Abc, ch);

            UserChooses(2);
            var cmds = Frame(out int value, out string selected, out bool bang, Abc, ch);
            Assert.That((value, selected, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((2, "c", true, 2, "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(2) }), "no-op in Qt, repairs a stale SET");

            cmds = Frame(out value, out _, out bang, Abc, ch);
            Assert.That((value, bang), Is.EqualTo((2, false)));
            Assert.That(cmds, Is.Empty);
        }

        [Test]
        public void ConflictInTheSameFrame_UserWins()
        {
            var ch = Channel.Create(0);
            Frame(Abc, ch);

            ch.Value = 1; // patch
            UserChooses(2); // user, same frame
            Frame(out int value, out _, out bool bang, Abc, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((2, true, 2, "Qt")));
        }

        [Test]
        public void WithoutChannel_ValueFollowsTheUser()
        {
            Frame(Abc);
            UserChooses(1);
            Frame(out int value, out string selected, out bool bang, Abc);
            Assert.That((value, selected, bang), Is.EqualTo((1, "b", true)));
            Frame(out value, out _, out bang, Abc);
            Assert.That((value, bang), Is.EqualTo((1, false)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var ch = Channel.Create(1);
            // a spread built anew every frame, equal in content: the node keeps the first one
            var other = new[] { "a", "b", "c" }.ToSpread();
            for (int i = 0; i < 100; i++) { Update(Abc, ch); Update(other, ch); }
            Assert.That(Allocations.Fewest(() => Update(other, ch)), Is.EqualTo(0));
            Assert.That(Update(other, ch).Items, Is.SameAs(Update(Abc, ch).Items), "stable instance");
        }
    }
}
