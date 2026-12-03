using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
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
    /// <summary>
    /// Dialog node and DialogState: description, everything before VALUE, the result that stays until the next open, the channels that get
    /// every click, no echo for a close from the patch.
    /// </summary>
    public class DialogNodeTests
    {
        private const DialogButton OkCancel = DialogButton.Ok | DialogButton.Cancel;
        private static readonly Vector2 DefaultSize = new(4, 3);
        private static readonly ClosePolicy Both = ClosePolicy.Escape | ClosePolicy.ClickOutside;
        private static readonly Spread<IElement?> Content = Spread.Create<IElement?>(new Rectangle());
        private DialogNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new DialogNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter();
            _handle = _registry.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private readonly record struct Outputs(bool Value, DialogResult Result, DialogButton Clicked, bool HasChanged);

        private Dialog Update(out Outputs o, IChannel<bool>? open = null, IChannel<DialogResult>? onResult = null, IChannel<DialogButton>? onClicked = null, string title = "",
            DialogButton buttons = OkCancel, bool modal = true, ClosePolicy closePolicy = ClosePolicy.Escape | ClosePolicy.ClickOutside, bool enabled = true, bool autoSize = true)
        {
            var d = (Dialog)_node.Update(Content, autoSize, DefaultSize, open, title, buttons, modal, closePolicy, enabled, 1, null, null, onResult, onClicked,
                out bool value, out var result, out var clicked, out bool changed, out _);
            o = new Outputs(value, result, clicked, changed);
            return d;
        }

        private Outputs Run(IChannel<bool>? open = null, IChannel<DialogResult>? onResult = null, IChannel<DialogButton>? onClicked = null)
        {
            Update(out var o, open, onResult, onClicked);
            return o;
        }

        private string[] Frame(out Outputs o, IChannel<bool>? open = null, IChannel<DialogResult>? onResult = null, IChannel<DialogButton>? onClicked = null, string title = "",
            DialogButton buttons = OkCancel, bool modal = true, ClosePolicy closePolicy = ClosePolicy.Escape | ClosePolicy.ClickOutside, bool enabled = true, bool autoSize = true)
        {
            _sink.Clear();
            _reconciler.Update(Update(out o, open, onResult, onClicked, title, buttons, modal, closePolicy, enabled, autoSize), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private string[] Frame(IChannel<bool>? open = null) => Frame(out _, open);

        private static byte[] DialogPayload(DialogButton button, DialogResult result)
        {
            var p = new byte[8];
            BinaryPrimitives.WriteUInt32LittleEndian(p, (uint)button);
            BinaryPrimitives.WriteUInt32LittleEndian(p.AsSpan(4), (uint)result);
            return p;
        }

        private static FeedbackRouterTests.Poll Click(FeedbackRouterTests.Poll poll, uint handle, DialogButton button, DialogResult result)
            => poll.Add(Protocol.EventId.Dialog, handle, DialogPayload(button, result));

        private static FeedbackRouterTests.Poll Closed(FeedbackRouterTests.Poll poll, uint handle)
            => poll.Value(handle, Protocol.ValueType.Bool, new byte[] { 0 });

        // What QtNative sends for a click on a closing button: the record, then the value event of the close.
        private void QtClosesWith(DialogButton button, DialogResult result)
            => _registry.Dispatch(Closed(Click(new FeedbackRouterTests.Poll(), _handle, button, result), _handle).Bytes);

        private void QtRecords(params (DialogButton Button, DialogResult Result)[] records)
        {
            var poll = new FeedbackRouterTests.Poll();
            foreach (var (b, r) in records)
                Click(poll, _handle, b, r);
            _registry.Dispatch(poll.Bytes);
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

        private static string SetValue(bool v) => $"SET 1 Value bool({(v ? 1 : 0)})";

        [Test]
        public void Defaults()
        {
            var d = Update(out var o);
            Assert.That(d.Type, Is.EqualTo(ElementType.Dialog));
            Assert.That((ushort)ElementType.Dialog, Is.EqualTo(Protocol.ElementType.Dialog));
            Assert.That((ushort)ElementType.Dialog, Is.EqualTo((ushort)50));
            Assert.That((d.Open, d.Title, d.StandardButtons, d.Modal, d.ClosePolicy, d.Enabled, d.AutoSize), Is.EqualTo((false, "", OkCancel, true, Both, true, true)));
            Assert.That(o, Is.EqualTo(new Outputs(false, DialogResult.None, DialogButton.None, false)));
            var raw = new Dialog();
            Assert.That((raw.Open, raw.Title, raw.StandardButtons, raw.Modal, raw.ClosePolicy, raw.Enabled, raw.AutoSize), Is.EqualTo((false, "", OkCancel, true, Both, true, true)), "like QtNative");
            Assert.That(d.Children.Length, Is.EqualTo(1));
            Assert.That(d.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void DialogButton_HasTheQtStandardButtonValues()
        {
            Assert.That(new[]
            {
                DialogButton.Ok, DialogButton.Save, DialogButton.Yes, DialogButton.No, DialogButton.Abort, DialogButton.Retry, DialogButton.Ignore, DialogButton.Close,
                DialogButton.Cancel, DialogButton.Discard, DialogButton.Help, DialogButton.Apply, DialogButton.Reset,
            }.Select(b => (int)b), Is.EqualTo(new[]
            {
                0x400, 0x800, 0x4000, 0x10000, 0x40000, 0x80000, 0x100000, 0x200000, 0x400000, 0x800000, 0x1000000, 0x2000000, 0x4000000,
            }));
            Assert.That((int)DialogButton.None, Is.Zero);
            Assert.That(typeof(DialogButton).IsDefined(typeof(FlagsAttribute), false), Is.True);
            Assert.That(typeof(ClosePolicy).IsDefined(typeof(FlagsAttribute), false), Is.True);
        }

        [Test]
        public void DialogResult_FollowsTheProtocol()
        {
            Assert.That(new[] { DialogResult.None, DialogResult.Accepted, DialogResult.Rejected }.Select(r => (uint)r),
                Is.EqualTo(new[] { Protocol.DialogResult.None, Protocol.DialogResult.Accepted, Protocol.DialogResult.Rejected }));
            Assert.That((uint)Protocol.EventId.Dialog, Is.EqualTo(24u));
        }

        [Test]
        public void Reconciler_ChangeDetection_DefaultsNotSent_ChangesAre()
        {
            var cmds = Frame();
            Assert.That(cmds, Does.Contain("CREATE 1 Dialog"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 ", StringComparison.Ordinal) && !c.StartsWith("SET 1 AutoSize ", StringComparison.Ordinal) && !c.StartsWith("SET 1 Size ", StringComparison.Ordinal)),
                Is.Empty, "closed, no title, Ok and Cancel, modal, Escape and click outside, enabled: QtNative's defaults");

            Assert.That(Frame(), Is.Empty);
            Assert.That(Frame(out _, null, null, null, "Sure?", DialogButton.Yes | DialogButton.No, false, ClosePolicy.None, false, false), Is.EqualTo(new[]
            {
                "SET 1 AutoSize bool(0)", "SET 1 Title string(Sure?)", $"SET 1 StandardButtons i32({(int)(DialogButton.Yes | DialogButton.No)})", "SET 1 Modal bool(0)",
                "SET 1 ClosePolicy i32(0)", "SET 1 Enabled bool(0)",
            }));
            Assert.That(Frame(out _, null, null, null, "Sure?", DialogButton.None, false, ClosePolicy.Escape, false, false),
                Is.EqualTo(new[] { "SET 1 StandardButtons i32(0)", "SET 1 ClosePolicy i32(16)" }));
            Assert.That(Frame(out _, null, null, null, "", DialogButton.None, false, ClosePolicy.Escape, false, false), Is.EqualTo(new[] { "SET 1 Title string()" }));
        }

        [Test]
        public void EverythingIsSentBeforeValue()
        {
            var ch = Channel.Create(false);
            Frame(ch);
            ch.Value = true;
            var cmds = Frame(out var o, ch, null, null, "Delete?", DialogButton.Yes | DialogButton.No, false, ClosePolicy.Escape);
            Assert.That(o.Value, Is.True);
            Assert.That(cmds, Is.EqualTo(new[]
            {
                "SET 1 Title string(Delete?)", $"SET 1 StandardButtons i32({(int)(DialogButton.Yes | DialogButton.No)})", "SET 1 Modal bool(0)", "SET 1 ClosePolicy i32(16)", SetValue(true),
            }));
        }

        [Test]
        public void OpenAtStart_IsSentOnCreate()
        {
            var cmds = Frame(Channel.Create(true));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Value ", StringComparison.Ordinal)), Is.EqualTo(new[] { SetValue(true) }));
        }

        [Test]
        public void OpenAndCloseFromThePatch_NoHasChanged_NoEcho_NoEvents()
        {
            var open = Channel.Create(false);
            var result = Connected(DialogResult.None, out var results);
            var clicked = Connected(DialogButton.None, out var buttons);
            Frame(out _, open, result, clicked);

            open.Value = true;
            Assert.That(Frame(out var o, open, result, clicked), Is.EqualTo(new[] { SetValue(true) }));
            Assert.That(o, Is.EqualTo(new Outputs(true, DialogResult.None, DialogButton.None, false)), "a patch change is no Has Changed");

            open.Value = false;
            Assert.That(Frame(out o, open, result, clicked), Is.EqualTo(new[] { SetValue(false) }));
            Assert.That(o, Is.EqualTo(new Outputs(false, DialogResult.None, DialogButton.None, false)));
            Assert.That(results, Is.Empty);
            Assert.That(buttons, Is.Empty);
            Assert.That(Frame(out _, open), Is.Empty);
        }

        [Test]
        public void ClosedByAButton_WritesOpenAuthorQt_ResultAndButton_HasChangedOneFrame_NoEcho()
        {
            var open = Channel.Create(true);
            var result = Connected(DialogResult.None, out var results);
            var clicked = Connected(DialogButton.None, out var buttons);
            Frame(out _, open, result, clicked);
            results.Clear();

            QtClosesWith(DialogButton.Ok, DialogResult.Accepted);
            var cmds = Frame(out var o, open, result, clicked);
            Assert.That(o, Is.EqualTo(new Outputs(false, DialogResult.Accepted, DialogButton.Ok, true)));
            Assert.That((open.Value, open.LatestAuthor), Is.EqualTo((false, "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(false) }), "the element describes the new state; QtNative does not echo it");
            Assert.That((result.Value, result.LatestAuthor), Is.EqualTo((DialogResult.Accepted, "Qt")));
            Assert.That(results, Is.EqualTo(new[] { DialogResult.Accepted }));
            Assert.That((clicked.Value, clicked.LatestAuthor), Is.EqualTo((DialogButton.Ok, "Qt")));
            Assert.That(buttons, Is.EqualTo(new[] { DialogButton.Ok }));

            cmds = Frame(out o, open, result, clicked);
            Assert.That(o, Is.EqualTo(new Outputs(false, DialogResult.Accepted, DialogButton.Ok, false)), "Has Changed for one frame, Result and Clicked Button stay");
            Assert.That(cmds, Is.Empty);
            Assert.That((results.Count, buttons.Count), Is.EqualTo((1, 1)), "nothing written again");
        }

        [Test]
        public void ClosedByEscapeOrOutside_RejectedWithoutButton()
        {
            var open = Channel.Create(true);
            var result = Connected(DialogResult.None, out var results);
            var clicked = Connected(DialogButton.Ok, out var buttons);
            Frame(out _, open, result, clicked);
            results.Clear();

            QtClosesWith(DialogButton.None, DialogResult.Rejected);
            Frame(out var o, open, result, clicked);
            Assert.That(o, Is.EqualTo(new Outputs(false, DialogResult.Rejected, DialogButton.None, true)));
            Assert.That(results, Is.EqualTo(new[] { DialogResult.Rejected }));
            Assert.That(buttons, Is.EqualTo(new[] { DialogButton.None }), "None for Escape and a click outside");
            Assert.That((open.Value, open.LatestAuthor), Is.EqualTo((false, "Qt")));
        }

        [Test]
        public void ResultStaysUntilTheNextOpen_ThenIsNone()
        {
            var open = Channel.Create(true);
            var result = Connected(DialogResult.None, out var results);
            var clicked = Connected(DialogButton.None, out var buttons);
            Frame(out _, open, result, clicked);

            QtClosesWith(DialogButton.Cancel, DialogResult.Rejected);
            Frame(out _, open, result, clicked);
            for (int i = 0; i < 3; i++)
            {
                Frame(out var still, open, result, clicked);
                Assert.That((still.Result, still.Clicked, still.Value), Is.EqualTo((DialogResult.Rejected, DialogButton.Cancel, false)), $"frame {i}: stays after the close");
            }

            // patch opens it again: Result is None from this frame on, also on the channels
            results.Clear();
            buttons.Clear();
            open.Value = true;
            var cmds = Frame(out var o, open, result, clicked);
            Assert.That(o, Is.EqualTo(new Outputs(true, DialogResult.None, DialogButton.None, false)));
            Assert.That((result.Value, result.LatestAuthor), Is.EqualTo((DialogResult.None, "Qt")));
            Assert.That(results, Is.EqualTo(new[] { DialogResult.None }));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(true) }));
            Assert.That(clicked.Value, Is.EqualTo(DialogButton.Cancel), "Clicked Button is an event channel: it is not reset");

            Frame(out o, open, result, clicked);
            Assert.That(o.Result, Is.EqualTo(DialogResult.None));
            Assert.That(results, Is.EqualTo(new[] { DialogResult.None }), "reset once");
        }

        [Test]
        public void OpenedFromAClosedResult_WithoutResultChannel_OutputsAreReset()
        {
            var open = Channel.Create(true);
            Frame(out _, open);
            QtClosesWith(DialogButton.Yes, DialogResult.Accepted);
            Frame(out var o, open);
            Assert.That((o.Result, o.Clicked), Is.EqualTo((DialogResult.Accepted, DialogButton.Yes)));
            Frame(out o, open);
            Assert.That((o.Result, o.Clicked), Is.EqualTo((DialogResult.Accepted, DialogButton.Yes)), "stays");
            open.Value = true;
            Frame(out o, open);
            Assert.That((o.Result, o.Clicked, o.Value), Is.EqualTo((DialogResult.None, DialogButton.None, true)));
        }

        [Test]
        public void PatchWritesFalseWhileClosed_ResultStaysUntilTheNextOpen()
        {
            // Closed by Qt as Accepted; the patch then writes false again: nothing happens, the result stays.
            var open = Channel.Create(true);
            var result = Connected(DialogResult.None, out var results);
            Frame(out _, open, result);
            QtClosesWith(DialogButton.Ok, DialogResult.Accepted);
            Frame(out var o, open, result);
            Assert.That(o.Result, Is.EqualTo(DialogResult.Accepted));
            results.Clear();

            open.Value = false;
            Frame(out o, open, result);
            Assert.That((o.Result, o.HasChanged), Is.EqualTo((DialogResult.Accepted, false)));
            Assert.That(results, Is.Empty);
        }

        [Test]
        public void ClickedButtonChannel_GetsEveryClick_AlsoTheSameButtonTwice()
        {
            var open = Channel.Create(true);
            var result = Connected(DialogResult.None, out var results);
            var clicked = Connected(DialogButton.None, out var buttons);
            Frame(out _, open, result, clicked);
            results.Clear();

            // Apply leaves the dialog open: no result, no Value event.
            QtRecords((DialogButton.Apply, DialogResult.None), (DialogButton.Apply, DialogResult.None));
            Frame(out var o, open, result, clicked);
            Assert.That(buttons, Is.EqualTo(new[] { DialogButton.Apply, DialogButton.Apply }), "both clicks in one frame");
            Assert.That(results, Is.Empty);
            Assert.That(o, Is.EqualTo(new Outputs(true, DialogResult.None, DialogButton.Apply, true)));
            Assert.That(open.Value, Is.True);

            // next frame, again the same button
            QtRecords((DialogButton.Apply, DialogResult.None));
            Frame(out o, open, result, clicked);
            Assert.That(buttons, Is.EqualTo(new[] { DialogButton.Apply, DialogButton.Apply, DialogButton.Apply }));
            Assert.That(o.HasChanged, Is.True);

            // one frame without a click: Has Changed is off, nothing written
            Frame(out o, open, result, clicked);
            Assert.That((o.HasChanged, buttons.Count), Is.EqualTo((false, 3)));
        }

        [Test]
        public void ResultChannel_GetsEveryClose_AlsoTheSameResultTwice()
        {
            var open = Channel.Create(true);
            var result = Connected(DialogResult.None, out var results);
            Frame(out _, open, result);
            results.Clear();

            QtClosesWith(DialogButton.Ok, DialogResult.Accepted);
            Frame(out _, open, result);
            open.Value = true;
            Frame(out _, open, result);
            QtClosesWith(DialogButton.Ok, DialogResult.Accepted);
            Frame(out _, open, result);
            Assert.That(results, Is.EqualTo(new[] { DialogResult.Accepted, DialogResult.None, DialogResult.Accepted }));
        }

        [Test]
        public void RecordsInOneFrame_AreAllReported_InOrder_LastOneIsTheOutput()
        {
            var open = Channel.Create(true);
            var result = Connected(DialogResult.None, out var results);
            var clicked = Connected(DialogButton.None, out var buttons);
            Frame(out _, open, result, clicked);
            results.Clear();

            QtRecords((DialogButton.Reset, DialogResult.None), (DialogButton.Discard, DialogResult.None), (DialogButton.Retry, DialogResult.Accepted));
            _registry.Dispatch(Closed(new FeedbackRouterTests.Poll(), _handle).Bytes);
            Frame(out var o, open, result, clicked);
            Assert.That(buttons, Is.EqualTo(new[] { DialogButton.Reset, DialogButton.Discard, DialogButton.Retry }));
            Assert.That(results, Is.EqualTo(new[] { DialogResult.Accepted }), "records that leave it open have no result");
            Assert.That(o, Is.EqualTo(new Outputs(false, DialogResult.Accepted, DialogButton.Retry, true)));
        }

        [Test]
        public void WithoutChannels_OutputsFollowTheRecords()
        {
            Frame();
            QtRecords((DialogButton.Help, DialogResult.None));
            Frame(out var o);
            Assert.That((o.Result, o.Clicked, o.HasChanged), Is.EqualTo((DialogResult.None, DialogButton.Help, true)));
            QtClosesWith(DialogButton.No, DialogResult.Rejected);
            Frame(out o);
            Assert.That((o.Result, o.Clicked, o.HasChanged), Is.EqualTo((DialogResult.Rejected, DialogButton.No, true)));
            Frame(out o);
            Assert.That((o.Result, o.Clicked, o.HasChanged), Is.EqualTo((DialogResult.Rejected, DialogButton.No, false)));
        }

        [Test]
        public void Router_QueuesRecordsInOrder_DropsShortPayloads_AndCapsTheQueue()
        {
            var feedback = new ElementFeedback();
            var router = new FeedbackRouter();
            uint h = router.Acquire(new FeedbackSlot(feedback, 0));

            var poll = new FeedbackRouterTests.Poll();
            Click(poll, h, DialogButton.Ok, DialogResult.Accepted);
            Click(poll, h, DialogButton.Ok, DialogResult.Accepted);
            poll.Add(Protocol.EventId.Dialog, h, new byte[4]);
            Click(poll, h, DialogButton.None, DialogResult.Rejected);
            var res = router.Dispatch(poll.Bytes);
            Assert.That((res.Applied, res.Ignored), Is.EqualTo((3, 1)));

            var taken = new List<DialogRecord>();
            feedback.TakeDialogRecords(taken);
            Assert.That(taken, Is.EqualTo(new[]
            {
                new DialogRecord(DialogButton.Ok, DialogResult.Accepted), new DialogRecord(DialogButton.Ok, DialogResult.Accepted), new DialogRecord(DialogButton.None, DialogResult.Rejected),
            }));
            taken.Clear();
            feedback.TakeDialogRecords(taken);
            Assert.That(taken, Is.Empty, "taken once");

            // a node that never takes them keeps a bounded queue
            var many = new FeedbackRouterTests.Poll();
            for (int i = 0; i < ElementFeedback.MaxPendingDialogRecords + 10; i++)
                Click(many, h, DialogButton.Apply, DialogResult.None);
            router.Dispatch(many.Bytes);
            feedback.TakeDialogRecords(taken);
            Assert.That(taken.Count, Is.EqualTo(ElementFeedback.MaxPendingDialogRecords));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var open = Channel.Create(true);
            var result = Channel.Create(DialogResult.None);
            var clicked = Channel.Create(DialogButton.None);
            for (int i = 0; i < 100; i++) Run(open, result, clicked);
            Assert.That(Allocations.Fewest(() => Run(open, result, clicked)), Is.EqualTo(0));
        }

        [Test]
        public void Spectral_SpreadChildren_AndPins()
        {
            var a = new Rectangle { Size = new Vector2(1, 0.5f) };
            var b = new Rectangle { Size = new Vector2(2, 1) };
            using var n = new DialogSpectralNode(UnexpectedMessages.Store());
            var open = Channel.Create(true);
            var d = (Dialog)n.Update(Spread.Create<IElement?>(a, null, b), false, new Vector2(5, 4), open, "Title", DialogButton.Close, false, ClosePolicy.Escape, false,
                0.5f, null, null, null, null, out bool value, out var result, out var clicked, out bool changed, out _);
            Assert.That(d.Children, Is.EqualTo(new Element[] { a, b }));
            Assert.That((d.Open, d.Title, d.StandardButtons, d.Modal, d.ClosePolicy, d.Enabled, d.AutoSize), Is.EqualTo((true, "Title", DialogButton.Close, false, ClosePolicy.Escape, false, false)));
            Assert.That((value, result, clicked, changed), Is.EqualTo((true, DialogResult.None, DialogButton.None, false)));
            Assert.That(d.Type, Is.EqualTo(ElementType.Dialog));
        }

        [Test]
        public void Spectral_ChannelsAndRecords_LikeTheNode()
        {
            using var n = new DialogSpectralNode(UnexpectedMessages.Store());
            var open = Channel.Create(true);
            var result = Channel.Create(DialogResult.None);
            var clicked = Channel.Create(DialogButton.None);
            var registry = new FeedbackRouter();
            uint h = registry.Acquire(Run().Feedback);
            registry.Dispatch(Closed(Click(new FeedbackRouterTests.Poll(), h, DialogButton.Cancel, DialogResult.Rejected), h).Bytes);
            Run();
            Assert.That((open.Value, open.LatestAuthor, result.Value, result.LatestAuthor, clicked.Value, clicked.LatestAuthor),
                Is.EqualTo((false, "Qt", DialogResult.Rejected, "Qt", DialogButton.Cancel, "Qt")));

            Element Run() => (Element)n.Update(Spread<IElement?>.Empty, true, DefaultSize, open, "", OkCancel, true, Both, true, 1, null, null, result, clicked,
                out _, out _, out _, out _, out _);
        }

        // vvvv reads a DefaultValue(Type, string) with the type's TypeConverter; a form it cannot read leaves the pin at default(T).
        [TestCase(typeof(PopupNode))]
        [TestCase(typeof(PopupSpectralNode))]
        [TestCase(typeof(DialogNode))]
        [TestCase(typeof(DialogSpectralNode))]
        public void ClosePolicyPin_DefaultIsReadableAsBothFlags(Type node)
        {
            var parameter = UpdateParameter(node, "closePolicy");
            Assert.That(PinReflection.DefaultOf(parameter), Is.EqualTo(Both));
            Assert.That(TypeDescriptor.GetConverter(typeof(ClosePolicy)).ConvertFromInvariantString("Escape, ClickOutside"), Is.EqualTo(Both));
            Assert.That(PinReflection.DefaultOf(parameter), Is.Not.EqualTo(ClosePolicy.None), "not default(T)");
        }

        [TestCase(typeof(DialogNode))]
        [TestCase(typeof(DialogSpectralNode))]
        public void StandardButtonsPin_DefaultIsReadableAsOkAndCancel(Type node)
        {
            var parameter = UpdateParameter(node, "standardButtons");
            var attribute = parameter.GetCustomAttribute<DefaultValueAttribute>();
            Assert.That(attribute, Is.Not.Null);
            // DefaultValueAttribute(Type, string) swallows a conversion error and leaves Value null.
            Assert.That(attribute!.Value, Is.Not.Null, "the string is readable by the enum's converter");
            Assert.That(attribute.Value, Is.EqualTo(OkCancel));
            Assert.That(TypeDescriptor.GetConverter(typeof(DialogButton)).ConvertFromInvariantString("Ok, Cancel"), Is.EqualTo(OkCancel));
            Assert.That(PinReflection.DefaultOf(parameter), Is.Not.EqualTo(DialogButton.None), "not default(T)");
            Assert.That(new Dialog().StandardButtons, Is.EqualTo(PinReflection.DefaultOf(parameter)), "the pin and the element agree");
        }

        [TestCase(typeof(PopupNode), "modal", false)]
        [TestCase(typeof(PopupSpectralNode), "modal", false)]
        [TestCase(typeof(DialogNode), "modal", true)]
        [TestCase(typeof(DialogSpectralNode), "modal", true)]
        public void ModalPin_DefaultMatchesTheElement(Type node, string pin, bool expected)
        {
            Assert.That(PinReflection.DefaultOf(UpdateParameter(node, pin)), Is.EqualTo(expected));
            Assert.That(node.Name.StartsWith("Popup", StringComparison.Ordinal) ? new Popup().Modal : new Dialog().Modal, Is.EqualTo(expected));
        }

        private static ParameterInfo UpdateParameter(Type node, string name)
            => node.GetMethod("Update")!.GetParameters().Single(p => p.Name == name);
    }
}
