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
    /// <summary>FolderDialog node.</summary>
    public class FolderDialogNodeTests
    {
        private FolderDialogNode _node = null!;
        private SystemDialogRig _rig = null!;

        private readonly record struct Outputs(bool Value, string Path, DialogResult Result, bool HasChanged);

        [SetUp]
        public void SetUp()
        {
            _node = new FolderDialogNode(new RecordingMessages().Errors);
            _rig = new SystemDialogRig(_node.Core.Feedback);
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private FolderDialog Update(out Outputs o, IChannel<bool>? open = null, string title = "", string folder = "")
        {
            var d = (FolderDialog)_node.Update(open, title, folder.Length == 0 ? null : new Path(folder), out bool value, out var path, out var result, out bool changed);
            o = new Outputs(value, path.Value, result, changed);
            return d;
        }

        private string[] Frame(out Outputs o, IChannel<bool>? open = null, string title = "", string folder = "") => _rig.Frame(Update(out o, open, title, folder));

        private DispatchResult AcceptWith(params string[] paths) => _rig.Accept(DialogButton.None, SystemDialogRig.StringList(paths), Protocol.ValueType.List);

        [Test]
        public void Defaults()
        {
            var d = Update(out var o);
            Assert.That(d.Type, Is.EqualTo(ElementType.FolderDialog));
            Assert.That((d.Open, d.Title, d.CurrentFolder), Is.EqualTo((false, "", "")));
            Assert.That(d.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
            Assert.That(o, Is.EqualTo(new Outputs(false, "", DialogResult.None, false)));
            Assert.That(new FolderDialog().CurrentFolder, Is.Empty);
        }

        [Test]
        public void Reconciler_DefaultsNotSent_ChangesAre_BeforeValue()
        {
            SystemDialogContractTests.AssertCreatedWithoutSets(Frame(out _), "FolderDialog");
            Assert.That(Frame(out _), Is.Empty);
            var open = Channel.Create(true);
            Assert.That(Frame(out _, open, "Pick", "C:/data"), Is.EqualTo(new[] { "SET 1 Title string(Pick)", "SET 1 CurrentFolder string(C:/data)", SystemDialogRig.SetValue(true) }));
            Assert.That(Frame(out _, open, "Pick", "C:/data"), Is.Empty);
            Assert.That(Frame(out _, open, "Pick", ""), Is.EqualTo(new[] { "SET 1 CurrentFolder string()" }));
        }

        [Test]
        public void Accepted_PathIsTheFirstEntry_OpenWrittenWithAuthorQt()
        {
            var open = Channel.Create(true);
            Frame(out _, open);
            var res = AcceptWith("C:/data/sub");
            Assert.That((res.Applied, res.Ignored), Is.EqualTo((3, 0)));
            var cmds = Frame(out var o, open);
            Assert.That(o, Is.EqualTo(new Outputs(false, "C:/data/sub", DialogResult.Accepted, true)));
            Assert.That((open.Value, open.LatestAuthor), Is.EqualTo((false, "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SystemDialogRig.SetValue(false) }), "no echo of the user's close");
            Frame(out o, open);
            Assert.That((o.Path, o.Result, o.HasChanged), Is.EqualTo(("C:/data/sub", DialogResult.Accepted, false)));
        }

        [Test]
        public void Cancel_KeepsTheLastPath()
        {
            var open = Channel.Create(true);
            Frame(out _, open);
            AcceptWith("C:/one");
            Frame(out _, open);
            open.Value = true;
            Frame(out _, open);
            _rig.Cancel();
            Frame(out var o, open);
            Assert.That(o, Is.EqualTo(new Outputs(false, "C:/one", DialogResult.Rejected, true)));
        }

        [Test]
        public void EmptyList_KeepsTheLastPath()
        {
            var open = Channel.Create(true);
            Frame(out _, open);
            AcceptWith("C:/one");
            Frame(out _, open);
            open.Value = true;
            Frame(out _, open);
            AcceptWith();
            Frame(out var o, open);
            Assert.That((o.Path, o.Result), Is.EqualTo(("C:/one", DialogResult.Accepted)));
        }

        [Test]
        public void BadPayloads_AreDropped()
        {
            var open = Channel.Create(true);
            Frame(out _, open);
            var good = SystemDialogRig.StringList("C:/x");
            foreach (var value in new[] { good[..4], good[..^3], Array.Empty<byte>() })
            {
                var poll = new FeedbackRouterTests.Poll();
                _rig.Selection(poll, Protocol.ValueType.List, value);
                Assert.That(_rig.Dispatch(poll).Ignored, Is.EqualTo(1));
            }
            _rig.Accept();
            Frame(out var o, open);
            Assert.That((o.Path, o.Result), Is.EqualTo(("", DialogResult.Accepted)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var open = Channel.Create(true);
            var folder = new Path("C:/x");
            void Run() => _node.Update(open, "t", folder, out _, out _, out _, out _);
            for (int i = 0; i < 100; i++) Run();
            Assert.That(Allocations.Fewest(Run), Is.EqualTo(0));
        }
    }
}
