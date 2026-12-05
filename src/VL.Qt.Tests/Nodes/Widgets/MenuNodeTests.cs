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

namespace VL.Qt.Tests.Nodes.Widgets
{
    /// <summary>Menu node: description, TITLE and CLOSE_POLICY before VALUE, open state channel round trips and echo suppression, Spectral variant.</summary>
    public class MenuNodeTests
    {
        private static readonly Vector2 DefaultSize = new(2, 2);
        private static readonly ClosePolicy Both = ClosePolicy.Escape | ClosePolicy.ClickOutside;
        private static readonly Spread<IElement?> Content = Spread.Create<IElement?>(new MenuItem(), new MenuSeparator());
        private MenuNode _node = null!;
        private FeedbackRouter _registry = null!;
        private uint _handle;
        private RecordingSink _sink = null!;
        private Reconciler _reconciler = null!;

        [SetUp]
        public void SetUp()
        {
            _node = new MenuNode(new RecordingMessages().Errors);
            _registry = new FeedbackRouter();
            _handle = _registry.Acquire(new FeedbackSlot(_node.Core.Feedback, 0));
            _sink = new RecordingSink();
            _reconciler = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        [TearDown]
        public void TearDown() => _node.Dispose();

        private Menu Update(out bool value, out bool hasChanged, IChannel<bool>? channel = null, string title = "Menu", ClosePolicy closePolicy = ClosePolicy.Escape | ClosePolicy.ClickOutside,
            bool enabled = true, bool autoSize = true)
            => (Menu)_node.Update(Content, autoSize, DefaultSize, Matrix.Identity, RectangleAnchor.TopLeft, channel, title, closePolicy, enabled, 1, null, null,
                out value, out hasChanged, out _);

        private Menu Update(IChannel<bool>? channel = null) => Update(out _, out _, channel);

        private string[] Frame(out bool value, out bool hasChanged, IChannel<bool>? channel = null, string title = "Menu", ClosePolicy closePolicy = ClosePolicy.Escape | ClosePolicy.ClickOutside,
            bool enabled = true, bool autoSize = true)
        {
            _sink.Clear();
            _reconciler.Update(Update(out value, out hasChanged, channel, title, closePolicy, enabled, autoSize), SpaceMapping.Default);
            return _sink.Commands.ToArray();
        }

        private string[] Frame(IChannel<bool>? channel = null) => Frame(out _, out _, channel);

        private void UserSets(bool open) => _registry.Dispatch(new FeedbackRouterTests.Poll().Value(_handle, Protocol.ValueType.Bool, new byte[] { (byte)(open ? 1 : 0) }).Bytes);

        private static string SetValue(bool v) => $"SET 1 Value bool({(v ? 1 : 0)})";

        [Test]
        public void Defaults()
        {
            var m = Update(out bool value, out bool hasChanged);
            Assert.That(m.Type, Is.EqualTo(ElementType.Menu));
            Assert.That((ushort)ElementType.Menu, Is.EqualTo(Protocol.ElementType.Menu));
            Assert.That((ushort)ElementType.Menu, Is.EqualTo((ushort)58));
            Assert.That((m.Open, m.Title, m.ClosePolicy, m.Enabled, m.AutoSize), Is.EqualTo((false, "Menu", Both, true, true)));
            Assert.That((value, hasChanged), Is.EqualTo((false, false)));
            var raw = new Menu();
            Assert.That((raw.Open, raw.Title, raw.ClosePolicy, raw.Enabled, raw.AutoSize), Is.EqualTo((false, string.Empty, Both, true, true)), "like QtNative: no title until sent");
            Assert.That(m.Children.Length, Is.EqualTo(2));
            Assert.That(m.Feedback.Feedback, Is.SameAs(_node.Core.Feedback));
        }

        [Test]
        public void Title_NullBecomesEmpty()
            => Assert.That(Update(out _, out _, title: null!).Title, Is.Empty);

        [Test]
        public void Reconciler_ChangeDetection_DefaultsNotSent_ChangesAre()
        {
            var cmds = Frame();
            Assert.That(cmds, Does.Contain("CREATE 1 Menu"));
            // Unlike Popup, the node's default title "Menu" differs from QtNative's empty one and is sent.
            Assert.That(cmds, Does.Contain("SET 1 Title string(Menu)"));
            Assert.That(cmds.Where(c => c.StartsWith("SET 1 ", StringComparison.Ordinal) && !c.StartsWith("SET 1 AutoSize ", StringComparison.Ordinal) && !c.StartsWith("SET 1 Size ", StringComparison.Ordinal)
                    && !c.StartsWith("SET 1 Title ", StringComparison.Ordinal)),
                Is.Empty, "closed, Escape and click outside, enabled: QtNative's defaults");

            Assert.That(Frame(), Is.Empty);
            Assert.That(Frame(out _, out _, null, title: "File", closePolicy: ClosePolicy.Escape, enabled: false, autoSize: false), Is.EqualTo(new[]
            {
                "SET 1 AutoSize bool(0)", "SET 1 Title string(File)", "SET 1 ClosePolicy i32(16)", "SET 1 Enabled bool(0)",
            }));
            Assert.That(Frame(out _, out _, null, title: "File", closePolicy: ClosePolicy.ClickOutside, enabled: false, autoSize: false), Is.EqualTo(new[] { "SET 1 ClosePolicy i32(1)" }));
            Assert.That(Frame(out _, out _, null, title: "File", closePolicy: ClosePolicy.None, enabled: false, autoSize: false), Is.EqualTo(new[] { "SET 1 ClosePolicy i32(0)" }));
            Assert.That(Frame(out _, out _, null, title: "File", closePolicy: Both, enabled: false, autoSize: false), Is.EqualTo(new[] { "SET 1 ClosePolicy i32(17)" }));
            Assert.That(Frame(out _, out _, null, title: "Edit", closePolicy: Both, enabled: true, autoSize: false), Is.EqualTo(new[] { "SET 1 Title string(Edit)", "SET 1 Enabled bool(1)" }));
        }

        [Test]
        public void TitleAndClosePolicy_AreSentBeforeValue()
        {
            var ch = Channel.Create(false);
            Frame(out _, out _, ch);
            ch.Value = true;
            var cmds = Frame(out bool value, out _, ch, title: "File", closePolicy: ClosePolicy.None);
            Assert.That(value, Is.True);
            Assert.That(cmds, Is.EqualTo(new[] { "SET 1 Title string(File)", "SET 1 ClosePolicy i32(0)", SetValue(true) }));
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
            Frame(out bool value, out bool hasChanged, ch);
            Assert.That((value, hasChanged), Is.EqualTo((false, false)));

            ch.Value = true;
            Assert.That(Frame(out value, out hasChanged, ch), Is.EqualTo(new[] { SetValue(true) }));
            Assert.That((value, hasChanged), Is.EqualTo((true, false)), "a patch change is no Has Changed");

            ch.Value = false;
            Assert.That(Frame(out value, out hasChanged, ch), Is.EqualTo(new[] { SetValue(false) }));
            Assert.That((value, hasChanged), Is.EqualTo((false, false)));
        }

        [Test]
        public void QtOpens_WritesChannelAuthorQt_HasChanged_NoEchoAfterwards()
        {
            var ch = Channel.Create(false);
            Frame(ch);

            // e.g. the MenuBar entry or a hover opens the submenu
            UserSets(true);
            var cmds = Frame(out bool value, out bool hasChanged, ch);
            Assert.That((value, hasChanged, ch.Value, ch.LatestAuthor), Is.EqualTo((true, true, true, "Qt")));
            Assert.That(cmds, Is.EqualTo(new[] { SetValue(true) }), "the element describes the new state; QtNative does not echo it");

            cmds = Frame(out value, out hasChanged, ch);
            Assert.That((value, hasChanged), Is.EqualTo((true, false)), "Has Changed for one frame");
            Assert.That(cmds, Is.Empty);

            // closed again from the patch
            ch.Value = false;
            Assert.That(Frame(out value, out hasChanged, ch), Is.EqualTo(new[] { SetValue(false) }));
            Assert.That((value, hasChanged), Is.EqualTo((false, false)));
        }

        [Test]
        public void QtCloses_AfterATriggeredItem_WritesChannel()
        {
            var ch = Channel.Create(true);
            Frame(ch);

            UserSets(false);
            Frame(out bool value, out bool hasChanged, ch);
            Assert.That((value, hasChanged, ch.Value, ch.LatestAuthor), Is.EqualTo((false, true, false, "Qt")));
        }

        [Test]
        public void ConflictInTheSameFrame_UserWins()
        {
            var ch = Channel.Create(true);
            Frame(ch);

            ch.Value = true;
            UserSets(false);
            Frame(out bool value, out bool hasChanged, ch);
            Assert.That((value, hasChanged, ch.Value, ch.LatestAuthor), Is.EqualTo((false, true, false, "Qt")));
        }

        [Test]
        public void WithoutChannel_ValueFollowsQt()
        {
            Frame();
            UserSets(true);
            Frame(out bool value, out bool hasChanged);
            Assert.That((value, hasChanged), Is.EqualTo((true, true)));
            Frame(out value, out hasChanged);
            Assert.That((value, hasChanged), Is.EqualTo((true, false)));
            UserSets(false);
            Frame(out value, out hasChanged);
            Assert.That((value, hasChanged), Is.EqualTo((false, true)));
        }

        [Test]
        public void TransformAndAnchor_PlaceItLikeAGroup()
        {
            var moved = (Menu)_node.Update(Content, true, DefaultSize, Matrix.Translation(1, 0, 0), RectangleAnchor.Center, null, "Menu", Both, true, 1, null, null, out _, out _, out _);
            Assert.That(moved.Anchor, Is.EqualTo(RectangleAnchor.Center));
            Assert.That(moved.Transform, Is.EqualTo(Matrix.Translation(1, 0, 0)));
        }

        [Test]
        public void ChildrenAreItemsSeparatorsAndSubmenus_UnconnectedAreSkipped()
        {
            var item = new MenuItem { Text = "Open" };
            var sep = new MenuSeparator();
            var sub = new Menu { Title = "Recent" };
            var m = (Menu)_node.Update(Spread.Create<IElement?>(item, null, sep, sub), true, DefaultSize, Matrix.Identity, RectangleAnchor.TopLeft, null, "File", Both, true, 1, null, null, out _, out _, out _);
            Assert.That(m.Children, Is.EqualTo(new Element[] { item, sep, sub }));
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
            var a = new MenuItem { Text = "A" };
            var b = new MenuSeparator();
            using var n = new MenuSpectralNode(UnexpectedMessages.Store());
            var ch = Channel.Create(true);
            var m = (Menu)n.Update(Spread.Create<IElement?>(a, null, b), false, new Vector2(5, 4), Matrix.Identity, RectangleAnchor.BottomRight, ch, "Edit", ClosePolicy.None, false,
                0.5f, null, null, out bool value, out bool hasChanged, out _);
            Assert.That(m.Children, Is.EqualTo(new Element[] { a, b }));
            Assert.That((m.Open, m.Title, m.ClosePolicy, m.Enabled, m.AutoSize, m.Anchor, value, hasChanged),
                Is.EqualTo((true, "Edit", ClosePolicy.None, false, false, RectangleAnchor.BottomRight, true, false)));
            Assert.That(m.Type, Is.EqualTo(ElementType.Menu));
        }
    }
}
