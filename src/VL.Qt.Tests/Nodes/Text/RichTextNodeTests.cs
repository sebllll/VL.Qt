using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;
using F = VL.Qt.Wire.Protocol.TextStyleField;

namespace VL.Qt.Tests.Nodes.TextFormatting
{
    /// <summary>The Span, Paragraph and LineBreak nodes, and the Rich Text pin of Text.</summary>
    public class RichTextNodeTests
    {
        private const ushort First = Protocol.TextStyleFirstSpanSlot;

        private RecordingSink _sink = null!;
        private Reconciler _rec = null!;

        [SetUp]
        public void SetUp()
        {
            _sink = new RecordingSink();
            _rec = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        private void Frame(Element root, SpaceMapping? mapping = null)
        {
            _sink.Clear();
            _rec.Update(root, mapping ?? SpaceMapping.Default);
        }

        private static TextStyle Wght(float value) => new() { VariableAxes = Spread.Create(new FontAxis("wght", value)) };

        private static RichTextRun[] Runs(RichText text) => text.Runs.ToArray();

        private static RichText Chain(string text, TextStyle? style = null, TextRole role = TextRole.None)
            => RichText.Empty.AddSpan(text, style, role, "");

        private bool Sent(string prefix) => _sink.Commands.Any(c => c.StartsWith(prefix, System.StringComparison.Ordinal));

        // ---- nodes ----

        [Test]
        public void Chain_KeepsTheOrderOfTheNodes()
        {
            using var heading = new ParagraphNode(null!);
            using var first = new SpanNode(null!);
            using var brk = new LineBreakNode(null!);
            using var second = new SpanNode(null!);
            var style = new TextStyle { Weight = 700 };

            var chain = heading.Update(null, style, TextRole.H1);
            chain = first.Update(chain, "Title", null, TextRole.None, "");
            chain = brk.Update(chain);
            chain = second.Update(chain, "more", style, TextRole.Strong, "");

            var runs = Runs(chain);
            Assert.That(runs.Select(r => r.Kind), Is.EqualTo(new[]
                { RichTextRunKind.Paragraph, RichTextRunKind.Span, RichTextRunKind.LineBreak, RichTextRunKind.Span }));
            Assert.That(runs[0].Role, Is.EqualTo(TextRole.H1));
            Assert.That(runs[0].Style, Is.SameAs(style));
            Assert.That(runs[1].Text, Is.EqualTo("Title"));
            Assert.That(runs[3].Text, Is.EqualTo("more"));
            Assert.That(runs[3].Role, Is.EqualTo(TextRole.Strong));
        }

        [Test]
        public void Span_WithoutInput_StartsTheChain()
        {
            using var span = new SpanNode(null!);
            var chain = span.Update(null, "a", null, TextRole.None, null!);
            Assert.That(chain.Count, Is.EqualTo(1));
            Assert.That(Runs(chain)[0].Link, Is.Empty);
        }

        [Test]
        public void Span_LinkSetsTheLinkRole_UnlessARoleIsSet()
        {
            using var span = new SpanNode(null!);

            var link = span.Update(null, "a", null, TextRole.None, "https://example.org");
            Assert.That(Runs(link)[0].Role, Is.EqualTo(TextRole.Link));
            Assert.That(Runs(link)[0].Link, Is.EqualTo("https://example.org"));

            var role = span.Update(null, "a", null, TextRole.Code, "https://example.org");
            Assert.That(Runs(role)[0].Role, Is.EqualTo(TextRole.Code));
            Assert.That(Runs(role)[0].Link, Is.EqualTo("https://example.org"));

            var plain = span.Update(null, "a", null, TextRole.None, "");
            Assert.That(Runs(plain)[0].Role, Is.EqualTo(TextRole.None), "no link, no role");
        }

        [Test]
        public void Nodes_SameInputs_SameInstance_ChangedInput_NewInstance()
        {
            using var span = new SpanNode(null!);
            using var paragraph = new ParagraphNode(null!);
            using var brk = new LineBreakNode(null!);
            var style = new TextStyle { Weight = 700 };

            var a = span.Update(null, "a", style, TextRole.None, "");
            Assert.That(span.Update(null, "a", style, TextRole.None, ""), Is.SameAs(a));
            Assert.That(span.Update(null, "b", style, TextRole.None, ""), Is.Not.SameAs(a), "text");
            var b = span.Update(null, "a", style, TextRole.None, "");
            Assert.That(span.Update(null, "a", new TextStyle { Weight = 700 }, TextRole.None, ""), Is.Not.SameAs(b), "an equal style is another style");

            var p = paragraph.Update(a, style, TextRole.H2);
            Assert.That(paragraph.Update(a, style, TextRole.H2), Is.SameAs(p));
            Assert.That(paragraph.Update(a, style, TextRole.H3), Is.Not.SameAs(p));

            var l = brk.Update(p);
            Assert.That(brk.Update(p), Is.SameAs(l));
            Assert.That(brk.Update(a), Is.Not.SameAs(l));
        }

        [Test]
        public void Nodes_EqualInputFromAnotherInstance_KeepsTheOutput()
        {
            using var upstreamA = new SpanNode(null!);
            using var upstreamB = new SpanNode(null!);
            using var span = new SpanNode(null!);
            var one = upstreamA.Update(null, "a", null, TextRole.None, "");
            var out1 = span.Update(one, "b", null, TextRole.None, "");

            var equal = upstreamB.Update(null, "a", null, TextRole.None, "");
            Assert.That(equal, Is.Not.SameAs(one));
            Assert.That(span.Update(equal, "b", null, TextRole.None, ""), Is.SameAs(out1));
        }

        // ---- Text node ----

        [Test]
        public void RichText_CreatesRichTextElement_SendsRunsAndSlots_NoText()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            var bold = new TextStyle { Weight = 700 };

            var text = (Text)node.UpdateText(text: "ignored", richText: Chain("Hi", bold)).Element;
            Frame(text);

            Assert.That(text.Type, Is.EqualTo(ElementType.RichText));
            Assert.That(_sink.Commands, Does.Contain("CREATE 1 RichText"));
            Assert.That(_sink.Commands, Does.Contain($"RICH_TEXT 1 Span:{First}:0:Hi:"));
            Assert.That(Sent("SET 1 Text "), Is.False, "the chain wins over Text");
            Assert.That(_sink.OfOp("TEXT_STYLES"), Is.EqualTo(new[] { $"TEXT_STYLES 1 0 {First}/{F.Weight}=i32(700)" }));
        }

        [Test]
        public void RichText_RoleSlotsAreSentLikeForHtml()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            var sheet = new TextStyleSheet { Strong = new TextStyle { Italic = true } };

            Frame(node.UpdateText(richText: Chain("Hi", null, TextRole.Strong), textStyleSheet: sheet).Element);

            Assert.That(_sink.OfOp("TEXT_STYLES"), Is.EqualTo(new[] { $"TEXT_STYLES 1 0 {(int)TextRole.Strong}/{F.Italic}=bool(1)" }));
        }

        [Test]
        public void RichText_Unchanged_SendsNothing()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            var bold = new TextStyle { Weight = 700 };
            RichText Build() => Chain("Hi", bold).AddSpan("x", null, TextRole.None, "");
            Frame(node.UpdateText(richText: Build()).Element);

            // An equal chain built again (new instance) is no change.
            Frame(node.UpdateText(richText: Build()).Element);

            Assert.That(_sink.Commands, Is.Empty);
        }

        [Test]
        public void RichText_AnimatingOneSpansStyle_SendsOneSlotField_NoRuns()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            var fixedStyle = new TextStyle { Weight = 700 };
            RichText Build(TextStyle animated) => Chain("a", fixedStyle).AddSpan("b", animated, TextRole.None, "").AddSpan("c", fixedStyle, TextRole.None, "");
            Frame(node.UpdateText(richText: Build(Wght(400))).Element);

            // A TextStyle node returns a new style when its axis changes: the chain is another chain, the wire is not.
            Frame(node.UpdateText(richText: Build(Wght(500))).Element);

            Assert.That(_sink.Commands, Has.Count.EqualTo(1));
            Assert.That(_sink.Commands[0], Does.StartWith($"TEXT_STYLES 1 0 {First + 1}/{F.VariableAxes}="));
        }

        [Test]
        public void RichText_HelpPatchChain_AnimatedAxisIsSentEveryFrame()
        {
            // The nodes of "HowTo Build Rich Text" as vvvv calls them, one Update per frame: an LFO value through FontAxis, a spread
            // and TextStyle into the second span of an H1 paragraph, then a paragraph, a line break, a link span and a style sheet.
            using var axis = new FontAxisNode(null!);
            using var style = new TextStyleNode(null!);
            using var linkStyle = new TextStyleNode(null!);
            using var sheet = new TextStyleSheetNode(null!);
            using var heading = new ParagraphNode(null!);
            using var textIn = new SpanNode(null!);
            using var motion = new SpanNode(null!);
            using var paragraph = new ParagraphNode(null!);
            using var plain = new SpanNode(null!);
            using var brk = new LineBreakNode(null!);
            using var link = new SpanNode(null!);
            using var node = new TextNode(new RecordingMessages().Errors);
            Element Patch(float wght)
            {
                var axes = Spread.Create(axis.Update("wght", wght));
                var s = style.Update(default, default, default, default, default, default, default, default, default, axes, default);
                var l = linkStyle.Update(default, default, default, default, new Color4(0.15f, 0.78f, 1, 1), default, default, default, default, default, default);
                var chain = textIn.Update(heading.Update(null, null, TextRole.H1), "Text in ", null, TextRole.None, "");
                chain = motion.Update(chain, "motion", s, TextRole.None, "");
                chain = plain.Update(paragraph.Update(chain, null, TextRole.None), "Plain text, then a", null, TextRole.None, "");
                chain = link.Update(brk.Update(chain), "link to vvvv.org", null, TextRole.None, "https://vvvv.org");
                var stylesheet = sheet.Update(null, null, null, null, null, null, null, null, null, l, null, null);
                return node.UpdateText(size: new Vector2(2.4f, 1.1f), fontFamily: "Roboto", fontSize: 0.24f, wrap: TextWrap.WordWrap,
                    textStyleSheet: stylesheet, richText: chain).Element;
            }
            Frame(Patch(300));

            foreach (var wght in new[] { 312.5f, 356.25f, 699.81f, 300.37f })
            {
                Frame(Patch(wght));
                Assert.That(_sink.Commands, Is.EqualTo(new[] { $"TEXT_STYLES 1 0 {First}/{F.VariableAxes}=axes(wght:{wght.ToString(System.Globalization.CultureInfo.InvariantCulture)})" }),
                    $"frame with wght {wght}");
            }
        }

        [Test]
        public void RichText_ChangedText_SendsTheRunsAgain()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            Frame(node.UpdateText(richText: Chain("a")).Element);

            Frame(node.UpdateText(richText: Chain("b")).Element);

            Assert.That(_sink.Commands, Is.EqualTo(new[] { "RICH_TEXT 1 Span:0:0:b:" }));
        }

        [Test]
        public void RichText_ToHtml_SendsTheTextEvenIfUnchanged_AndUnsetsSpanSlots_NeverBothInOneFrame()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            var bold = new TextStyle { Weight = 700 };
            Frame(node.UpdateText(text: "<b>x</b>", format: TextFormat.Html, richText: Chain("Hi", bold)).Element);

            Frame(node.UpdateText(text: "<b>x</b>", format: TextFormat.Html).Element);

            Assert.That(Sent("RICH_TEXT "), Is.False);
            Assert.That(_sink.OfOp("SET"), Does.Contain("SET 1 Text string(<b>x</b>)"));
            Assert.That(_sink.OfOp("TEXT_STYLES").Single(), Does.StartWith($"TEXT_STYLES 1 0 {First}/{F.Weight}=unset"));
            Assert.That(Sent("CREATE") || Sent("DESTROY"), Is.False, "same element type, no replace");
        }

        [Test]
        public void HtmlToRichText_SendsRuns_NoText()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            Frame(node.UpdateText(text: "<b>x</b>", format: TextFormat.Html).Element);

            Frame(node.UpdateText(text: "<b>x</b>", format: TextFormat.Html, richText: Chain("Hi")).Element);

            Assert.That(_sink.Commands, Is.EqualTo(new[] { "RICH_TEXT 1 Span:0:0:Hi:" }));
        }

        [Test]
        public void RichText_AfterHtml_StartsFromNothing()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            var bold = new TextStyle { Weight = 700 };
            Frame(node.UpdateText(format: TextFormat.Html, richText: Chain("Hi", bold)).Element);
            Frame(node.UpdateText(format: TextFormat.Html).Element);

            Frame(node.UpdateText(format: TextFormat.Html, richText: Chain("Hi", bold)).Element);

            Assert.That(_sink.Commands, Is.EqualTo(new[]
            {
                $"RICH_TEXT 1 Span:{First}:0:Hi:",
                $"TEXT_STYLES 1 0 {First}/{F.Weight}=i32(700)",
            }));
        }

        [Test]
        public void RichText_ToPlainText_ReplacesTheElement_WithTheText()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            Frame(node.UpdateText(text: "plain", richText: Chain("Hi")).Element);

            Frame(node.UpdateText(text: "plain").Element);

            Assert.That(Sent("RICH_TEXT "), Is.False);
            Assert.That(_sink.Commands.Any(c => c.StartsWith("CREATE ") && c.EndsWith(" Text")), Is.True);
            Assert.That(_sink.OfOp("SET"), Has.Some.Contain("Text string(plain)"));
        }

        [Test]
        public void RichText_Rescale_WritesSlotLengthsAgain_NoRuns()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            var big = new TextStyle { FontSize = 0.2f };
            var first = new SpaceMapping(Space.PixelTopLeft, new Vector2(800, 600), 1f);
            var second = new SpaceMapping(Space.PixelTopLeft, new Vector2(800, 600), 2f);
            Frame(node.UpdateText(richText: Chain("Hi", big)).Element, first);

            Frame(node.UpdateText(richText: Chain("Hi", big)).Element, second);

            Assert.That(Sent("RICH_TEXT "), Is.False);
            Assert.That(_sink.OfOp("TEXT_STYLES").Single(), Does.StartWith($"TEXT_STYLES 1 0 {First}/{F.FontSize}="));
        }
    }
}
