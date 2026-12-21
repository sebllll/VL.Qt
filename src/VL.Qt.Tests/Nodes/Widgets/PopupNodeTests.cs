using System;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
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
    /// <summary>Popup node: description, MODAL and CLOSE_POLICY before VALUE, open state channel round trips and echo suppression.</summary>
    public class PopupNodeTests
    {
        private static readonly Vector2 DefaultSize = new(3, 2);
        private static readonly ClosePolicy Both = ClosePolicy.Escape | ClosePolicy.ClickOutside;
        private static readonly Spread<IElement?> Content = Spread.Create<IElement?>(new Rectangle());
        private PopupNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new PopupNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter();
            _handle = _registry.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private Popup Update(out bool value, out bool bang, IChannel<bool>? channel = null, bool modal = false, ClosePolicy closePolicy = ClosePolicy.Escape | ClosePolicy.ClickOutside,
            bool enabled = true, bool autoSize = true)
            => (Popup)_node.Update(Content, autoSize, DefaultSize, Matrix.Identity, RectangleAnchor.TopLeft, channel, modal, closePolicy, enabled, 1, null, null,
                out value, out bang, out _);

        private Popup Update(IChannel<bool>? channel = null) => Update(out _, out _, channel);

        private string[] Frame(out bool value, out bool bang, IChannel<bool>? channel = null, bool modal = false, ClosePolicy closePolicy = ClosePolicy.Escape | ClosePolicy.ClickOutside,
            bool enabled = true, bool autoSize = true)
        {
            _sink.Clear();
            _reconciler.Update(Update(out value, out bang, channel, modal, closePolicy, enabled, autoSize), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private string[] Frame(IChannel<bool>? channel = null) => Frame(out _, out _, channel);

        private void UserSets(bool open) => _registry.Dispatch(new FeedbackRouterTests.Poll().Value(_handle, Protocol.ValueType.Bool, new byte[] { (byte)(open ? 1 : 0) }).Bytes);

        private static string SetValue(bool v) => $"SET 1 Value bool({(v ? 1 : 0)})";

        [Test]
        public void Defaults()
        {
            var p = Update(out bool value, out bool bang);
            Assert.That(p.Type, Is.EqualTo(ElementType.Popup));
            Assert.That((ushort)ElementType.Popup, Is.EqualTo(Protocol.ElementType.Popup));
            Assert.That((ushort)ElementType.Popup, Is.EqualTo((ushort)49));
            Assert.That((p.Open, p.Modal, p.ClosePolicy, p.Enabled, p.AutoSize), Is.EqualTo((false, false, Both, true, true)));
            Assert.That((value, bang), Is.EqualTo((false, false)));
            var raw = new Popup();
            Assert.That((raw.Open, raw.Modal, raw.ClosePolicy, raw.Enabled, raw.AutoSize), Is.EqualTo((false, false, Both, true, true)), "like QtNative");
            Assert.That(p.Children.Length, Is.EqualTo(1));
            Assert.That(p.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void ClosePolicy_ValuesAndMappingToQtBits()
        {
            Assert.That(new[] { ClosePolicy.None, ClosePolicy.Escape, ClosePolicy.ClickOutside }.Select(c => (int)c), Is.EqualTo(new[] { 0, 1, 2 }));
            // Qt: CloseOnEscape 0x10, CloseOnPressOutside 0x01 (CloseOnPressOutsideParent 0x02 is not used).
            Assert.That(PropertyDiff.ToQtClosePolicy(ClosePolicy.None), Is.EqualTo(0));
            Assert.That(PropertyDiff.ToQtClosePolicy(ClosePolicy.Escape), Is.EqualTo(0x10));
            Assert.That(PropertyDiff.ToQtClosePolicy(ClosePolicy.ClickOutside), Is.EqualTo(0x01));
            Assert.That(PropertyDiff.ToQtClosePolicy(Both), Is.EqualTo(0x11), "QtNative's default");
        }

        [Test]
        public void Reconciler_ChangeDetection_DefaultsNotSent_ChangesAre()
        {
            var cmds = Frame();
            Assert.That(cmds, Does.Contain("CREATE 1 Popup"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 ", StringComparison.Ordinal) && !c.StartsWith("SET 1 AutoSize ", StringComparison.Ordinal) && !c.StartsWith("SET 1 Size ", StringComparison.Ordinal)),
                Is.Empty, "closed, not modal, Escape and click outside, enabled: QtNative's defaults");

            Assert.That(Frame(), Is.Empty);
            Assert.That(Frame(out _, out _, null, modal: true, closePolicy: ClosePolicy.Escape, enabled: false, autoSize: false), Is.EqualTo(new[]
            {
                "SET 1 AutoSize bool(0)", "SET 1 Modal bool(1)", "SET 1 ClosePolicy i32(16)", "SET 1 Enabled bool(0)",
            }));
            Assert.That(Frame(out _, out _, null, modal: true, closePolicy: ClosePolicy.ClickOutside, enabled: false, autoSize: false), Is.EqualTo(new[] { "SET 1 ClosePolicy i32(1)" }));
            Assert.That(Frame(out _, out _, null, modal: true, closePolicy: ClosePolicy.None, enabled: false, autoSize: false), Is.EqualTo(new[] { "SET 1 ClosePolicy i32(0)" }));
            Assert.That(Frame(out _, out _, null, modal: true, closePolicy: Both, enabled: false, autoSize: false), Is.EqualTo(new[] { "SET 1 ClosePolicy i32(17)" }));
        }

        [Test]
        public void ModalAndClosePolicy_AreSentBeforeValue()
        {
            var ch = Channel.Create(false);
            Frame(out _, out _, ch);
            ch.Value = true;
            var cmds = Frame(out bool value, out _, ch, modal: true, closePolicy: ClosePolicy.None);
            Assert.That(value, Is.True);
            Assert.That(cmds, Is.EqualTo(new[] { "SET 1 Modal bool(1)", "SET 1 ClosePolicy i32(0)", SetValue(true) }));
        }

        [Test]
        public void OpenAtStart_IsSentOnCreate()
        {
            var cmds = Frame(Channel.Create(true));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 Value ", StringComparison.Ordinal)), Is.EqualTo(new[] { SetValue(true) }));
        }

        [Test]
        public void StartValueFromPin_ThenSetFromPatch()
        {
            var ch = Channel.Create(false);
            Frame(out bool value, out bool bang, ch);
            Assert.That((value, bang), Is.EqualTo((false, false)));

            ch.Value = true;
            Assert.That(Frame(out value, out bang, ch), Is.EqualTo(new[] { SetValue(true) }));
            Assert.That((value, bang), Is.EqualTo((true, false)), "a patch change is no Has Changed");

            ch.Value = false;
            Assert.That(Frame(out value, out bang, ch), Is.EqualTo(new[] { SetValue(false) }));
            Assert.That((value, bang), Is.EqualTo((false, false)));
        }

        [Test]
        public void UserCloses_WritesChannel_HasChanged_NoEchoAfterwards()
        {
            var ch = Channel.Create(true);
            Frame(ch);

            UserSets(false);
            var cmds = Frame(out bool value, out bool bang, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((false, true, false, "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(false) }), "the element describes the new state; QtNative does not echo it");

            cmds = Frame(out value, out bang, ch);
            Assert.That((value, bang), Is.EqualTo((false, false)), "Has Changed for one frame");
            Assert.That(cmds, Is.Empty);

            // opened again from the patch
            ch.Value = true;
            Assert.That(Frame(out value, out bang, ch), Is.EqualTo(new[] { SetValue(true) }));
            Assert.That((value, bang), Is.EqualTo((true, false)));
        }

        [Test]
        public void ConflictInTheSameFrame_UserWins()
        {
            var ch = Channel.Create(true);
            Frame(ch);

            ch.Value = true;
            UserSets(false);
            Frame(out bool value, out bool bang, ch);
            Assert.That((value, bang, ch.Value, ch.LatestAuthor), Is.EqualTo((false, true, false, "Qt")));
        }

        [Test]
        public void WithoutChannel_ValueFollowsTheUser()
        {
            Frame();
            UserSets(true);
            Frame(out bool value, out bool bang);
            Assert.That((value, bang), Is.EqualTo((true, true)));
            Frame(out value, out bang);
            Assert.That((value, bang), Is.EqualTo((true, false)));
            UserSets(false);
            Frame(out value, out bang);
            Assert.That((value, bang), Is.EqualTo((false, true)));
        }

        [Test]
        public void TransformAndAnchor_PlaceItLikeAGroup()
        {
            var moved = (Popup)_node.Update(Content, true, DefaultSize, Matrix.Translation(1, 0, 0), RectangleAnchor.Center, null, false, Both, true, 1, null, null, out _, out _, out _);
            Assert.That(moved.Anchor, Is.EqualTo(RectangleAnchor.Center));
            Assert.That(moved.Transform, Is.EqualTo(Matrix.Translation(1, 0, 0)));
        }

        [Test]
        public void UnchangedInputs_NoAllocation()
        {
            var ch = Channel.Create(true);
            for (int i = 0; i < 100; i++) Update(ch);
            Assert.That(Allocations.Fewest(() => Update(ch)), Is.EqualTo(0));
        }

        [Test]
        public void Spectral_SpreadChildren_AndPins()
        {
            var a = new Rectangle { Size = new Vector2(1, 0.5f) };
            var b = new Rectangle { Size = new Vector2(2, 1) };
            using var n = new PopupSpectralNode(UnexpectedMessages.Store());
            var ch = Channel.Create(true);
            var p = (Popup)n.Update(Spread.Create<IElement?>(a, null, b), false, new Vector2(5, 4), Matrix.Identity, RectangleAnchor.BottomRight, ch, true, ClosePolicy.None, false,
                0.5f, null, null, out bool value, out bool bang, out _);
            Assert.That(p.Children, Is.EqualTo(new Element[] { a, b }));
            Assert.That((p.Open, p.Modal, p.ClosePolicy, p.Enabled, p.AutoSize, p.Anchor, value, bang),
                Is.EqualTo((true, true, ClosePolicy.None, false, false, RectangleAnchor.BottomRight, true, false)));
            Assert.That(p.Type, Is.EqualTo(ElementType.Popup));
        }
    }
}
