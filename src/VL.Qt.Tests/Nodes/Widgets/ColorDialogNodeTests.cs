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
    /// <summary>ColorDialog node.</summary>
    public class ColorDialogNodeTests
    {
        private ColorDialogNode _node = null!;
        private SystemDialogRig _rig = null!;

        private readonly record struct Outputs(bool Value, Color4 Color, DialogResult Result, bool HasChanged);

        [SetUp]
        public void SetUp()
        {
            _node = new ColorDialogNode(new RecordingMessages().Errors);
            _rig = new SystemDialogRig(_node.Core.Feedback);
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private ColorDialog Update(out Outputs o, IChannel<bool>? open = null, string title = "", Color4? color = null, bool showAlpha = false)
        {
            var d = (ColorDialog)_node.Update(open, title, color ?? Color4.White, showAlpha, out bool value, out var selected, out var result, out bool changed);
            o = new Outputs(value, selected, result, changed);
            return d;
        }

        private string[] Frame(out Outputs o, IChannel<bool>? open = null, string title = "", Color4? color = null, bool showAlpha = false)
            => _rig.Frame(Update(out o, open, title, color, showAlpha));

        private DispatchResult AcceptWith(Color4 c) => _rig.Accept(DialogButton.None, SystemDialogRig.ColorValue(c.R, c.G, c.B, c.A), Protocol.ValueType.Color);

        [Test]
        public void Defaults()
        {
            var d = Update(out var o);
            Assert.That(d.Type, Is.EqualTo(ElementType.ColorDialog));
            Assert.That((d.Open, d.Title, d.Color, d.ShowAlpha), Is.EqualTo((false, "", Color4.White, false)));
            Assert.That(d.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
            Assert.That(o, Is.EqualTo(new Outputs(false, Color4.White, DialogResult.None, false)), "the start color until the user accepted once");
            var raw = new ColorDialog();
            Assert.That((raw.Color, raw.ShowAlpha), Is.EqualTo((Color4.White, false)), "like QtNative");
        }

        [Test]
        public void Reconciler_DefaultsNotSent_ChangesAre_BeforeValue()
        {
            SystemDialogContractTests.AssertCreatedWithoutSets(Frame(out _), "ColorDialog");
            Assert.That(Frame(out _), Is.Empty);
            var open = Channel.Create(true);
            Assert.That(Frame(out _, open, "Fill", new Color4(1, 0.5f, 0.25f, 0.75f), true), Is.EqualTo(new[]
            {
                "SET 1 Title string(Fill)", "SET 1 Color color(1,0.5,0.25,0.75)", "SET 1 ShowAlpha bool(1)", SystemDialogRig.SetValue(true),
            }));
            Assert.That(Frame(out _, open, "Fill", new Color4(1, 0.5f, 0.25f, 0.75f), true), Is.Empty);
            Assert.That(Frame(out _, open, "Fill", new Color4(1, 0.5f, 0.25f, 0.75f), false), Is.EqualTo(new[] { "SET 1 ShowAlpha bool(0)" }));
            Assert.That(Frame(out _, open, "Fill", Color4.White, false), Is.EqualTo(new[] { "SET 1 Color color(1,1,1,1)" }));
        }

        [Test]
        public void Accepted_SelectedColor_OpenWrittenWithAuthorQt_NoEcho()
        {
            var open = Channel.Create(true);
            Frame(out _, open);
            var res = AcceptWith(new Color4(0.25f, 0.5f, 0.75f, 0.5f));
            Assert.That((res.Applied, res.Ignored), Is.EqualTo((3, 0)));
            var cmds = Frame(out var o, open);
            Assert.That(o, Is.EqualTo(new Outputs(false, new Color4(0.25f, 0.5f, 0.75f, 0.5f), DialogResult.Accepted, true)));
            Assert.That((open.Value, open.LatestAuthor), Is.EqualTo((false, "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SystemDialogRig.SetValue(false) }), "the picked color is not echoed into Color");
            Frame(out o, open);
            Assert.That((o.Color, o.HasChanged), Is.EqualTo((new Color4(0.25f, 0.5f, 0.75f, 0.5f), false)));
        }

        [Test]
        public void Cancel_KeepsTheLastColor_BeforeAnyAcceptTheStartColor()
        {
            var start = new Color4(0.1f, 0.2f, 0.3f, 1);
            var open = Channel.Create(true);
            Frame(out _, open, "", start);
            _rig.Cancel();
            Frame(out var o, open, "", start);
            Assert.That(o, Is.EqualTo(new Outputs(false, start, DialogResult.Rejected, true)));

            open.Value = true;
            Frame(out _, open, "", start);
            AcceptWith(Color4.Black);
            Frame(out o, open, "", start);
            Assert.That(o.Color, Is.EqualTo(Color4.Black));

            open.Value = true;
            Frame(out _, open, "", start);
            _rig.Cancel();
            Frame(out o, open, "", start);
            Assert.That((o.Color, o.Result), Is.EqualTo((Color4.Black, DialogResult.Rejected)), "the cancel does not bring the start color back");
        }

        [Test]
        public void BadPayloads_AreDropped_AndAnotherTypeIsIgnored()
        {
            var open = Channel.Create(true);
            Frame(out _, open);
            AcceptWith(Color4.Black);
            Frame(out _, open);
            open.Value = true;
            Frame(out _, open);

            foreach (var length in new[] { 0, 4, 15 })
            {
                var poll = new FeedbackRouterTests.Poll();
                _rig.Selection(poll, Protocol.ValueType.Color, new byte[length]);
                Assert.That(_rig.Dispatch(poll).Ignored, Is.EqualTo(1), $"{length} bytes");
            }
            Assert.That(_rig.Dispatch(new FeedbackRouterTests.Poll().Add(Protocol.EventId.DialogSelection, _rig.Handle, new byte[2])).Ignored, Is.EqualTo(1));

            // a well-formed value of another type is taken by the router and ignored by the node
            _rig.Accept(DialogButton.None, SystemDialogRig.StringList("C:/x"), Protocol.ValueType.List);
            Frame(out var o, open);
            Assert.That((o.Color, o.Result), Is.EqualTo((Color4.Black, DialogResult.Accepted)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var open = Channel.Create(true);
            for (int i = 0; i < 100; i++) Update(out _, open, "t", Color4.White, true);
            Assert.That(Allocations.Fewest(() => Update(out _, open, "t", Color4.White, true)), Is.EqualTo(0));
        }
    }
}
