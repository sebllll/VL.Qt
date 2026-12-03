using System;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Core;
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
    /// <summary>RadioButton node: description, property diff, group through one channel, Checked, clicks.</summary>
    public class RadioButtonNodeTests
    {
        private static readonly Vector2 DefaultSize = new(1, 0.4f);

        /// <summary>One radio with its own feedback slot, reconciler and sink (ids start at 1 in each).</summary>
        private sealed class Radio : IDisposable
        {
            public readonly RadioButtonNode Node = new(new RecordingMessages().Errors);
            public readonly FeedbackRouter Registry = new();
            public readonly RecordingSink Sink = new();
            public readonly Reconciler Reconciler;
            public readonly uint Handle;
            public readonly int Index;

            public Radio(int index)
            {
                Index = index;
                Handle = Registry.Acquire(new FeedbackSlot(Node.Core.Feedback, 0));
                Reconciler = new Reconciler(Sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
            }

            public RadioButton Update(out bool @checked, IChannel<int>? channel = null, string text = "RadioButton",
                bool enabled = true, bool autoSize = true)
                => (RadioButton)Node.Update(autoSize, DefaultSize, default, RectangleAnchor.Center, channel, Index, text, enabled,
                    1, false, false, null, null, null, out @checked, out _, out _);

            public string[] Frame(out bool @checked, IChannel<int>? channel = null)
            {
                Sink.Clear();
                Reconciler.Update(Update(out @checked, channel), SpaceMapping.Default);
                return Sink.Commands.ToArray();
            }

            public string[] Frame(IChannel<int>? channel = null) => Frame(out _, channel);

            /// <summary>The user clicks the radio (EVENT_CLICK, like clicked of Qt).</summary>
            public void Click() => Registry.Dispatch(new FeedbackRouterTests.Poll().Click(Handle, 1).Bytes);

            public void Dispose() => Node.Dispose();
        }

        private Radio _a = null!;

        [SetUp]
        public void SetUp() => _a = new Radio(1);

        [TearDown]
        public void TearDown() => _a.Dispose();

        private static string SetValue(bool v) => $"SET 1 Value bool({(v ? 1 : 0)})";

        [Test]
        public void Defaults()
        {
            var r = _a.Update(out bool @checked);
            Assert.That(r.Type, Is.EqualTo(ElementType.RadioButton));
            Assert.That((ushort)ElementType.RadioButton, Is.EqualTo(Protocol.ElementType.RadioButton));
            Assert.That((r.Text, r.Checked, r.Enabled, r.AutoSize), Is.EqualTo(("RadioButton", false, true, true)));
            Assert.That(@checked, Is.False, "nothing is checked without a channel until the first click");
            Assert.That(r.Interaction, Is.Null);
            Assert.That(r.Feedback.Feedback, Is.SameAs(_a.Node.Core.Feedback));
        }

        [Test]
        public void Props_ChangeDetection()
        {
            var a = _a.Update(out _);
            Assert.That(_a.Update(out _), Is.SameAs(a));
            var b = _a.Update(out _, text: "Two", enabled: false, autoSize: false);
            Assert.That(b, Is.Not.SameAs(a));
            Assert.That((b.Text, b.Enabled, b.AutoSize), Is.EqualTo(("Two", false, false)));
            Assert.That(_a.Update(out _, text: null!).Text, Is.Empty, "null text → empty");
        }

        [Test]
        public void Reconciler_SendsOnlyNonDefaults_ChangeDetection()
        {
            var cmds = _a.Frame();
            Assert.That(cmds, Does.Contain("CREATE 1 RadioButton"));
            Assert.That(cmds, Does.Contain("SET 1 Text string(RadioButton)"));
            Assert.That(cmds.Any(c => c.StartsWith("SET 1 Value ") || c.StartsWith("SET 1 Enabled ") || c.StartsWith("SET 1 AutoSize ")),
                Is.False, "QtNative defaults are not sent (unchecked)");
            Assert.That(_a.Frame(), Is.Empty, "unchanged: nothing");

            _a.Sink.Clear();
            _a.Reconciler.Update(_a.Update(out _, text: "Two", enabled: false, autoSize: false), SpaceMapping.Default);
            Assert.That(_a.Sink.Commands, Is.EquivalentTo(new[] { "SET 1 AutoSize bool(0)", "SET 1 Text string(Two)", "SET 1 Enabled bool(0)" }));
        }

        [Test]
        public void Checked_IsIndexEqualsValue_ChannelChangeSetsValue()
        {
            var ch = Channel.Create(1);
            Assert.That(_a.Frame(out bool @checked, ch), Does.Contain(SetValue(true)));
            Assert.That(@checked, Is.True);

            Assert.That(_a.Frame(ch), Is.Empty, "unchanged: nothing");

            ch.Value = 2;
            Assert.That(_a.Frame(out @checked, ch), Is.EqualTo(new[] { SetValue(false) }));
            Assert.That(@checked, Is.False);

            ch.Value = 1;
            Assert.That(_a.Frame(out @checked, ch), Is.EqualTo(new[] { SetValue(true) }));
            Assert.That(@checked, Is.True);
        }

        [Test]
        public void Click_WritesIndexIntoChannel_AuthorQt_NoEcho()
        {
            var ch = Channel.Create(0);
            _a.Frame(ch);

            _a.Click();
            var cmds = _a.Frame(out bool @checked, ch);
            Assert.That((@checked, ch.Value, ch.LatestAuthor), Is.EqualTo((true, 1, "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(true) }), "Qt does not toggle itself, the node sends the state");

            Assert.That(_a.Frame(out @checked, ch), Is.Empty, "the channel write of Qt is not seen as a patch change");
            Assert.That(@checked, Is.True);
        }

        [Test]
        public void Click_OnTheCheckedRadio_ChangesNothing()
        {
            var ch = Channel.Create(1);
            _a.Frame(ch);
            _a.Click();
            Assert.That(_a.Frame(out bool @checked, ch), Is.Empty);
            Assert.That((@checked, ch.Value), Is.EqualTo((true, 1)));
        }

        [Test]
        public void ClickAndPatchChangeInTheSameFrame_UserWins()
        {
            var ch = Channel.Create(0);
            _a.Frame(ch);

            ch.Value = 3; // patch
            _a.Click(); // user, same frame
            _a.Frame(out bool @checked, ch);
            Assert.That((@checked, ch.Value, ch.LatestAuthor), Is.EqualTo((true, 1, "Qt")));
            Assert.That(_a.Frame(ch), Is.Empty, "stable afterwards");
        }

        [Test]
        public void WithoutChannel_NothingChecked_ClickChecks_RadioKeepsItsValue()
        {
            _a.Frame(out bool @checked);
            Assert.That(@checked, Is.False);

            _a.Click();
            var cmds = _a.Frame(out @checked);
            Assert.That(@checked, Is.True);
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(true) }));

            Assert.That(_a.Frame(out @checked), Is.Empty);
            Assert.That(@checked, Is.True);
        }

        [Test]
        public void TwoRadiosOnOneChannel_AreExclusive()
        {
            using var b = new Radio(2);
            var ch = Channel.Create(-1);
            _a.Frame(out bool ca, ch);
            b.Frame(out bool cb, ch);
            Assert.That((ca, cb), Is.EqualTo((false, false)));

            _a.Click();
            _a.Frame(out ca, ch);
            b.Frame(out cb, ch);
            Assert.That((ca, cb, ch.Value), Is.EqualTo((true, false, 1)));

            b.Click();
            b.Frame(out cb, ch);
            var cmds = _a.Frame(out ca, ch);
            Assert.That((ca, cb, ch.Value), Is.EqualTo((false, true, 2)));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(false) }), "the first radio is unchecked through the channel");
            Assert.That(b.Sink.Commands, Is.EqualTo(new[] { SetValue(true) }));
        }

        [Test]
        public void TwoRadiosOnOneChannel_PatchChangeMovesTheCheck()
        {
            using var b = new Radio(2);
            var ch = Channel.Create(1);
            _a.Frame(out bool ca, ch);
            b.Frame(out bool cb, ch);
            Assert.That((ca, cb), Is.EqualTo((true, false)));

            ch.Value = 2;
            _a.Frame(out ca, ch);
            b.Frame(out cb, ch);
            Assert.That((ca, cb), Is.EqualTo((false, true)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var ch = Channel.Create(1);
            for (int i = 0; i < 100; i++) { _a.Update(out _, ch); _a.Update(out _); }
            Assert.That(Allocations.Fewest(() => _a.Update(out _, ch)), Is.EqualTo(0), "connected");
            Assert.That(Allocations.Fewest(() => _a.Update(out _)), Is.EqualTo(0), "unconnected (null)");
        }
    }
}
