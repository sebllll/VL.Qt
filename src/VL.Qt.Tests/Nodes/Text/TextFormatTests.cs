using System;
using System.Collections.Immutable;
using System.Linq;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;

namespace VL.Qt.Tests.Nodes.TextFormatting
{
    /// <summary>The Format pin of Text: plain text is the TEXT element, Html the RICH_TEXT element; a change replaces the element.</summary>
    public class TextFormatTests
    {
        private RecordingSink _sink = null!;
        private Reconciler _rec = null!;

        [SetUp]
        public void SetUp()
        {
            _sink = new RecordingSink();
            _rec = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        private void Frame(Element root)
        {
            _sink.Clear();
            _rec.Update(root, SpaceMapping.Default);
        }

        private string[] Structural => _sink.Commands.Where(c => !c.StartsWith("SET ", StringComparison.Ordinal) && !c.StartsWith("TEXT_STYLES ", StringComparison.Ordinal) && !c.StartsWith("BIND ", StringComparison.Ordinal)).ToArray();

        [Test]
        public void Format_PlainTextByDefault_ElementIsText()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            var text = (Text)node.UpdateText().Element;
            Assert.That(text.Type, Is.EqualTo(ElementType.Text));
            Assert.That(text.Format, Is.EqualTo(TextFormat.PlainText));
        }

        [Test]
        public void Format_Html_ElementIsRichText()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            var text = (Text)node.UpdateText(text: "<b>a</b>", format: TextFormat.Html).Element;
            Assert.That(text.Type, Is.EqualTo(ElementType.RichText));
            Assert.That(text.Format, Is.EqualTo(TextFormat.Html));
            Assert.That(text.Content, Is.EqualTo("<b>a</b>"));
        }

        [Test]
        public void Format_Html_CreatesRichText_SendsFormatBeforeText()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            Frame(node.UpdateText(text: "<i>x</i>", format: TextFormat.Html).Element);

            Assert.That(Structural, Is.EqualTo(new[] { "CREATE 1 RichText", "REPARENT 1 0 0" }));
            var sets = _sink.OfOp("SET").ToList();
            var format = sets.FindIndex(c => c == "SET 1 TextFormat i32(1)");
            var content = sets.FindIndex(c => c == "SET 1 Text string(<i>x</i>)");
            Assert.That(format, Is.GreaterThanOrEqualTo(0), string.Join("\n", sets));
            Assert.That(content, Is.GreaterThan(format));
        }

        [Test]
        public void Format_PlainText_SendsNoFormat()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            Frame(node.UpdateText(text: "x").Element);
            Assert.That(_sink.Commands.Any(c => c.Contains("TextFormat")), Is.False);
        }

        [Test]
        public void Format_Switch_ReplacesTheElement_WithAllValuesAndTheStyleAgain()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            var style = new TextStyle { Weight = 700 };
            Frame(node.UpdateText(text: "a", fontSize: 0.2f, style: style).Element);
            Assert.That(Structural, Is.EqualTo(new[] { "CREATE 1 Text", "REPARENT 1 0 0" }));
            Assert.That(_sink.OfOp("TEXT_STYLES").Count(), Is.EqualTo(1));

            // Same inputs, other format: the element is destroyed and created as RichText; nothing is assumed about the old one.
            Frame(node.UpdateText(text: "a", fontSize: 0.2f, style: style, format: TextFormat.Html).Element);
            Assert.That(Structural, Is.EqualTo(new[] { "DESTROY 1", "CREATE 1 RichText", "REPARENT 1 0 0" }));
            Assert.That(_sink.Commands, Does.Contain("SET 1 TextFormat i32(1)"));
            Assert.That(_sink.Commands.Any(c => c.StartsWith("SET 1 FontSize", StringComparison.Ordinal)), Is.True, "font size is sent for the new element");
            // The style table of the new element is empty: slot 0 is written in full, as on the first frame.
            var styles = _sink.OfOp("TEXT_STYLES").ToList();
            Assert.That(styles, Has.Count.EqualTo(1));
            Assert.That(styles[0], Does.Contain("0/").And.Contain("700"));

            // And back.
            Frame(node.UpdateText(text: "a", fontSize: 0.2f, style: style, format: TextFormat.PlainText).Element);
            Assert.That(Structural, Is.EqualTo(new[] { "DESTROY 1", "CREATE 1 Text", "REPARENT 1 0 0" }));
            Assert.That(_sink.OfOp("TEXT_STYLES").Count(), Is.EqualTo(1));
            Assert.That(_sink.Commands.Any(c => c.Contains("TextFormat")), Is.False);
        }

        [Test]
        public void Format_Unchanged_NoCommands()
        {
            using var node = new TextNode(new RecordingMessages().Errors);
            Frame(node.UpdateText(text: "a", format: TextFormat.Html).Element);
            Frame(node.UpdateText(text: "a", format: TextFormat.Html).Element);
            Assert.That(_sink.Commands, Is.Empty);
        }
    }
}
