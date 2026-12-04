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
    /// <summary>FileDialog node: description, change detection, Path and Paths of an accepted close, cancel, bad payloads.</summary>
    public class FileDialogNodeTests
    {
        private FileDialogNode _node = null!;
        private SystemDialogRig _rig = null!;

        private readonly record struct Outputs(bool Value, string Path, string Paths, DialogResult Result, bool HasChanged);

        [SetUp]
        public void SetUp()
        {
            _node = new FileDialogNode(new RecordingMessages().Errors);
            _rig = new SystemDialogRig(_node.Core.Feedback);
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private FileDialog Update(out Outputs o, IChannel<bool>? open = null, string title = "", FileDialogMode mode = FileDialogMode.Open,
            Spread<string>? filters = null, string folder = "", string selected = "")
        {
            var d = (FileDialog)_node.Update(open, title, mode, filters, folder.Length == 0 ? null : new Path(folder), selected.Length == 0 ? null : new Path(selected),
                out bool value, out var path, out var paths, out var result, out bool changed);
            o = new Outputs(value, path.Value, string.Join("|", paths.Select(p => p.Value)), result, changed);
            return d;
        }

        private string[] Frame(out Outputs o, IChannel<bool>? open = null, string title = "", FileDialogMode mode = FileDialogMode.Open, Spread<string>? filters = null,
            string folder = "", string selected = "")
            => _rig.Frame(Update(out o, open, title, mode, filters, folder, selected));

        private string[] Frame(IChannel<bool>? open = null) => Frame(out _, open);

        private DispatchResult AcceptWith(params string[] paths) => _rig.Accept(DialogButton.None, SystemDialogRig.StringList(paths), Protocol.ValueType.List);

        [Test]
        public void Defaults()
        {
            var d = Update(out var o);
            Assert.That(d.Type, Is.EqualTo(ElementType.FileDialog));
            Assert.That((d.Open, d.Title, d.FileMode, d.CurrentFolder, d.SelectedFile), Is.EqualTo((false, "", FileDialogMode.Open, "", "")));
            Assert.That(d.NameFilters, Is.Empty);
            Assert.That(d.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
            Assert.That(o, Is.EqualTo(new Outputs(false, "", "", DialogResult.None, false)));
            var raw = new FileDialog();
            Assert.That((raw.Open, raw.Title, raw.FileMode, raw.CurrentFolder, raw.SelectedFile, raw.NameFilters.Count), Is.EqualTo((false, "", FileDialogMode.Open, "", "", 0)), "like QtNative");
        }

        [Test]
        public void Reconciler_DefaultsNotSent_ChangesAre_InOrder_BeforeValue()
        {
            var cmds = Frame();
            SystemDialogContractTests.AssertCreatedWithoutSets(cmds, "FileDialog");
            Assert.That(Frame(), Is.Empty);

            var open = Channel.Create(false);
            Frame(open);
            open.Value = true;
            Assert.That(Frame(out _, open, "Open image", FileDialogMode.OpenMultiple, Spread.Create("Images (*.png *.jpg)", "All (*)"), "C:/data", "a.png"), Is.EqualTo(new[]
            {
                "SET 1 Title string(Open image)", $"SET 1 FileMode i32({(int)FileDialogMode.OpenMultiple})", "SET 1 NameFilters strings(Images (*.png *.jpg),All (*))",
                "SET 1 CurrentFolder string(C:/data)", "SET 1 SelectedFile string(a.png)", SystemDialogRig.SetValue(true),
            }), "everything before Value: the open already has the new settings");
        }

        [Test]
        public void Reconciler_EachSettingOnItsOwn()
        {
            Frame();
            Assert.That(Frame(out _, null, "T"), Is.EqualTo(new[] { "SET 1 Title string(T)" }));
            Assert.That(Frame(out _, null, "T", FileDialogMode.Save), Is.EqualTo(new[] { "SET 1 FileMode i32(2)" }));
            Assert.That(Frame(out _, null, "T", FileDialogMode.Save, Spread.Create("Text (*.txt)")), Is.EqualTo(new[] { "SET 1 NameFilters strings(Text (*.txt))" }));
            Assert.That(Frame(out _, null, "T", FileDialogMode.Save, Spread.Create("Text (*.txt)")), Is.Empty, "an equal list is no change");
            Assert.That(Frame(out _, null, "T", FileDialogMode.Save, Spread.Create("Text (*.txt)"), "D:/x"), Is.EqualTo(new[] { "SET 1 CurrentFolder string(D:/x)" }));
            Assert.That(Frame(out _, null, "T", FileDialogMode.Save, Spread.Create("Text (*.txt)"), "D:/x", "out.txt"), Is.EqualTo(new[] { "SET 1 SelectedFile string(out.txt)" }));
            Assert.That(Frame(out _, null, "T", FileDialogMode.Save, Spread<string>.Empty, "D:/x", "out.txt"), Is.EqualTo(new[] { "SET 1 NameFilters strings()" }), "back to all files");
            Assert.That(Frame(out _, null, "", FileDialogMode.Open, null, "", ""), Is.EqualTo(new[]
            {
                "SET 1 Title string()", "SET 1 FileMode i32(0)", "SET 1 CurrentFolder string()", "SET 1 SelectedFile string()",
            }));
        }

        [Test]
        public void Accepted_PathsAndPath_OpenWrittenWithAuthorQt_NoEcho_HasChangedOneFrame()
        {
            var open = Channel.Create(true);
            Frame(out _, open);

            var res = AcceptWith("C:/data/a.png");
            Assert.That((res.Applied, res.Ignored), Is.EqualTo((3, 0)));
            var cmds = Frame(out var o, open);
            Assert.That(o, Is.EqualTo(new Outputs(false, "C:/data/a.png", "C:/data/a.png", DialogResult.Accepted, true)));
            Assert.That((open.Value, open.LatestAuthor), Is.EqualTo((false, "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SystemDialogRig.SetValue(false) }), "the element describes the new state; QtNative does not echo it");

            Assert.That(Frame(out o, open), Is.Empty);
            Assert.That(o, Is.EqualTo(new Outputs(false, "C:/data/a.png", "C:/data/a.png", DialogResult.Accepted, false)), "Has Changed one frame; Path and Result stay");
        }

        [Test]
        public void OpenMultiple_PathIsTheFirst_PathsAreAll()
        {
            var open = Channel.Create(true);
            Frame(out _, open, "", FileDialogMode.OpenMultiple);
            AcceptWith("C:/a.png", "C:/b ä.png", "C:/c.png");
            Frame(out var o, open, "", FileDialogMode.OpenMultiple);
            Assert.That((o.Path, o.Paths), Is.EqualTo(("C:/a.png", "C:/a.png|C:/b ä.png|C:/c.png")));
        }

        [Test]
        public void Cancel_KeepsTheLastSelection_ResultIsRejected()
        {
            var open = Channel.Create(true);
            Frame(out _, open);
            AcceptWith("C:/a.png");
            Frame(out _, open);

            open.Value = true;
            Frame(out var o, open);
            Assert.That((o.Result, o.Path), Is.EqualTo((DialogResult.None, "C:/a.png")), "opened again: Result None, the path stays");

            var res = _rig.Cancel();
            Assert.That((res.Applied, res.Ignored), Is.EqualTo((2, 0)), "no selection event");
            Frame(out o, open);
            Assert.That(o, Is.EqualTo(new Outputs(false, "C:/a.png", "C:/a.png", DialogResult.Rejected, true)));
            Assert.That((open.Value, open.LatestAuthor), Is.EqualTo((false, "Qt")));
            Frame(out o, open);
            Assert.That((o.Path, o.Result, o.HasChanged), Is.EqualTo(("C:/a.png", DialogResult.Rejected, false)));
        }

        [Test]
        public void CancelBeforeAnyAccept_PathIsEmpty()
        {
            var open = Channel.Create(true);
            Frame(out _, open);
            _rig.Cancel();
            Frame(out var o, open);
            Assert.That(o, Is.EqualTo(new Outputs(false, "", "", DialogResult.Rejected, true)));
        }

        [Test]
        public void SecondAccept_ReplacesTheSelection()
        {
            var open = Channel.Create(true);
            Frame(out _, open);
            AcceptWith("C:/a.png", "C:/b.png");
            Frame(out _, open);
            open.Value = true;
            Frame(out _, open);
            AcceptWith("C:/z.png");
            Frame(out var o, open);
            Assert.That((o.Path, o.Paths, o.Result), Is.EqualTo(("C:/z.png", "C:/z.png", DialogResult.Accepted)));
        }

        [Test]
        public void TwoSelectionsInOneFrame_TheLastOneCounts()
        {
            Frame();
            var poll = new FeedbackRouterTests.Poll();
            _rig.Selection(poll, Protocol.ValueType.List, SystemDialogRig.StringList("C:/first"));
            _rig.Selection(poll, Protocol.ValueType.List, SystemDialogRig.StringList("C:/second"));
            _rig.Dispatch(poll);
            Frame(out var o);
            Assert.That(o.Path, Is.EqualTo("C:/second"));
        }

        [Test]
        public void ClosedFromThePatch_NoHasChanged_NoEcho_ResultStaysNone()
        {
            var open = Channel.Create(false);
            Frame(open);
            open.Value = true;
            Assert.That(Frame(out var o, open), Is.EqualTo(new[] { SystemDialogRig.SetValue(true) }));
            Assert.That(o, Is.EqualTo(new Outputs(true, "", "", DialogResult.None, false)));
            open.Value = false;
            Assert.That(Frame(out o, open), Is.EqualTo(new[] { SystemDialogRig.SetValue(false) }));
            Assert.That(o, Is.EqualTo(new Outputs(false, "", "", DialogResult.None, false)));
        }

        [Test]
        public void BadPayloads_AreDropped_OutputsStay()
        {
            var open = Channel.Create(true);
            Frame(out _, open);
            AcceptWith("C:/keep.png");
            Frame(out _, open);
            open.Value = true;
            Frame(out _, open);

            // truncated list header, count larger than the payload, string cut off, unknown value type, nothing after the type
            var good = SystemDialogRig.StringList("C:/x");
            var cases = new List<(string Name, ushort Type, byte[] Value)>
            {
                ("truncated list header", Protocol.ValueType.List, good[..4]),
                ("count too large", Protocol.ValueType.List, SystemDialogRig.StringList("C:/x").Select((b, i) => i == 4 ? (byte)9 : b).ToArray()),
                ("string cut off", Protocol.ValueType.List, good[..^3]),
                ("unknown value type", 999, good),
                ("empty payload", Protocol.ValueType.List, Array.Empty<byte>()),
            };
            foreach (var (name, type, value) in cases)
            {
                var poll = new FeedbackRouterTests.Poll();
                _rig.Selection(poll, type, value);
                var res = _rig.Dispatch(poll);
                Assert.That((res.Applied, res.Ignored), Is.EqualTo((0, 1)), name);
            }
            Assert.That(_rig.Dispatch(new FeedbackRouterTests.Poll().Add(Protocol.EventId.DialogSelection, _rig.Handle, new byte[3])).Ignored, Is.EqualTo(1), "shorter than the type field");

            _rig.Cancel();
            Frame(out var o, open);
            Assert.That((o.Path, o.Result), Is.EqualTo(("C:/keep.png", DialogResult.Rejected)), "nothing of the bad ones got through");
        }

        [Test]
        public void SelectionOfAnotherType_IsIgnoredByTheNode_AndDoesNotBlockTheNextOne()
        {
            var open = Channel.Create(true);
            Frame(out _, open);
            AcceptWith("C:/keep.png");
            Frame(out _, open);
            open.Value = true;
            Frame(out _, open);

            _rig.Accept(DialogButton.None, SystemDialogRig.ColorValue(1, 0, 0, 1), Protocol.ValueType.Color);
            Frame(out var o, open);
            Assert.That((o.Path, o.Result), Is.EqualTo(("C:/keep.png", DialogResult.Accepted)));

            open.Value = true;
            Frame(out _, open);
            AcceptWith("C:/next.png");
            Frame(out o, open);
            Assert.That(o.Path, Is.EqualTo("C:/next.png"));
        }

        [Test]
        public void SelectionIsTakenOnce_NotRepeatedAfterTheOutputChanged()
        {
            var open = Channel.Create(true);
            Frame(out _, open);
            AcceptWith("C:/a.png");
            Frame(out var o, open);
            Assert.That(o.Path, Is.EqualTo("C:/a.png"));
            Assert.That(_node.Core.Feedback.TakeDialogSelection(), Is.Null);
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var open = Channel.Create(true);
            var filters = Spread.Create("Images (*.png)");
            var folder = new Path("C:/x");
            var file = new Path("a.png");
            void Run() => _node.Update(open, "t", FileDialogMode.Open, filters, folder, file, out _, out _, out _, out _, out _);
            for (int i = 0; i < 100; i++) Run();
            Assert.That(Allocations.Fewest(Run), Is.EqualTo(0));
        }
    }
}
