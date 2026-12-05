using System;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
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
    /// <summary>TextArea node: description, property diff (Wrap, Placeholder), text channel with line breaks and user feedback.</summary>
    public class TextAreaNodeTests
    {
        private static readonly Vector2 DefaultSize = new(3, 1.5f);
        private TextAreaNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new TextAreaNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter();
            _handle = _registry.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private TextArea Update(out string value, out bool bang, IChannel<string>? channel = null, string? placeholder = "", bool wrap = true,
            bool editable = true, bool enabled = true, bool autoSize = true)
            => (TextArea)_node.Update(autoSize, DefaultSize, default, RectangleAnchor.Center, channel, placeholder, wrap, editable, enabled,
                1, false, false, null, null, null, out value, out bang, out _, out _);

        private TextArea Update(IChannel<string>? channel = null) => Update(out _, out _, channel);

        private string[] Frame(out string value, out bool bang, IChannel<string>? channel = null, string? placeholder = "", bool wrap = true)
        {
            _sink.Clear();
            _reconciler.Update(Update(out value, out bang, channel, placeholder, wrap), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private string[] Frame(IChannel<string>? channel = null) => Frame(out _, out _, channel);

        private void UserChanges(string value) => _registry.Dispatch(new FeedbackRouterTests.Poll().ValueString(_handle, value).Bytes);

        [Test]
        public void Defaults_EmptyEditableWrapping()
        {
            var t = Update(out string value, out bool bang);
            Assert.That(t.Type, Is.EqualTo(ElementType.TextArea));
            Assert.That((ushort)ElementType.TextArea, Is.EqualTo(Protocol.ElementType.TextArea));
            Assert.That((ushort)ElementType.TextArea, Is.EqualTo((ushort)23));
            Assert.That((t.Value, t.Placeholder, t.Wrap, t.Editable, t.Enabled, t.AutoSize), Is.EqualTo(("", "", true, true, true, true)));
            Assert.That((value, bang), Is.EqualTo(("", false)));
            Assert.That(t.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void Reconciler_SendsOnlyNonDefaults_ChangeDetection()
        {
            var cmds = Frame();
            Assert.That(cmds, Does.Contain("CREATE 1 TextArea"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Value ", StringComparison.Ordinal) || c.StartsWith("SET 1 Placeholder ", StringComparison.Ordinal)
                || c.StartsWith("SET 1 Wrap ", StringComparison.Ordinal) || c.StartsWith("SET 1 AutoSize ", StringComparison.Ordinal)),
                Is.Empty, "QtNative defaults (wrapping on) are not sent");

            var a = Update();
            Assert.That(Update(), Is.SameAs(a));

            _sink.Clear();
            _reconciler.Update(Update(out _, out _, placeholder: "Notes", wrap: false, editable: false, enabled: false, autoSize: false), SpaceMapping.Default);
            Assert.That(_sink.Commands, Is.EquivalentTo(new[]
            {
                "SET 1 AutoSize bool(0)", "SET 1 Placeholder string(Notes)", "SET 1 Wrap bool(0)", "SET 1 Editable bool(0)", "SET 1 Enabled bool(0)",
            }));
            Assert.That(Update(placeholder: null).Placeholder, Is.Empty, "null placeholder → empty");
        }

        private TextArea Update(string? placeholder) => Update(out _, out _, null, placeholder);

        [Test]
        public void Wrap_IsDiffedAlone_BothWays()
        {
            Frame();
            Assert.That(Frame(out _, out _, null, "", wrap: false), Is.EqualTo(new[] { "SET 1 Wrap bool(0)" }));
            Assert.That(Frame(out _, out _, null, "", wrap: false), Is.Empty);
            Assert.That(Frame(out _, out _, null, "", wrap: true), Is.EqualTo(new[] { "SET 1 Wrap bool(1)" }));
        }

        [Test]
        public void StartValueFromPin_KeepsLineBreaks_ThenSetFromPatch()
        {
            var ch = Channel.Create("one\ntwo");
            Assert.That(Frame(out string value, out bool bang, ch), Does.Contain("SET 1 Value string(one\ntwo)"));
            Assert.That((value, bang), Is.EqualTo(("one\ntwo", false)));
            Assert.That(Frame(ch).Where(c => c.StartsWith("SET", StringComparison.Ordinal)), Is.Empty);

            ch.Value = "other\n";
            Assert.That(Frame(out value, out bang, ch), Is.EqualTo(new[] { "SET 1 Value string(other\n)" }));
            Assert.That((value, bang), Is.EqualTo(("other\n", false)));
        }

        [Test]
        public void UserChange_WritesChannel_Bang_NoEchoAfterwards()
        {
            var ch = Channel.Create("a");
            Frame(ch);

            UserChanges("a\nb");
            var cmds = Frame(out string value, out bool bang, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo(("a\nb", true, "a\nb", "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { "SET 1 Value string(a\nb)" }), "no-op in Qt, repairs a stale SET");

            cmds = Frame(out value, out bang, ch);
            Assert.That((value, bang), Is.EqualTo(("a\nb", false)));
            Assert.That(cmds, Is.Empty);
        }

        [Test]
        public void ConflictInTheSameFrame_UserWins()
        {
            var ch = Channel.Create("a");
            Frame(ch);

            ch.Value = "patch";
            UserChanges("user");
            Frame(out string value, out bool bang, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo(("user", true, "user", "Qt")));
        }

        [Test]
        public void WithoutChannel_ValueFollowsTheUser()
        {
            Frame();
            UserChanges("typed");
            Frame(out string value, out bool bang);
            Assert.That((value, bang), Is.EqualTo(("typed", true)));
            Frame(out value, out bang);
            Assert.That((value, bang), Is.EqualTo(("typed", false)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var ch = Channel.Create("text");
            for (int i = 0; i < 100; i++) Update(ch);
            Assert.That(Allocations.Fewest(() => Update(ch)), Is.EqualTo(0));
        }
    }
}
