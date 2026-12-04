using System;
using System.Linq;
using System.Reactive;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Images;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>
    /// ItemDelegate, CheckDelegate, RadioDelegate and SwitchDelegate: description, property diff, the icon, Highlighted, and what each one reports
    /// (clicks, value channel, radio group).
    /// </summary>
    public class DelegateNodeTests
    {
        private static readonly Vector2 DefaultSize = new(1, 0.4f);

        private static QtImage Icon(ulong id = 0x100000003) => new(new QtResource(id));

        /// <summary>A node with its feedback slot, reconciler and sink (ids start at 1).</summary>
        private sealed class Rig<TNode> : IDisposable
        {
            public readonly TNode Node;
            public readonly FeedbackRouter Registry = new();
            public readonly RecordingSink Sink = new();
            public readonly Reconciler Reconciler;
            public readonly uint Handle;

            public Rig(TNode node, ElementFeedback feedback)
            {
                Node = node;
                Handle = Registry.Acquire(new FeedbackSlot(feedback, 0));
                Reconciler = new Reconciler(Sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
            }

            public string[] Frame(Element e)
            {
                Sink.Clear();
                Reconciler.Update(e, SpaceMapping.Default);
                return Sink.Commands.ToArray();
            }

            public void Dispose() => (Node as IDisposable)?.Dispose();
        }

        // ---- ItemDelegate ----

        private static Rig<ItemDelegateNode> NewItem()
        {
            var node = new ItemDelegateNode(new RecordingMessages().Errors);
            return new Rig<ItemDelegateNode>(node, node.Core.Feedback);
        }

        private static ItemDelegate Item(Rig<ItemDelegateNode> r, out bool bang, string text = "ItemDelegate", QtImage? icon = null,
            bool highlighted = false, bool enabled = true, bool autoSize = true, IChannel<Unit>? onClick = null)
            => (ItemDelegate)r.Node.Update(autoSize, DefaultSize, default, RectangleAnchor.Center, onClick, text, icon, highlighted, enabled,
                1, false, false, null, null, null, out bang, out _, out _);

        [Test]
        public void Item_Defaults()
        {
            using var r = NewItem();
            var d = Item(r, out bool bang);
            Assert.That(d.Type, Is.EqualTo(ElementType.ItemDelegate));
            Assert.That((ushort)ElementType.ItemDelegate, Is.EqualTo(Protocol.ElementType.ItemDelegate));
            Assert.That(d.Icon, Is.Null);
            Assert.That((d.Text, d.Highlighted, d.Enabled, d.AutoSize), Is.EqualTo(("ItemDelegate", false, true, true)));
            Assert.That(bang, Is.False);
            Assert.That(d.Feedback.Feedback, Is.SameAs(r.Node.Core.Feedback));
        }

        [Test]
        public void Item_Props_ChangeDetection()
        {
            using var r = NewItem();
            var icon = Icon();
            var a = Item(r, out _);
            Assert.That(Item(r, out _), Is.SameAs(a));
            var b = Item(r, out _, text: "Row", icon: icon, highlighted: true, enabled: false, autoSize: false);
            Assert.That(b, Is.Not.SameAs(a));
            Assert.That((b.Text, b.Icon, b.Highlighted, b.Enabled, b.AutoSize), Is.EqualTo(("Row", icon, true, false, false)));
            Assert.That(Item(r, out _, icon: icon, text: "Row", highlighted: true, enabled: false, autoSize: false), Is.SameAs(b));
            Assert.That(Item(r, out _, text: null!).Text, Is.Empty, "null text -> empty");
        }

        [Test]
        public void Item_Reconciler_SendsOnlyNonDefaults_ThenChanges()
        {
            using var r = NewItem();
            var cmds = r.Frame(Item(r, out _));
            Assert.That(cmds, Does.Contain("CREATE 1 ItemDelegate"));
            Assert.That(cmds, Does.Contain("SET 1 Text string(ItemDelegate)"));
            Assert.That(cmds.Any(c => c.StartsWith("SET 1 Enabled ") || c.StartsWith("SET 1 AutoSize ") || c.StartsWith("SET 1 Highlighted ")
                || c.StartsWith("SET 1 Image ")), Is.False, "QtNative defaults are not sent");
            Assert.That(r.Frame(Item(r, out _)), Is.Empty, "unchanged: nothing");

            var icon = Icon();
            cmds = r.Frame(Item(r, out _, text: "Row", icon: icon, highlighted: true, enabled: false, autoSize: false));
            Assert.That(cmds, Is.EquivalentTo(new[]
            {
                "SET 1 AutoSize bool(0)", "SET 1 Text string(Row)", "SET 1 Enabled bool(0)", $"SET 1 Image u64({icon.Id})", "SET 1 Highlighted bool(1)",
            }));

            cmds = r.Frame(Item(r, out _, text: "Row", icon: null, highlighted: false, enabled: false, autoSize: false));
            Assert.That(cmds, Is.EquivalentTo(new[] { "SET 1 Image u64(0)", "SET 1 Highlighted bool(0)" }), "no icon is the resource 0");
        }

        [Test]
        public void Item_Bang_AndOnClick_OneValuePerClick()
        {
            using var r = NewItem();
            var clicked = Channel.Create(Unit.Default);
            int clicks = 0;
            using var c = clicked.Subscribe(_ => clicks++);
            clicks = 0; // the replay on subscribe

            var d = Item(r, out bool bang, onClick: clicked);
            Assert.That(bang, Is.False);
            Assert.That(d.Interaction, Is.Null, "clicks come from Qt clicked, no handler");

            r.Node.Core.Feedback[0].PendingClicks = 3;
            Item(r, out bang, onClick: clicked);
            Assert.That((clicks, bang, clicked.LatestAuthor), Is.EqualTo((3, true, "Qt")));
            Item(r, out bang, onClick: clicked);
            Assert.That(bang, Is.False, "true for exactly one Update");
        }

        [Test]
        public void Item_UnchangedInputs_NoAllocation()
        {
            using var r = NewItem();
            var clicked = Channel.Create(Unit.Default);
            var icon = Icon();
            for (int i = 0; i < 100; i++) Item(r, out _, icon: icon, onClick: clicked);
            Assert.That(Allocations.Fewest(() => Item(r, out _, icon: icon, onClick: clicked)), Is.EqualTo(0));
        }

        // ---- CheckDelegate and SwitchDelegate: one value channel, EVENT_VALUE (bool) ----

        private static Rig<CheckDelegateNode> NewCheck()
        {
            var node = new CheckDelegateNode(new RecordingMessages().Errors);
            return new Rig<CheckDelegateNode>(node, node.Core.Feedback);
        }

        private static CheckDelegate Check(Rig<CheckDelegateNode> r, out bool value, out bool changed, IChannel<bool>? channel = null,
            string text = "CheckDelegate", QtImage? icon = null, bool highlighted = false, bool enabled = true)
            => (CheckDelegate)r.Node.Update(true, DefaultSize, default, RectangleAnchor.Center, channel, text, icon, highlighted, enabled,
                1, false, false, null, null, null, out value, out changed, out _, out _);

        private static Rig<SwitchDelegateNode> NewSwitch()
        {
            var node = new SwitchDelegateNode(new RecordingMessages().Errors);
            return new Rig<SwitchDelegateNode>(node, node.Core.Feedback);
        }

        private static SwitchDelegate Switch(Rig<SwitchDelegateNode> r, out bool value, out bool changed, IChannel<bool>? channel = null,
            string text = "SwitchDelegate", QtImage? icon = null, bool highlighted = false, bool enabled = true)
            => (SwitchDelegate)r.Node.Update(true, DefaultSize, default, RectangleAnchor.Center, channel, text, icon, highlighted, enabled,
                1, false, false, null, null, null, out value, out changed, out _, out _);

        private static void UserChanges<TNode>(Rig<TNode> r, bool value)
            => r.Registry.Dispatch(new FeedbackRouterTests.Poll().Value(r.Handle, Protocol.ValueType.Bool, new byte[] { (byte)(value ? 1 : 0) }).Bytes);

        private static string SetValue(bool v) => $"SET 1 Value bool({(v ? 1 : 0)})";

        [Test]
        public void Check_Defaults_AndDiff()
        {
            using var r = NewCheck();
            var d = Check(r, out bool value, out bool changed);
            Assert.That(d.Type, Is.EqualTo(ElementType.CheckDelegate));
            Assert.That((ushort)ElementType.CheckDelegate, Is.EqualTo(Protocol.ElementType.CheckDelegate));
            Assert.That((d.Text, d.Value, d.Highlighted, d.Enabled, d.AutoSize), Is.EqualTo(("CheckDelegate", false, false, true, true)));
            Assert.That((value, changed), Is.EqualTo((false, false)));

            var cmds = r.Frame(d);
            Assert.That(cmds, Does.Contain("CREATE 1 CheckDelegate"));
            Assert.That(cmds.Any(c => c.StartsWith("SET 1 Value ")), Is.False, "unchecked is the default");
            Assert.That(r.Frame(Check(r, out _, out _)), Is.Empty);
        }

        [Test]
        public void Switch_Defaults_AndDiff()
        {
            using var r = NewSwitch();
            var d = Switch(r, out bool value, out bool changed);
            Assert.That(d.Type, Is.EqualTo(ElementType.SwitchDelegate));
            Assert.That((ushort)ElementType.SwitchDelegate, Is.EqualTo(Protocol.ElementType.SwitchDelegate));
            Assert.That((d.Text, d.Value, d.Highlighted, d.Enabled, d.AutoSize), Is.EqualTo(("SwitchDelegate", false, false, true, true)));
            Assert.That((value, changed), Is.EqualTo((false, false)));

            Assert.That(r.Frame(d), Does.Contain("CREATE 1 SwitchDelegate"));
            var icon = Icon();
            Assert.That(r.Frame(Switch(r, out _, out _, icon: icon, highlighted: true)),
                Is.EquivalentTo(new[] { $"SET 1 Image u64({icon.Id})", "SET 1 Highlighted bool(1)" }));
        }

        [Test]
        public void Check_StartValueFromPin_ThenSetFromPatch()
        {
            using var r = NewCheck();
            var ch = Channel.Create(true);
            Assert.That(r.Frame(Check(r, out bool value, out bool changed, ch)), Does.Contain(SetValue(true)));
            Assert.That((value, changed), Is.EqualTo((true, false)));
            Assert.That(r.Frame(Check(r, out _, out _, ch)).Where(c => c.StartsWith("SET", StringComparison.Ordinal)), Is.Empty);

            ch.Value = false;
            Assert.That(r.Frame(Check(r, out value, out changed, ch)), Is.EqualTo(new[] { SetValue(false) }));
            Assert.That((value, changed), Is.EqualTo((false, false)), "a patch change is no Has Changed");
        }

        [Test]
        public void Check_UserChange_WritesChannel_HasChangedForOneFrame_NoEcho()
        {
            using var r = NewCheck();
            var ch = Channel.Create(false);
            r.Frame(Check(r, out _, out _, ch));

            UserChanges(r, true);
            var cmds = r.Frame(Check(r, out bool value, out bool changed, ch));
            Assert.That((value, changed, ch.Value, ch.LatestAuthor), Is.EqualTo((true, true, true, "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(true) }), "no-op in Qt, repairs a stale SET");

            cmds = r.Frame(Check(r, out value, out changed, ch));
            Assert.That((value, changed), Is.EqualTo((true, false)));
            Assert.That(cmds, Is.Empty, "the channel write of Qt is not seen as a patch change");
        }

        [Test]
        public void Switch_UserChange_WritesChannel_UserWinsInTheSameFrame()
        {
            using var r = NewSwitch();
            var ch = Channel.Create(false);
            r.Frame(Switch(r, out _, out _, ch));

            ch.Value = true; // patch
            UserChanges(r, false); // user, same frame
            var cmds = r.Frame(Switch(r, out bool value, out bool changed, ch));
            Assert.That((value, changed, ch.Value, ch.LatestAuthor), Is.EqualTo((false, true, false, "Qt")));
            Assert.That(cmds, Is.Empty, "the user's value equals the last one sent");
            Assert.That(r.Frame(Switch(r, out _, out _, ch)), Is.Empty, "stable afterwards");
        }

        [Test]
        public void Check_WithoutChannel_ValueFollowsTheUser()
        {
            using var r = NewCheck();
            r.Frame(Check(r, out _, out _));
            UserChanges(r, true);
            Check(r, out bool value, out bool changed);
            Assert.That((value, changed), Is.EqualTo((true, true)));
            Check(r, out value, out changed);
            Assert.That((value, changed), Is.EqualTo((true, false)));
        }

        [Test]
        public void CheckAndSwitch_UnchangedInputs_NoAllocation()
        {
            using var c = NewCheck();
            using var s = NewSwitch();
            var ch = Channel.Create(true);
            for (int i = 0; i < 100; i++) { Check(c, out _, out _, ch); Switch(s, out _, out _, ch); }
            Assert.That(Allocations.Fewest(() => Check(c, out _, out _, ch)), Is.EqualTo(0));
            Assert.That(Allocations.Fewest(() => Switch(s, out _, out _, ch)), Is.EqualTo(0));
        }

        // ---- RadioDelegate: the group is one channel, a click is EVENT_CLICK ----

        private static Rig<RadioDelegateNode> NewRadio()
        {
            var node = new RadioDelegateNode(new RecordingMessages().Errors);
            return new Rig<RadioDelegateNode>(node, node.Core.Feedback);
        }

        private static RadioDelegate Radio(Rig<RadioDelegateNode> r, int index, out bool @checked, IChannel<int>? channel = null,
            string text = "RadioDelegate", QtImage? icon = null, bool highlighted = false, bool enabled = true)
            => (RadioDelegate)r.Node.Update(true, DefaultSize, default, RectangleAnchor.Center, channel, index, text, icon, highlighted, enabled,
                1, false, false, null, null, null, out @checked, out _, out _);

        private static void Click(Rig<RadioDelegateNode> r) => r.Registry.Dispatch(new FeedbackRouterTests.Poll().Click(r.Handle, 1).Bytes);

        [Test]
        public void Radio_Defaults_AndDiff()
        {
            using var r = NewRadio();
            var d = Radio(r, 1, out bool @checked);
            Assert.That(d.Type, Is.EqualTo(ElementType.RadioDelegate));
            Assert.That((ushort)ElementType.RadioDelegate, Is.EqualTo(Protocol.ElementType.RadioDelegate));
            Assert.That((d.Text, d.Checked, d.Highlighted, d.Enabled, d.AutoSize), Is.EqualTo(("RadioDelegate", false, false, true, true)));
            Assert.That(@checked, Is.False, "nothing is checked without a channel until the first click");
            Assert.That(r.Frame(d), Does.Contain("CREATE 1 RadioDelegate"));
            Assert.That(r.Frame(Radio(r, 1, out _)), Is.Empty);
        }

        [Test]
        public void Radio_CheckedIsIndexEqualsValue_ClickWritesIndexIntoChannel()
        {
            using var r = NewRadio();
            var ch = Channel.Create(0);
            r.Frame(Radio(r, 1, out _, ch));

            Click(r);
            var cmds = r.Frame(Radio(r, 1, out bool @checked, ch));
            Assert.That((@checked, ch.Value, ch.LatestAuthor), Is.EqualTo((true, 1, "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(true) }), "Qt does not toggle itself, the node sends the state");
            Assert.That(r.Frame(Radio(r, 1, out _, ch)), Is.Empty);

            ch.Value = 2;
            Assert.That(r.Frame(Radio(r, 1, out @checked, ch)), Is.EqualTo(new[] { SetValue(false) }));
            Assert.That(@checked, Is.False);
        }

        [Test]
        public void Radio_TwoOnOneChannel_AreExclusive()
        {
            using var a = NewRadio();
            using var b = NewRadio();
            var ch = Channel.Create(-1);
            a.Frame(Radio(a, 1, out bool ca, ch));
            b.Frame(Radio(b, 2, out bool cb, ch));
            Assert.That((ca, cb), Is.EqualTo((false, false)));

            Click(a);
            a.Frame(Radio(a, 1, out ca, ch));
            b.Frame(Radio(b, 2, out cb, ch));
            Assert.That((ca, cb, ch.Value), Is.EqualTo((true, false, 1)));

            Click(b);
            b.Frame(Radio(b, 2, out cb, ch));
            var cmds = a.Frame(Radio(a, 1, out ca, ch));
            Assert.That((ca, cb, ch.Value), Is.EqualTo((false, true, 2)));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(false) }), "the first radio is unchecked through the channel");
        }

        [Test]
        public void Radio_UnchangedInputs_NoAllocation()
        {
            using var r = NewRadio();
            var ch = Channel.Create(1);
            for (int i = 0; i < 100; i++) Radio(r, 1, out _, ch);
            Assert.That(Allocations.Fewest(() => Radio(r, 1, out _, ch)), Is.EqualTo(0));
        }
    }
}
