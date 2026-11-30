using System.Linq;
using NUnit.Framework;
using VL.Lib.Collections;
using VL.Qt.Elements;
using VL.Qt.Reconciliation;
using VL.Qt.Tests.Support;
using F = VL.Qt.Wire.Protocol.TextStyleField;

namespace VL.Qt.Tests.TextStyling
{
    /// <summary>The Style pin of Text reaches QtNative as slot 0 of SET_TEXT_STYLES, after the pin SETs and only on change.</summary>
    public class TextStyleReconcilerTests
    {
        private RecordingSink _sink = null!;
        private Reconciler _rec = null!;

        [SetUp]
        public void SetUp()
        {
            _sink = new RecordingSink();
            _rec = new Reconciler(_sink, new IdAllocator(), new OccurrenceRegistry(), new InteractionRegistry());
        }

        private void Frame(Element? root)
        {
            _sink.Clear();
            _rec.Update(root, SpaceMapping.Default);
        }

        private static Text TextWith(TextStyle? style, string content = "Hello") => new() { Content = content, TextStyle = style };

        [Test]
        public void CreatedTextWithStyleSendsSlotZeroAfterThePins()
        {
            Frame(TextWith(new TextStyle { Weight = 700 }));

            var lines = _sink.Commands;
            var styles = lines.FindIndex(l => l.StartsWith("TEXT_STYLES"));
            Assert.That(lines[styles], Is.EqualTo($"TEXT_STYLES 1 0 0/{F.Weight}=i32(700)"));
            Assert.That(lines.Count(l => l.StartsWith("TEXT_STYLES")), Is.EqualTo(1));
            Assert.That(lines.FindLastIndex(l => l.StartsWith("SET 1 ")), Is.LessThan(styles), "the pin SETs come first");
        }

        [Test]
        public void TextWithoutStyleSendsNoStyleCommand()
        {
            Frame(TextWith(null));

            Assert.That(_sink.OfOp("TEXT_STYLES"), Is.Empty);
        }

        [Test]
        public void UnchangedStyleSendsNothing()
        {
            Frame(TextWith(new TextStyle { Weight = 700 }));

            Frame(TextWith(new TextStyle { Weight = 700 }));

            Assert.That(_sink.Commands, Is.Empty);
        }

        [Test]
        public void ChangedAxisSendsSlotZeroWithThatFieldOnly()
        {
            Frame(TextWith(new TextStyle { Weight = 700, VariableAxes = Spread.Create(new FontAxis("wght", 300)) }));

            Frame(TextWith(new TextStyle { Weight = 700, VariableAxes = Spread.Create(new FontAxis("wght", 650)) }));

            Assert.That(_sink.Commands, Is.EqualTo(new[] { $"TEXT_STYLES 1 0 0/{F.VariableAxes}=axes(wght:650)" }));
        }

        [Test]
        public void ChangedContentAndStyleSendsPinThenStyle()
        {
            Frame(TextWith(new TextStyle { Weight = 700 }));

            Frame(TextWith(new TextStyle { Weight = 800 }, "World"));

            Assert.That(_sink.Commands, Has.Count.EqualTo(2));
            Assert.That(_sink.Commands[0], Does.StartWith("SET 1 Text "));
            Assert.That(_sink.Commands[1], Is.EqualTo($"TEXT_STYLES 1 0 0/{F.Weight}=i32(800)"));
        }

        [Test]
        public void RemovingTheStyleSendsUnset()
        {
            Frame(TextWith(new TextStyle { Weight = 700, Italic = true }));

            Frame(TextWith(null));

            Assert.That(_sink.Commands, Is.EqualTo(new[] { $"TEXT_STYLES 1 0 0/{F.Weight}=unset 0/{F.Italic}=unset" }));
        }

        [Test]
        public void ChangingOnlyAPinDoesNotTouchTheStyle()
        {
            var style = new TextStyle { Weight = 700 };
            Frame(TextWith(style));

            Frame(TextWith(style, "World"));

            Assert.That(_sink.OfOp("TEXT_STYLES"), Is.Empty);
        }
    }
}
