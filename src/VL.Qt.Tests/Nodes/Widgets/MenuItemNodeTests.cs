using System;
using System.Linq;
using System.Reactive;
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
    using Interaction = VL.Qt.Elements.Interaction;
    /// <summary>MenuItem node: description, CHECKABLE before VALUE, Bang and On Triggered like Button, Checked channel round trips without echo.</summary>
    public class MenuItemNodeTests
    {
        private static readonly Vector2 DefaultSize = new(2, 0.4f);
        private MenuItemNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new MenuItemNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter();
            _handle = _registry.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private MenuItem Update(out bool bang, out bool value, out bool hasChanged, string text = "MenuItem", bool enabled = true, bool checkable = false, bool autoSize = true,
            IChannel<Unit>? onTriggered = null, IChannel<bool>? @checked = null, Interaction? interaction = null)
            => (MenuItem)_node.Update(autoSize, DefaultSize, default, RectangleAnchor.TopLeft, onTriggered, text, enabled, checkable, @checked,
                1, false, false, interaction, null, null, out bang, out value, out hasChanged, out _, out _);

        private MenuItem Update(string text = "MenuItem", bool enabled = true, bool checkable = false, bool autoSize = true)
            => Update(out _, out _, out _, text, enabled, checkable, autoSize);

        private string[] Frame(out bool value, out bool hasChanged, string text = "MenuItem", bool enabled = true, bool checkable = false, bool autoSize = true, IChannel<bool>? @checked = null)
        {
            _sink.Clear();
            _reconciler.Update(Update(out _, out value, out hasChanged, text, enabled, checkable, autoSize, null, @checked), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private string[] Frame(IChannel<bool>? @checked = null, bool checkable = false) => Frame(out _, out _, checkable: checkable, @checked: @checked);

        private void UserToggles(bool on) => _registry.Dispatch(new FeedbackRouterTests.Poll().Value(_handle, Protocol.ValueType.Bool, new byte[] { (byte)(on ? 1 : 0) }).Bytes);

        private static string SetValue(bool v) => $"SET 1 Value bool({(v ? 1 : 0)})";

        [Test]
        public void Defaults()
        {
            var m = Update(out bool bang, out bool value, out bool hasChanged);
            Assert.That(m.Type, Is.EqualTo(ElementType.MenuItem));
            Assert.That((ushort)ElementType.MenuItem, Is.EqualTo(Protocol.ElementType.MenuItem));
            Assert.That((ushort)ElementType.MenuItem, Is.EqualTo((ushort)59));
            Assert.That((m.Text, m.Enabled, m.Checkable, m.Checked, m.AutoSize), Is.EqualTo(("MenuItem", true, false, false, true)));
            Assert.That((bang, value, hasChanged), Is.EqualTo((false, false, false)));
            Assert.That(m.Interaction, Is.Null, "triggers come from Qt, no handler");
            Assert.That(m.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
            var raw = new MenuItem();
            Assert.That((raw.Text, raw.Enabled, raw.Checkable, raw.Checked, raw.AutoSize), Is.EqualTo((string.Empty, true, false, false, true)), "like QtNative");
            Assert.That(Protocol.PropertyId.Checkable, Is.EqualTo((ushort)736));
        }

        [Test]
        public void Props_ChangeDetection()
        {
            var a = Update();
            Assert.That(Update(), Is.SameAs(a));
            var b = Update(text: "Save", enabled: false, checkable: true, autoSize: false);
            Assert.That(b, Is.Not.SameAs(a));
            Assert.That((b.Text, b.Enabled, b.Checkable, b.AutoSize), Is.EqualTo(("Save", false, true, false)));
            Assert.That(Update(text: null!).Text, Is.Empty, "null text → empty");
        }

        [Test]
        public void Reconciler_SendsTypeAndChangedProps()
        {
            var cmds = Frame();
            Assert.That(cmds, Does.Contain("CREATE 1 MenuItem"));
            Assert.That(cmds, Does.Contain("SET 1 Text string(MenuItem)"));
            Assert.That(cmds.Any(c => c.StartsWith("SET 1 Enabled ") || c.StartsWith("SET 1 Checkable ") || c.StartsWith("SET 1 Value ") || c.StartsWith("SET 1 AutoSize ")), Is.False,
                "QtNative's defaults are not sent");
            Assert.That(cmds.Single(c => c.StartsWith("BIND 1 ")), Does.Match(@"^BIND 1 \d+$"), "BIND carries only id and feedback id");

            Assert.That(Frame(out _, out _), Is.Empty);
            Assert.That(Frame(out _, out _, text: "Save", enabled: false, checkable: true, autoSize: false), Is.EquivalentTo(new[]
            {
                "SET 1 AutoSize bool(0)", "SET 1 Text string(Save)", "SET 1 Enabled bool(0)", "SET 1 Checkable bool(1)",
            }));
            Assert.That(Frame(out _, out _, text: "Save", enabled: true, checkable: false, autoSize: false), Is.EquivalentTo(new[] { "SET 1 Enabled bool(1)", "SET 1 Checkable bool(0)" }));
        }

        [Test]
        public void CheckableIsSentBeforeValue()
        {
            var ch = Channel.Create(false);
            Frame(ch);
            ch.Value = true;
            var cmds = Frame(out bool value, out _, checkable: true, @checked: ch);
            Assert.That(value, Is.True);
            Assert.That(cmds, Is.EqualTo(new[] { "SET 1 Checkable bool(1)", SetValue(true) }));
        }

        [Test]
        public void CheckedAtStart_IsSentOnCreate()
        {
            var cmds = Frame(Channel.Create(true), checkable: true);
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Checkable ", StringComparison.Ordinal) || c.StartsWith("SET 1 Value ", StringComparison.Ordinal)),
                Is.EqualTo(new[] { "SET 1 Checkable bool(1)", SetValue(true) }));
        }

        [Test]
        public void Bang_OneUpdatePerTriggerBatch()
        {
            Update(out bool bang, out _, out _);
            Assert.That(bang, Is.False);
            _node.Core.Feedback[0].PendingClicks = 2;
            Update(out bang, out _, out _);
            Assert.That(bang, Is.True);
            Update(out bang, out _, out _);
            Assert.That(bang, Is.False, "true for exactly one Update");
        }

        [Test]
        public void OnTriggered_OneValuePerTrigger_AuthorQt()
        {
            var triggered = Channel.Create(Unit.Default);
            int count = 0;
            using var c = triggered.Subscribe(_ => count++);
            count = 0; // ignore the replay on subscribe

            var m = Update(out _, out _, out _, onTriggered: triggered);
            Assert.That(m.Interaction, Is.Null, "no handler, Qt triggered is the source");

            _node.Core.Feedback[0].PendingClicks = 3;
            Update(out bool bang, out _, out _, onTriggered: triggered);
            Assert.That(count, Is.EqualTo(3));
            Assert.That(bang, Is.True);
            Assert.That(triggered.LatestAuthor, Is.EqualTo("Qt"));
        }

        [Test]
        public void Trigger_DoesNotChangeChecked()
        {
            var ch = Channel.Create(false);
            Frame(ch, checkable: true);
            _node.Core.Feedback[0].PendingClicks = 1;
            Frame(out bool value, out bool hasChanged, checkable: true, @checked: ch);
            Assert.That((value, hasChanged, ch.Value), Is.EqualTo((false, false, false)), "a toggle comes as its own value event");
        }

        [Test]
        public void StartValueFromPin_ThenSetFromPatch()
        {
            var ch = Channel.Create(false);
            Frame(out bool value, out bool hasChanged, checkable: true, @checked: ch);
            Assert.That((value, hasChanged), Is.EqualTo((false, false)));

            ch.Value = true;
            Assert.That(Frame(out value, out hasChanged, checkable: true, @checked: ch), Is.EqualTo(new[] { SetValue(true) }));
            Assert.That((value, hasChanged), Is.EqualTo((true, false)), "a patch change is no Has Changed");
        }

        [Test]
        public void UserToggles_WritesChannelAuthorQt_HasChanged_NoEchoAfterwards()
        {
            var ch = Channel.Create(false);
            Frame(ch, checkable: true);

            UserToggles(true);
            var cmds = Frame(out bool value, out bool hasChanged, checkable: true, @checked: ch);
            Assert.That((value, hasChanged, ch.Value, ch.LatestAuthor), Is.EqualTo((true, true, true, "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(true) }), "the element describes the new state; QtNative does not echo it");

            cmds = Frame(out value, out hasChanged, checkable: true, @checked: ch);
            Assert.That((value, hasChanged), Is.EqualTo((true, false)), "Has Changed for one frame");
            Assert.That(cmds, Is.Empty);

            UserToggles(false);
            Frame(out value, out hasChanged, checkable: true, @checked: ch);
            Assert.That((value, hasChanged, ch.Value, ch.LatestAuthor), Is.EqualTo((false, true, false, "Qt")));
        }

        [Test]
        public void ConflictInTheSameFrame_UserWins()
        {
            var ch = Channel.Create(false);
            Frame(ch, checkable: true);

            ch.Value = false;
            UserToggles(true);
            Frame(out bool value, out bool hasChanged, checkable: true, @checked: ch);
            Assert.That((value, hasChanged, ch.Value, ch.LatestAuthor), Is.EqualTo((true, true, true, "Qt")));
        }

        [Test]
        public void WithoutChannel_ValueFollowsTheUser()
        {
            Frame(checkable: true);
            UserToggles(true);
            Frame(out bool value, out bool hasChanged, checkable: true);
            Assert.That((value, hasChanged), Is.EqualTo((true, true)));
            Frame(out value, out hasChanged, checkable: true);
            Assert.That((value, hasChanged), Is.EqualTo((true, false)));
        }

        [Test]
        public void InteractionPin_PassedToDescription_ChangeByReference()
        {
            var chain = new HoverNode(new RecordingMessages().Errors).Update(null, null);
            var a = Update(out _, out _, out _, interaction: chain);
            Assert.That(a.Interaction, Is.SameAs(chain));
            Assert.That(Update(out _, out _, out _, interaction: chain), Is.SameAs(a));
            Assert.That(Update(out _, out _, out _), Is.Not.SameAs(a));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var triggered = Channel.Create(Unit.Default);
            var ch = Channel.Create(true);
            for (int i = 0; i < 100; i++) Update(out _, out _, out _, checkable: true, onTriggered: triggered, @checked: ch);
            Assert.That(Allocations.Fewest(() => Update(out _, out _, out _, checkable: true, onTriggered: triggered, @checked: ch)), Is.EqualTo(0));
        }
    }
}
