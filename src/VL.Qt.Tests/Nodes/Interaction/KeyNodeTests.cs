using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using VL.Lib.Collections;
using VL.Lib.IO;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;
using Rectangle = VL.Qt.Elements.Rectangle;

namespace VL.Qt.Tests.Nodes.Interaction
{
    using Interaction = VL.Qt.Elements.Interaction;

    /// <summary>The Key node: the handler and its properties, the decoding of EVENT_KEY and EVENT_FOCUS, the pull into the channels.</summary>
    public class KeyNodeTests
    {
        private const int QtA = 0x41, QtS = 0x53, QtLeft = 0x01000012;
        private const int Shift = InputMapping.QtShift, Control = InputMapping.QtControl;

        private RecordingSink _sink = null!;
        private Reconciler _rec = null!;

        [SetUp]
        public void SetUp()
        {
            _sink = new RecordingSink();
            _rec = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        private void Frame(Interaction? interaction)
        {
            _sink.Clear();
            _rec.Update(new Rectangle { Interaction = interaction }, SpaceMapping.Default);
        }

        private static byte[] KeyPayload(int key, int modifiers, uint flags)
        {
            var p = new byte[12];
            BinaryPrimitives.WriteInt32LittleEndian(p, key);
            BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(4), modifiers);
            BinaryPrimitives.WriteUInt32LittleEndian(p.AsSpan(8), flags);
            return p;
        }

        private static FeedbackRouterTests.Poll Key(FeedbackRouterTests.Poll poll, uint id, int key, int modifiers = 0, uint flags = 0)
            => poll.Add(Protocol.EventId.Key, id, KeyPayload(key, modifiers, flags));

        private static FeedbackRouterTests.Poll Focus(FeedbackRouterTests.Poll poll, uint id, bool focused)
            => poll.Add(Protocol.EventId.Focus, id, new[] { (byte)(focused ? 1 : 0) });

        private static (ElementFeedback Feedback, FeedbackRouter Router, uint Id) Bind()
        {
            var feedback = new ElementFeedback();
            var router = new FeedbackRouter();
            return (feedback, router, router.Acquire(new FeedbackSlot(feedback, 0)));
        }

        private static IChannel<T> Connected<T>(T initial, out List<T> values)
        {
            var channel = Channel.Create(initial);
            var list = new List<T>();
            channel.Subscribe(v => list.Add(v!));
            list.Clear();
            values = list;
            return channel;
        }

        private static void AddRecords(KeyNode node, params KeyRecord[] records)
        {
            foreach (var r in records)
                node.Core.Feedback.AddKey(0, r);
        }

        private static Interaction Chain(KeyNode node, bool focus = false, bool focusOnPress = true)
            => node.Update(null, null, null, focus, null, null, false, focusOnPress);

        [Test]
        public void Handler_Created_DefaultsNotSent()
        {
            using var key = new KeyNode(new RecordingMessages().Errors);

            Frame(Chain(key));

            Assert.That(_sink.Commands.Where(c => c.StartsWith("CREATE")), Is.EqualTo(new[] { "CREATE 1 Rectangle", $"CREATE 2 {nameof(Protocol.ElementType.KeyHandler)}" }));
            Assert.That(_sink.OfOp("SET").Where(c => c.StartsWith("SET 2")), Is.Empty, "focus on press on and Take Focus off = QtNative defaults");
        }

        [Test]
        public void Properties_OnlyChangesAreSet()
        {
            using var key = new KeyNode(new RecordingMessages().Errors);
            Frame(Chain(key, focusOnPress: false));
            Assert.That(_sink.OfOp("SET").Where(c => c.StartsWith("SET 2")), Is.EqualTo(new[] { "SET 2 FocusOnPress bool(0)" }));

            Frame(Chain(key, focusOnPress: true));
            Assert.That(_sink.OfOp("SET"), Is.EqualTo(new[] { "SET 2 FocusOnPress bool(1)" }));
        }

        [Test]
        public void Focus_IsOneFrameRequest_PerRisingEdge()
        {
            using var key = new KeyNode(new RecordingMessages().Errors);

            Frame(Chain(key, focus: true));
            Assert.That(_sink.OfOp("SET").Where(c => c.StartsWith("SET 2")), Is.EqualTo(new[] { "SET 2 TakeFocus bool(1)" }));

            Frame(Chain(key, focus: true));
            Assert.That(_sink.OfOp("SET"), Is.EqualTo(new[] { "SET 2 TakeFocus bool(0)" }), "false after the request frame, while Focus stays true");

            Frame(Chain(key, focus: true));
            Assert.That(_sink.OfOp("SET"), Is.Empty);

            Frame(Chain(key, focus: false));
            Frame(Chain(key, focus: true));
            Assert.That(_sink.OfOp("SET"), Is.EqualTo(new[] { "SET 2 TakeFocus bool(1)" }), "a new rising edge asks again");
        }

        [Test]
        public void Router_DecodesKeysWithModifiers_UnknownKeysAreDropped()
        {
            var (feedback, router, id) = Bind();
            var poll = new FeedbackRouterTests.Poll();
            Key(poll, id, QtS, Control);
            Key(poll, id, QtA, Shift | Control, Protocol.KeyRecordFlags.Release);
            Key(poll, id, 0x01001234);
            Key(poll, id, QtLeft, 0, Protocol.KeyRecordFlags.AutoRepeat);

            var result = router.Dispatch(poll.Bytes);

            Assert.That(result.Applied, Is.EqualTo(4), "an unknown key is a valid record");
            var records = new List<KeyRecord>();
            feedback.TakeKeys(records);
            Assert.That(records, Is.EqualTo(new[]
            {
                new KeyRecord(Keys.S | Keys.Control, false, false),
                new KeyRecord(Keys.A | Keys.Shift | Keys.Control, true, false),
                new KeyRecord(Keys.Left, false, true),
            }));
            records.Clear();
            feedback.TakeKeys(records);
            Assert.That(records, Is.Empty, "taken once");
        }

        [Test]
        public void Router_ShortKeyRecord_IsIgnored()
        {
            var (feedback, router, id) = Bind();

            var result = router.Dispatch(new FeedbackRouterTests.Poll().Add(Protocol.EventId.Key, id, new byte[8]).Bytes);

            Assert.That(result.Ignored, Is.EqualTo(1));
            Assert.That(feedback.TryGet(0, out _), Is.False, "no slot grown by an ignored record");
        }

        [Test]
        public void Router_PendingKeys_AreCapped()
        {
            var (feedback, router, id) = Bind();
            var poll = new FeedbackRouterTests.Poll();
            for (int i = 0; i < ElementFeedback.MaxPendingKeys + 10; i++)
                Key(poll, id, QtA);

            router.Dispatch(poll.Bytes);

            var records = new List<KeyRecord>();
            feedback.TakeKeys(records);
            Assert.That(records, Has.Count.EqualTo(ElementFeedback.MaxPendingKeys));
        }

        [Test]
        public void Router_Focus_FollowsTheBitsOfAllIds_ReleaseTakesBackAndDropsKeys()
        {
            var feedback = new ElementFeedback();
            var router = new FeedbackRouter();
            uint a = router.Acquire(new FeedbackSlot(feedback, 0));
            uint b = router.Acquire(new FeedbackSlot(feedback, 0), primary: false);

            router.Dispatch(Focus(new FeedbackRouterTests.Poll(), a, true).Bytes);
            router.Dispatch(Focus(new FeedbackRouterTests.Poll(), b, true).Bytes);
            router.Dispatch(Focus(new FeedbackRouterTests.Poll(), a, false).Bytes);
            Assert.That(feedback.IsFocused(), Is.True, "the other occurrence still has the focus");

            router.Dispatch(Key(new FeedbackRouterTests.Poll(), a, QtA).Bytes);
            router.Release(b);
            Assert.That(feedback.IsFocused(), Is.False);

            router.Release(a);
            var records = new List<KeyRecord>();
            feedback.TakeKeys(records);
            Assert.That(records, Is.Empty, "the records belong to the old handler");
        }

        [Test]
        public void Node_KeyDown_WithModifiers_EveryPressAlsoWhenEqual_AuthorQt()
        {
            using var node = new KeyNode(new RecordingMessages().Errors);
            var down = Connected(Keys.None, out var downs);
            node.Update(null, down, null, false, null, null, false, true);
            downs.Clear();

            AddRecords(node, new KeyRecord(Keys.S | Keys.Control, false, false), new KeyRecord(Keys.S | Keys.Control, false, false));
            node.Update(null, down, null, false, null, null, false, true);

            Assert.That(downs, Is.EqualTo(new[] { Keys.S | Keys.Control, Keys.S | Keys.Control }));
            Assert.That(down.LatestAuthor, Is.EqualTo("Qt"));
        }

        [Test]
        public void Node_AutoRepeat_DroppedWhenOff_KeptWhenOn()
        {
            using var node = new KeyNode(new RecordingMessages().Errors);
            var down = Connected(Keys.None, out var downs);
            var repeat = new KeyRecord(Keys.Left, false, true);

            AddRecords(node, new KeyRecord(Keys.Left, false, false), repeat, repeat);
            node.Update(null, down, null, false, null, null, false, true);
            Assert.That(downs, Is.EqualTo(new[] { Keys.Left }), "Auto Repeat off: one value per press");

            AddRecords(node, repeat, repeat);
            node.Update(null, down, null, false, null, null, true, true);
            Assert.That(downs, Is.EqualTo(new[] { Keys.Left, Keys.Left, Keys.Left }), "Auto Repeat on: the repeats too");
        }

        [Test]
        public void Node_KeyUp_OneValuePerRelease_RepeatedReleaseIgnored()
        {
            using var node = new KeyNode(new RecordingMessages().Errors);
            var up = Connected(Keys.None, out var ups);

            AddRecords(node, new KeyRecord(Keys.A, true, true), new KeyRecord(Keys.A | Keys.Shift, true, false));
            node.Update(null, null, null, false, up, null, true, true);

            Assert.That(ups, Is.EqualTo(new[] { Keys.A | Keys.Shift }));
            Assert.That(up.LatestAuthor, Is.EqualTo("Qt"));
        }

        [Test]
        public void Node_PressedKeys_InPressOrder_WithoutModifiers_WrittenOnChange()
        {
            using var node = new KeyNode(new RecordingMessages().Errors);
            var pressed = Connected(Spread<Keys>.Empty, out var writes);
            var s = node.Core.Feedback[0];
            s.FocusCount = 1;
            s.IsFocused = true;
            node.Update(null, null, null, false, null, pressed, false, true);
            writes.Clear();

            AddRecords(node, new KeyRecord(Keys.Right, false, false), new KeyRecord(Keys.S | Keys.Control, false, false), new KeyRecord(Keys.Right, false, true));
            node.Update(null, null, null, false, null, pressed, false, true);
            Assert.That(pressed.Value, Is.EqualTo(new[] { Keys.Right, Keys.S }), "press order, no modifier flags, a repeat adds nothing");
            Assert.That(pressed.LatestAuthor, Is.EqualTo("Qt"));
            int count = writes.Count;

            node.Update(null, null, null, false, null, pressed, false, true);
            Assert.That(writes, Has.Count.EqualTo(count), "no second write");

            AddRecords(node, new KeyRecord(Keys.Right, true, false));
            node.Update(null, null, null, false, null, pressed, false, true);
            Assert.That(pressed.Value, Is.EqualTo(new[] { Keys.S }));
        }

        [Test]
        public void Node_PressedKeys_EmptiedWhenTheFocusGoes_IsFocusedFollows()
        {
            using var node = new KeyNode(new RecordingMessages().Errors);
            var pressed = Connected(Spread<Keys>.Empty, out _);
            var focused = Connected(false, out _);
            var s = node.Core.Feedback[0];
            s.FocusCount = 1;
            s.IsFocused = true;
            AddRecords(node, new KeyRecord(Keys.A, false, false), new KeyRecord(Keys.B, false, false));
            node.Update(null, null, focused, false, null, pressed, false, true);
            Assert.That(pressed.Value, Is.EqualTo(new[] { Keys.A, Keys.B }));
            Assert.That(focused.Value, Is.True);
            Assert.That(focused.LatestAuthor, Is.EqualTo("Qt"));

            s.FocusCount = 0;
            s.IsFocused = false;
            node.Update(null, null, focused, false, null, pressed, false, true);

            Assert.That(pressed.Value, Is.Empty, "no key stays held");
            Assert.That(focused.Value, Is.False);
        }

        [Test]
        public void Node_Unconnected_DropsRecords_NoBacklog()
        {
            using var node = new KeyNode(new RecordingMessages().Errors);
            AddRecords(node, new KeyRecord(Keys.A, false, false));

            node.Update(null, null, null, false, null, null, false, true);

            var rest = new List<KeyRecord>();
            node.Core.Feedback.TakeKeys(rest);
            Assert.That(rest, Is.Empty);

            var down = Connected(Keys.None, out var downs);
            node.Update(null, down, null, false, null, null, false, true);
            Assert.That(downs, Is.Empty, "no flood of old keys when connected later");
        }

        [Test]
        public void Node_ChangeDetection_SameInstanceWhileNothingChanges()
        {
            using var node = new KeyNode(new RecordingMessages().Errors);
            var a = Chain(node);
            Assert.That(Chain(node), Is.SameAs(a));
            Assert.That(Chain(node, focusOnPress: false), Is.Not.SameAs(a), "another property = a new link");
        }
    }
}
