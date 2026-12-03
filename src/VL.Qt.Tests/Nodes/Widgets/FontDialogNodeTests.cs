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
    /// <summary>FontDialog node.</summary>
    public class FontDialogNodeTests
    {
        private FontDialogNode _node = null!;
        private SystemDialogRig _rig = null!;

        private readonly record struct Step(string[] Commands, bool Value, Font Selected, DialogResult Result, bool HasChanged);

        [SetUp]
        public void SetUp()
        {
            _node = new FontDialogNode(new RecordingMessages().Errors);
            _rig = new SystemDialogRig(_node.Core.Feedback);
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private FontDialog Update(out bool value, out Font selected, out DialogResult result, out bool changed, IChannel<bool>? open = null, string title = "", Font? font = null)
            => (FontDialog)_node.Update(open, title, font, out value, out selected, out result, out changed);

        // One frame: the node's Update, then the reconciler.
        private Step Frame(IChannel<bool>? open = null, string title = "", Font? font = null)
        {
            var d = Update(out bool value, out var selected, out var result, out bool changed, open, title, font);
            return new Step(_rig.Frame(d), value, selected, result, changed);
        }

        private static string Px(float size) => SpaceMapping.Default.ToFontPixels(size).ToString("R", System.Globalization.CultureInfo.InvariantCulture);

        private DispatchResult AcceptWith(float pixelSize, int weight, bool italic, string family)
            => _rig.Accept(DialogButton.None, SystemDialogRig.FontValue(pixelSize, weight, italic, family), Protocol.ValueType.Font);

        [Test]
        public void Defaults()
        {
            var d = Update(out bool value, out var selected, out var result, out bool changed);
            Assert.That(d.Type, Is.EqualTo(ElementType.FontDialog));
            Assert.That((d.Open, d.Title), Is.EqualTo((false, "")));
            Assert.That(d.Font, Is.EqualTo(new Font()), "the default font of Text");
            Assert.That(d.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
            Assert.That((value, selected, result, changed), Is.EqualTo((false, new Font(), DialogResult.None, false)), "the start font until the user accepted once");
            Assert.That(new FontDialog().Font, Is.EqualTo(new Font()));
        }

        [Test]
        public void Reconciler_OnCreateOnlyTheFontSize_ChangesAre_BeforeValue()
        {
            var created = Frame().Commands;
            Assert.That(created[0], Is.EqualTo("CREATE 1 FontDialog"));
            Assert.That(created.Where(c => c.StartsWith("SET ", StringComparison.Ordinal)), Is.EqualTo(new[] { $"SET 1 FontSize f32({Px(new Font().Size)})" }),
                "like Text, only the size goes on create (pixels of the mapping)");
            Assert.That(Frame().Commands, Is.Empty);

            var open = Channel.Create(true);
            var font = new Font { Family = "Arial", Size = 0.2f, Weight = 700, Italic = true };
            Assert.That(Frame(open, "Font", font).Commands, Is.EqualTo(new[]
            {
                "SET 1 Title string(Font)", "SET 1 FontFamily string(Arial)", $"SET 1 FontSize f32({Px(0.2f)})",
                "SET 1 FontWeight i32(700)", "SET 1 FontItalic bool(1)", SystemDialogRig.SetValue(true),
            }));
            Assert.That(Frame(open, "Font", font).Commands, Is.Empty);
            Assert.That(Frame(open, "Font", font with { Weight = 400, Italic = false }).Commands, Is.EqualTo(new[] { "SET 1 FontWeight i32(400)", "SET 1 FontItalic bool(0)" }));
            Assert.That(Frame(open, "Font", font with { Weight = 400, Italic = false, Family = "" }).Commands, Is.EqualTo(new[] { "SET 1 FontFamily string()" }));
        }

        [Test]
        public void Accepted_SelectedFont_SizeInUnits_OpenWrittenWithAuthorQt_NoEcho()
        {
            var open = Channel.Create(true);
            Frame(open);
            // 24 px at the default mapping come out as units, like a Text size
            var res = AcceptWith(24f, 700, true, "Segoe UI");
            Assert.That((res.Applied, res.Ignored), Is.EqualTo((3, 0)));
            var s = Frame(open);
            Assert.That(s.Commands, Is.EqualTo(new[] { SystemDialogRig.SetValue(false) }), "no echo; the start font is not overwritten by the pick");
            Assert.That(s.Selected, Is.EqualTo(new Font { Family = "Segoe UI", Size = SpaceMapping.Default.FromQt(24f), Weight = 700, Italic = true }));
            Assert.That((s.Value, s.Result, s.HasChanged), Is.EqualTo((false, DialogResult.Accepted, true)));
            Assert.That((open.Value, open.LatestAuthor), Is.EqualTo((false, "Qt")));

            s = Frame(open);
            Assert.That((s.Selected.Family, s.Result, s.HasChanged), Is.EqualTo(("Segoe UI", DialogResult.Accepted, false)), "Has Changed one frame, the font stays");
        }

        [Test]
        public void Accepted_ThenCancel_KeepsTheFont()
        {
            var open = Channel.Create(true);
            Frame(open);
            AcceptWith(30f, 500, false, "Arial");
            Frame(open);
            open.Value = true;
            Assert.That(Frame(open).Result, Is.EqualTo(DialogResult.None));
            _rig.Cancel();
            var s = Frame(open);
            Assert.That((s.Selected.Family, s.Selected.Weight, s.Result, s.HasChanged), Is.EqualTo(("Arial", 500, DialogResult.Rejected, true)));
        }

        [Test]
        public void CancelBeforeAnyAccept_TheStartFont()
        {
            var open = Channel.Create(true);
            var start = new Font { Family = "Consolas", Size = 0.3f };
            Frame(open, "", start);
            _rig.Cancel();
            var s = Frame(open, "", start);
            Assert.That((s.Selected, s.Result), Is.EqualTo((start, DialogResult.Rejected)));
        }

        [Test]
        public void BadPayloads_AreDropped_AndAnotherTypeIsIgnored()
        {
            var open = Channel.Create(true);
            Frame(open);
            AcceptWith(24f, 700, true, "Arial");
            Frame(open);
            open.Value = true;
            Frame(open);

            var good = SystemDialogRig.FontValue(20f, 400, false, "Courier");
            // header shorter than 16 bytes, family cut off, nothing after the type
            foreach (var value in new[] { good[..15], good[..^2], Array.Empty<byte>() })
            {
                var poll = new FeedbackRouterTests.Poll();
                _rig.Selection(poll, Protocol.ValueType.Font, value);
                Assert.That(_rig.Dispatch(poll).Ignored, Is.EqualTo(1));
            }

            _rig.Accept(DialogButton.None, SystemDialogRig.ColorValue(1, 1, 1, 1), Protocol.ValueType.Color);
            var s = Frame(open);
            Assert.That((s.Selected.Family, s.Result), Is.EqualTo(("Arial", DialogResult.Accepted)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var open = Channel.Create(true);
            var font = new Font { Family = "Arial" };
            for (int i = 0; i < 100; i++) Update(out _, out _, out _, out _, open, "t", font);
            Assert.That(Allocations.Fewest(() => Update(out _, out _, out _, out _, open, "t", font)), Is.EqualTo(0));
        }
    }
}
