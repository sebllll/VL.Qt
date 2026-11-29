using System;
using System.Linq;
using NUnit.Framework;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;

namespace VL.Qt.Tests.Nodes.Interaction
{
    /// <summary>The Link node: the handler at a rich text element, the warning at a plain Text, the pull of the hovered link and the clicks.</summary>
    public class LinkTests
    {
        private RecordingSink _sink = null!;
        private Reconciler _rec = null!;
        private InteractionRegistry _interactions = null!;

        [SetUp]
        public void SetUp()
        {
            _sink = new RecordingSink();
            _interactions = new InteractionRegistry();
            _rec = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), _interactions);
        }

        private void Frame(Element root)
        {
            _sink.Clear();
            _rec.Update(root, SpaceMapping.Default);
        }

        private static string[] Handlers(RecordingSink sink)
            => sink.Commands.Where(c => c.Contains(nameof(Protocol.ElementType.LinkHandler))).ToArray();

        private static RichText Chain() => RichText.Empty.AddSpan("see", null, TextRole.None, "https://example.org");

        private static byte[] Utf8(string s) => System.Text.Encoding.UTF8.GetBytes(s);

        [Test]
        public void HtmlText_GetsTheHandler_WithoutProperties()
        {
            var m = new RecordingMessages();
            using var link = new LinkNode(m.Errors);
            using var text = new TextNode(new RecordingMessages().Errors);
            var chain = link.Update(null, null, null);

            Frame(text.UpdateText(text: "<a href=\"x\">x</a>", format: TextFormat.Html, interaction: chain).Element);

            Assert.That(Handlers(_sink), Is.EqualTo(new[] { $"CREATE 2 {nameof(Protocol.ElementType.LinkHandler)}" }));
            Assert.That(_sink.Commands, Does.Contain("REPARENT 2 1 0"));
            Assert.That(_sink.OfOp("SET").Where(c => c.StartsWith("SET 2")), Is.Empty);
            link.Update(null, null, null);
            Assert.That(link.Core.Warning, Is.Null);
            Assert.That(m.Shown, Is.Null);
        }

        [Test]
        public void RichTextChain_GetsTheHandler()
        {
            using var link = new LinkNode(new RecordingMessages().Errors);
            using var text = new TextNode(new RecordingMessages().Errors);
            var chain = link.Update(null, null, null);

            Frame(text.UpdateText(richText: Chain(), interaction: chain).Element);

            Assert.That(Handlers(_sink), Has.Length.EqualTo(1));
        }

        [Test]
        public void PlainText_NoHandler_WarnsOnce_AndClearsWhenTheTextBecomesRich()
        {
            var m = new RecordingMessages();
            using var link = new LinkNode(m.Errors);
            using var text = new TextNode(new RecordingMessages().Errors);
            var chain = link.Update(null, null, null);

            Frame(text.UpdateText(text: "plain", interaction: chain).Element);
            Assert.That(Handlers(_sink), Is.Empty, "no QtNative object for a plain Text");
            Assert.That(_sink.Commands, Does.Not.Contain("REPARENT 2 1 0"));
            link.Update(null, null, null);
            Assert.That(link.Core.Warning, Is.EqualTo(LinkInteraction.UnsupportedWarning));
            Assert.That(m.ShownSeverity, Is.EqualTo(VL.Lang.MessageSeverity.Warning));
            Assert.That(m.Shows, Is.EqualTo(1));

            for (int i = 0; i < 3; i++)
            {
                Frame(text.UpdateText(text: "plain", interaction: chain).Element);
                link.Update(null, null, null);
            }
            Assert.That(m.Shows, Is.EqualTo(1), "said once");

            Frame(text.UpdateText(text: "<a href=\"x\">x</a>", format: TextFormat.Html, interaction: chain).Element);
            link.Update(null, null, null);
            Assert.That(Handlers(_sink), Has.Length.EqualTo(1));
            Assert.That(link.Core.Warning, Is.Null, "the Text became rich: warning gone");
        }

        [Test]
        public void PlainText_RemovedChain_ClearsTheWarning()
        {
            var m = new RecordingMessages();
            using var link = new LinkNode(m.Errors);
            using var text = new TextNode(new RecordingMessages().Errors);
            var chain = link.Update(null, null, null);

            Frame(text.UpdateText(text: "plain", interaction: chain).Element);
            link.Update(null, null, null);
            Assert.That(link.Core.Warning, Is.Not.Null);

            Frame(text.UpdateText(text: "plain", interaction: null).Element);
            link.Update(null, null, null);
            Assert.That(link.Core.Warning, Is.Null);
            Assert.That(_interactions.Count, Is.Zero);
        }

        [Test]
        public void PlainText_TwoElements_WarningStaysUntilTheLastGoes_DiscardClearsIt()
        {
            using var link = new LinkNode(new RecordingMessages().Errors);
            using var text1 = new TextNode(new RecordingMessages().Errors);
            using var text2 = new TextNode(new RecordingMessages().Errors);
            var rec2 = new Reconciler(new RecordingSink(), new IdAllocator(), new OccurrenceRegistry(), _interactions);
            var chain = link.Update(null, null, null);

            Frame(text1.UpdateText(text: "plain", interaction: chain).Element);
            rec2.Update(text2.UpdateText(text: "plain", interaction: chain).Element, SpaceMapping.Default);
            link.Update(null, null, null);
            Assert.That(link.Core.Warning, Is.EqualTo(LinkInteraction.UnsupportedWarning));

            Frame(text1.UpdateText(text: "plain", interaction: null).Element);
            link.Update(null, null, null);
            Assert.That(link.Core.Warning, Is.EqualTo(LinkInteraction.UnsupportedWarning), "the other Text still has the Link");

            rec2.Discard();
            link.Update(null, null, null);
            Assert.That(link.Core.Warning, Is.Null, "the resync clears it");
            Assert.That(_interactions.Count, Is.Zero);
        }

        [Test]
        public void Router_HoveredLink_SetAndCleared_ClicksInOrder()
        {
            var feedback = new ElementFeedback();
            var router = new FeedbackRouter();
            uint id = router.Acquire(new FeedbackSlot(feedback, 0));

            router.Dispatch(new FeedbackRouterTests.Poll().Add(Protocol.EventId.LinkHovered, id, Utf8("https://example.org/ä")).Bytes);
            Assert.That(feedback.HoveredLink(), Is.EqualTo("https://example.org/ä"));

            router.Dispatch(new FeedbackRouterTests.Poll().Add(Protocol.EventId.LinkHovered, id, []).Bytes);
            Assert.That(feedback.HoveredLink(), Is.Empty, "an empty address = no link");

            var result = router.Dispatch(new FeedbackRouterTests.Poll()
                .Add(Protocol.EventId.LinkClicked, id, Utf8("a"))
                .Add(Protocol.EventId.LinkClicked, id, Utf8("b"))
                .Add(Protocol.EventId.LinkClicked, id, Utf8("a")).Bytes);
            Assert.That(result.Applied, Is.EqualTo(3));
            Assert.That(feedback.TakeLinkClicks(), Is.EqualTo(new[] { "a", "b", "a" }));
            Assert.That(feedback.TakeLinkClicks(), Is.Null, "taken once");
        }

        [Test]
        public void Router_ReleasedId_ClearsTheHoveredLink()
        {
            var feedback = new ElementFeedback();
            var router = new FeedbackRouter();
            uint id = router.Acquire(new FeedbackSlot(feedback, 0));
            router.Dispatch(new FeedbackRouterTests.Poll().Add(Protocol.EventId.LinkHovered, id, Utf8("x")).Bytes);

            router.Release(id);

            Assert.That(feedback.HoveredLink(), Is.Empty);
        }

        [Test]
        public void Router_EmptyClick_IsIgnored()
        {
            var feedback = new ElementFeedback();
            var router = new FeedbackRouter();
            uint id = router.Acquire(new FeedbackSlot(feedback, 0));

            var result = router.Dispatch(new FeedbackRouterTests.Poll().Add(Protocol.EventId.LinkClicked, id, []).Bytes);

            Assert.That(result.Ignored, Is.EqualTo(1));
            Assert.That(feedback.TakeLinkClicks(), Is.Null);
        }

        [Test]
        public void Node_PullsHoveredLinkOnChange_AndEveryClick()
        {
            using var node = new LinkNode(new RecordingMessages().Errors);
            var hovered = Channel.Create("start");
            var clicked = Channel.Create("");
            int hoverWrites = 0;
            var clicks = new System.Collections.Generic.List<string>();
            using var s1 = hovered.Subscribe(_ => hoverWrites++);
            using var s2 = clicked.Subscribe(v => clicks.Add(v ?? ""));
            hoverWrites = 0;
            clicks.Clear();

            node.Update(null, hovered, clicked);
            Assert.That(hovered.Value, Is.Empty, "empty while no link is hovered");
            Assert.That(hovered.LatestAuthor, Is.EqualTo("Qt"));
            Assert.That(clicks, Is.Empty);
            int afterFirst = hoverWrites;

            node.Update(null, hovered, clicked);
            Assert.That(hoverWrites, Is.EqualTo(afterFirst), "no second write");

            var s = node.Core.Feedback[0];
            s.HoveredLink = "https://a";
            s.PendingLinkClicks = new System.Collections.Generic.List<string> { "https://a", "https://a" };
            node.Update(null, hovered, clicked);
            Assert.That(hovered.Value, Is.EqualTo("https://a"));
            Assert.That(clicks, Is.EqualTo(new[] { "https://a", "https://a" }), "one value per click, also when equal");
            Assert.That(clicked.LatestAuthor, Is.EqualTo("Qt"));

            node.Update(null, hovered, clicked);
            Assert.That(clicks, Has.Count.EqualTo(2), "clicks are taken once");
        }

        [Test]
        public void Node_Unconnected_DropsClicks_NoBacklog()
        {
            using var node = new LinkNode(new RecordingMessages().Errors);
            var s = node.Core.Feedback[0];
            s.PendingLinkClicks = new System.Collections.Generic.List<string> { "a", "b" };

            node.Update(null, null, null);
            Assert.That(node.Core.Feedback.TakeLinkClicks(), Is.Null);

            var clicked = Channel.Create("");
            var clicks = new System.Collections.Generic.List<string>();
            using var sub = clicked.Subscribe(v => clicks.Add(v ?? ""));
            clicks.Clear();
            node.Update(null, null, clicked);
            Assert.That(clicks, Is.Empty, "no flood of old clicks when connected later");
        }

        [Test]
        public void Node_ChangeDetection_SameInstanceWhileNothingChanges()
        {
            using var node = new LinkNode(new RecordingMessages().Errors);
            var a = node.Update(null, null, null);
            Assert.That(node.Update(null, null, null), Is.SameAs(a));
            Assert.That(node.Update(a, null, null), Is.Not.SameAs(a), "another input chain = a new link");
        }
    }
}
