using System;
using System.Collections.Generic;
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
using Path = VL.Lib.IO.Path;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>MessageDialog node: texts and buttons, Clicked Button and Result (no selection).</summary>
    public class MessageDialogNodeTests
    {
        private const DialogButton YesNo = DialogButton.Yes | DialogButton.No;
        private MessageDialogNode _node = null!;
        private SystemDialogRig _rig = null!;

        private readonly record struct Outputs(bool Value, DialogResult Result, DialogButton Clicked, bool HasChanged);

        [SetUp]
        public void SetUp()
        {
            _node = new MessageDialogNode(new RecordingMessages().Errors);
            _rig = new SystemDialogRig(_node.Core.Feedback);
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private MessageDialog Update(out Outputs o, IChannel<bool>? open = null, string title = "", string text = "", string info = "", string details = "",
            DialogButton buttons = DialogButton.Ok, IChannel<DialogResult>? onResult = null, IChannel<DialogButton>? onClicked = null)
        {
            var d = (MessageDialog)_node.Update(open, title, text, info, details, buttons, onResult, onClicked, out bool value, out var result, out var clicked, out bool changed);
            o = new Outputs(value, result, clicked, changed);
            return d;
        }

        private string[] Frame(out Outputs o, IChannel<bool>? open = null, string title = "", string text = "", string info = "", string details = "",
            DialogButton buttons = DialogButton.Ok, IChannel<DialogResult>? onResult = null, IChannel<DialogButton>? onClicked = null)
            => _rig.Frame(Update(out o, open, title, text, info, details, buttons, onResult, onClicked));

        [Test]
        public void Defaults()
        {
            var d = Update(out var o);
            Assert.That(d.Type, Is.EqualTo(ElementType.MessageDialog));
            Assert.That((d.Open, d.Title, d.Text, d.InformativeText, d.DetailedText, d.StandardButtons), Is.EqualTo((false, "", "", "", "", DialogButton.Ok)));
            Assert.That(d.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
            Assert.That(o, Is.EqualTo(new Outputs(false, DialogResult.None, DialogButton.None, false)));
            var raw = new MessageDialog();
            Assert.That((raw.Open, raw.Title, raw.Text, raw.InformativeText, raw.DetailedText, raw.StandardButtons), Is.EqualTo((false, "", "", "", "", DialogButton.Ok)), "like QtNative");
        }

        [Test]
        public void Reconciler_DefaultsNotSent_ChangesAre_InOrder_BeforeValue()
        {
            SystemDialogContractTests.AssertCreatedWithoutSets(Frame(out _), "MessageDialog");
            Assert.That(Frame(out _), Is.Empty);

            var open = Channel.Create(true);
            Assert.That(Frame(out _, open, "Delete?", "Delete the file?", "It cannot be undone.", "File: a.txt", YesNo), Is.EqualTo(new[]
            {
                "SET 1 Title string(Delete?)", "SET 1 Text string(Delete the file?)", "SET 1 InformativeText string(It cannot be undone.)", "SET 1 DetailedText string(File: a.txt)",
                $"SET 1 StandardButtons i32({(int)YesNo})", SystemDialogRig.SetValue(true),
            }));
            Assert.That(Frame(out _, open, "Delete?", "Delete the file?", "It cannot be undone.", "File: a.txt", YesNo), Is.Empty);
            Assert.That(Frame(out _, open, "Delete?", "Delete the file?", "", "", DialogButton.Ok), Is.EqualTo(new[]
            {
                "SET 1 InformativeText string()", "SET 1 DetailedText string()", $"SET 1 StandardButtons i32({(int)DialogButton.Ok})",
            }));
        }

        [Test]
        public void ClickedButton_ResultAndOpen_FromTheRecord_NoEcho()
        {
            var open = Channel.Create(true);
            var result = ChannelsOf(DialogResult.None, out var results);
            var clicked = ChannelsOf(DialogButton.None, out var buttons);
            Frame(out _, open, "", "Sure?", "", "", YesNo, result, clicked);
            results.Clear();

            var res = _rig.Dispatch(_rig.Close(DialogButton.Yes, DialogResult.Accepted, null, 0));
            Assert.That((res.Applied, res.Ignored), Is.EqualTo((2, 0)));
            var cmds = Frame(out var o, open, "", "Sure?", "", "", YesNo, result, clicked);
            Assert.That(o, Is.EqualTo(new Outputs(false, DialogResult.Accepted, DialogButton.Yes, true)));
            Assert.That(cmds, Is.EqualTo(new[] { SystemDialogRig.SetValue(false) }));
            Assert.That((open.Value, open.LatestAuthor), Is.EqualTo((false, "Qt")));
            Assert.That((result.Value, result.LatestAuthor, clicked.Value, clicked.LatestAuthor), Is.EqualTo((DialogResult.Accepted, "Qt", DialogButton.Yes, "Qt")));
            Assert.That(results, Is.EqualTo(new[] { DialogResult.Accepted }));
            Assert.That(buttons, Is.EqualTo(new[] { DialogButton.Yes }));

            Frame(out o, open, "", "Sure?", "", "", YesNo, result, clicked);
            Assert.That(o, Is.EqualTo(new Outputs(false, DialogResult.Accepted, DialogButton.Yes, false)), "Has Changed one frame, Result and Clicked Button stay");
        }

        [Test]
        public void No_IsRejected_WithItsButton()
        {
            var open = Channel.Create(true);
            Frame(out _, open, "", "Sure?", "", "", YesNo);
            _rig.Dispatch(_rig.Close(DialogButton.No, DialogResult.Rejected, null, 0));
            Frame(out var o, open, "", "Sure?", "", "", YesNo);
            Assert.That(o, Is.EqualTo(new Outputs(false, DialogResult.Rejected, DialogButton.No, true)));
        }

        [Test]
        public void ClosedByEscapeOrWindowClose_RejectedWithButtonNone()
        {
            var open = Channel.Create(true);
            var clicked = ChannelsOf(DialogButton.Ok, out var buttons);
            Frame(out _, open, onClicked: clicked);
            buttons.Clear();
            _rig.Cancel();
            Frame(out var o, open, onClicked: clicked);
            Assert.That(o, Is.EqualTo(new Outputs(false, DialogResult.Rejected, DialogButton.None, true)));
            Assert.That(buttons, Is.EqualTo(new[] { DialogButton.None }));
        }

        [Test]
        public void ResultStaysUntilTheNextOpen_ThenIsNone_AndNoSelectionIsExpected()
        {
            var open = Channel.Create(true);
            Frame(out _, open);
            _rig.Dispatch(_rig.Close(DialogButton.Ok, DialogResult.Accepted, null, 0));
            Frame(out _, open);
            Frame(out var o, open);
            Assert.That((o.Result, o.Clicked), Is.EqualTo((DialogResult.Accepted, DialogButton.Ok)));
            open.Value = true;
            Frame(out o, open);
            Assert.That(o, Is.EqualTo(new Outputs(true, DialogResult.None, DialogButton.None, false)));
        }

        [Test]
        public void SelectionEvent_IsIgnoredByTheNode_NoSelectionOutputs()
        {
            // QtNative sends none for a MessageDialog; a stray one is taken by the router and has no effect.
            var open = Channel.Create(true);
            Frame(out _, open);
            _rig.Dispatch(_rig.Close(DialogButton.Ok, DialogResult.Accepted, SystemDialogRig.StringList("C:/x"), Protocol.ValueType.List));
            Frame(out var o, open);
            Assert.That(o, Is.EqualTo(new Outputs(false, DialogResult.Accepted, DialogButton.Ok, true)));
        }

        [Test]
        public void ShortDialogRecord_IsDropped()
        {
            var open = Channel.Create(true);
            Frame(out _, open);
            var res = _rig.Dispatch(new FeedbackRouterTests.Poll().Add(Protocol.EventId.Dialog, _rig.Handle, new byte[4]));
            Assert.That((res.Applied, res.Ignored), Is.EqualTo((0, 1)));
            Frame(out var o, open);
            Assert.That(o, Is.EqualTo(new Outputs(true, DialogResult.None, DialogButton.None, false)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var open = Channel.Create(true);
            var result = Channel.Create(DialogResult.None);
            var clicked = Channel.Create(DialogButton.None);
            for (int i = 0; i < 100; i++) Update(out _, open, "t", "m", "i", "d", YesNo, result, clicked);
            Assert.That(Allocations.Fewest(() => Update(out _, open, "t", "m", "i", "d", YesNo, result, clicked)), Is.EqualTo(0));
        }

        private static IChannel<T> ChannelsOf<T>(T initial, out List<T> values) => SystemDialogContractTests.Connected(initial, out values);
    }
}
