using System;
using NUnit.Framework;
using VL.Lib.Collections;
using VL.Qt.Elements;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;
using F = VL.Qt.Wire.Protocol.TextStyleField;

namespace VL.Qt.Tests.TextStyling
{
    /// <summary>RichText: the immutable run chain, its equality, the slot assignment of span styles and RichTextWriter.</summary>
    public class RichTextTests
    {
        private const uint Id = 9;
        private static readonly SpaceMapping Map = SpaceMapping.Default;
        private const ushort First = Protocol.TextStyleFirstSpanSlot;

        private static TextStyle Wght(float value) => new() { VariableAxes = Spread.Create(new FontAxis("wght", value)) };

        private RecordingSink _sink = null!;

        [SetUp]
        public void SetUp() => _sink = new RecordingSink();

        // One apply as task 4 writes it: runs first, then the style table with the span slots.
        private void Write(RichText? last, RichText cur, bool rescale = false)
        {
            RichTextWriter.Runs(_sink, Id, last, cur);
            var styles = new TextStyleWriter(_sink, Id);
            RichTextWriter.Slots(ref styles, last, cur, Map, rescale);
            styles.End();
        }

        [Test]
        public void ChainKeepsRunsInOrder()
        {
            var style = new TextStyle { Weight = 700 };
            var text = RichText.Empty.AddParagraph(style, TextRole.H1).AddSpan("a", null, TextRole.None, null).AddLineBreak()
                .AddSpan("b", style, TextRole.Link, "u");

            Assert.That(text.Count, Is.EqualTo(4));
            var runs = text.Runs.ToArray();
            Assert.That(Array.ConvertAll(runs, r => r.Kind), Is.EqualTo(new[]
                { RichTextRunKind.Paragraph, RichTextRunKind.Span, RichTextRunKind.LineBreak, RichTextRunKind.Span }));
            Assert.That(runs[3].Link, Is.EqualTo("u"));
            Assert.That(runs[1].Link, Is.Empty, "null link = empty");
            Assert.That(text.ToString(), Is.EqualTo("a\nb"), "a paragraph at the start adds no new line");
        }

        [Test]
        public void EqualityIsStructuralWithStylesByIdentity()
        {
            var style = new TextStyle { Weight = 700 };
            RichText Build(TextStyle s) => RichText.Empty.AddSpan("a", s, TextRole.None, "").AddSpan("b", null, TextRole.Strong, "x");

            Assert.That(Build(style), Is.EqualTo(Build(style)), "rebuilt from the same inputs");
            Assert.That(Build(style).GetHashCode(), Is.EqualTo(Build(style).GetHashCode()));
            Assert.That(Build(style), Is.Not.EqualTo(Build(new TextStyle { Weight = 700 })), "an equal but new style is another style");
            Assert.That(Build(style), Is.Not.EqualTo(Build(style).AddLineBreak()));
            Assert.That(RichText.Empty.AddSpan("a", null, TextRole.None, ""), Is.Not.EqualTo(RichText.Empty.AddSpan("b", null, TextRole.None, "")));
            Assert.That(RichText.Empty.AddSpan("a", null, TextRole.None, ""), Is.Not.EqualTo(RichText.Empty.AddSpan("a", null, TextRole.Code, "")));
            Assert.That(RichText.Empty.AddSpan("a", null, TextRole.None, "u"), Is.Not.EqualTo(RichText.Empty.AddSpan("a", null, TextRole.None, "v")));
        }

        [Test]
        public void EqualityOfAnUnchangedChainDoesNotAllocate()
        {
            var style = new TextStyle { Weight = 700 };
            var a = RichText.Empty;
            var b = RichText.Empty;
            for (var i = 0; i < 100; i++)
            {
                a = a.AddSpan("word", style, TextRole.None, "");
                b = b.AddSpan("word", style, TextRole.None, "");
            }
            Assert.That(a.Equals(b), Is.True); // warm up
            var before = GC.GetAllocatedBytesForCurrentThread();
            var equal = a.Equals(b) && a.Equals(a);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
            Assert.That(equal, Is.True);
        }

        [Test]
        public void SlotsAreAssignedPerStyleInstanceInOrderOfFirstUse()
        {
            var a = new TextStyle { Weight = 700 };
            var b = new TextStyle { Weight = 700 }; // equal to a, but another instance
            var text = RichText.Empty.AddSpan("1", a, TextRole.None, "").AddSpan("2", null, TextRole.None, "").AddSpan("3", b, TextRole.None, "")
                .AddSpan("4", a, TextRole.None, "").AddParagraph(TextStyle.Empty, TextRole.None).AddLineBreak();

            Assert.That(text.RunSlots.ToArray(), Is.EqualTo(new ushort[] { First, 0, First + 1, First, 0, 0 }), "empty style = no slot");
            Assert.That(text.SlotStyles.ToArray(), Is.EqualTo(new[] { a, b }));
        }

        [Test]
        public void ManyStylesGetOneSlotEach()
        {
            var text = RichText.Empty;
            var styles = new TextStyle[40];
            for (var i = 0; i < styles.Length; i++)
            {
                styles[i] = new TextStyle { Weight = 100 + i };
                text = text.AddSpan("x", styles[i], TextRole.None, "").AddSpan("y", styles[i / 2], TextRole.None, "");
            }
            var slots = text.RunSlots;
            for (var i = 0; i < styles.Length; i++)
            {
                Assert.That(slots[2 * i], Is.EqualTo(First + i));
                Assert.That(slots[2 * i + 1], Is.EqualTo(First + i / 2));
            }
        }

        [Test]
        public void FirstSendWritesRunsAndSlots()
        {
            var bold = new TextStyle { Weight = 700 };
            var text = RichText.Empty.AddSpan("Hi ", null, TextRole.None, "").AddSpan("there", bold, TextRole.Link, "u");

            Write(null, text);

            Assert.That(_sink.Commands, Is.EqualTo(new[]
            {
                $"RICH_TEXT {Id} Span:0:0:Hi : Span:{First}:{(int)TextRole.Link}:there:u",
                $"TEXT_STYLES {Id} 0 {First}/{F.Weight}=i32(700)",
            }));
        }

        [Test]
        public void UnchangedChainSendsNothing()
        {
            var bold = new TextStyle { Weight = 700 };
            RichText Build() => RichText.Empty.AddSpan("Hi ", null, TextRole.None, "").AddSpan("there", bold, TextRole.None, "");
            var last = Build();
            Write(null, last);
            _sink.Clear();

            Write(last, last);
            Write(last, Build());

            Assert.That(_sink.Count, Is.EqualTo(0));
        }

        [Test]
        public void AnimatingOneSpanSendsOneFieldOfOneSlotAndNoRuns()
        {
            var fixedStyle = new TextStyle { Weight = 700 };
            RichText Build(TextStyle animated) => RichText.Empty
                .AddSpan("a", fixedStyle, TextRole.None, "").AddSpan("b", animated, TextRole.None, "").AddSpan("c", fixedStyle, TextRole.None, "");
            var last = Build(Wght(400));
            Write(null, last);
            _sink.Clear();

            var next = Build(Wght(450));
            Write(last, next);

            Assert.That(_sink.Commands, Is.EqualTo(new[] { $"TEXT_STYLES {Id} 0 {First + 1}/{F.VariableAxes}=axes(wght:450)" }));
        }

        [Test]
        public void ChangedTextSendsRunsButNoStyles()
        {
            var bold = new TextStyle { Weight = 700 };
            var last = RichText.Empty.AddSpan("a", bold, TextRole.None, "");
            Write(null, last);
            _sink.Clear();

            Write(last, RichText.Empty.AddSpan("b", bold, TextRole.None, ""));

            Assert.That(_sink.Commands, Is.EqualTo(new[] { $"RICH_TEXT {Id} Span:{First}:0:b:" }));
        }

        [Test]
        public void EqualStyleInANewInstanceSendsNothing()
        {
            var last = RichText.Empty.AddSpan("a", new TextStyle { Weight = 700 }, TextRole.None, "");
            Write(null, last);
            _sink.Clear();

            Write(last, RichText.Empty.AddSpan("a", new TextStyle { Weight = 700 }, TextRole.None, ""));

            Assert.That(_sink.Count, Is.EqualTo(0), "same slot numbers and same field values");
        }

        [Test]
        public void SlotNoLongerUsedIsUnset()
        {
            var a = new TextStyle { Weight = 700 };
            var b = new TextStyle { Italic = true };
            var last = RichText.Empty.AddSpan("a", a, TextRole.None, "").AddSpan("b", b, TextRole.None, "");
            Write(null, last);
            _sink.Clear();

            Write(last, RichText.Empty.AddSpan("a", a, TextRole.None, ""));

            Assert.That(_sink.Commands, Is.EqualTo(new[]
            {
                $"RICH_TEXT {Id} Span:{First}:0:a:",
                $"TEXT_STYLES {Id} 0 {First + 1}/{F.Italic}=unset",
            }));
        }

        [Test]
        public void SplittingASharedStyleRenumbersAndSendsRuns()
        {
            var shared = new TextStyle { Weight = 700 };
            var last = RichText.Empty.AddSpan("a", shared, TextRole.None, "").AddSpan("b", shared, TextRole.None, "");
            Write(null, last);
            _sink.Clear();

            var other = new TextStyle { Weight = 300 };
            Write(last, RichText.Empty.AddSpan("a", shared, TextRole.None, "").AddSpan("b", other, TextRole.None, ""));

            Assert.That(_sink.Commands, Is.EqualTo(new[]
            {
                $"RICH_TEXT {Id} Span:{First}:0:a: Span:{First + 1}:0:b:",
                $"TEXT_STYLES {Id} 0 {First + 1}/{F.Weight}=i32(300)",
            }));
        }

        [Test]
        public void RescaleSendsTheLengthsOfEverySlot()
        {
            var sized = new TextStyle { FontSize = 0.2f, Weight = 700 };
            var text = RichText.Empty.AddSpan("a", sized, TextRole.None, "");
            Write(null, text);
            _sink.Clear();

            Write(text, text, rescale: true);

            Assert.That(_sink.OfOp("RICH_TEXT"), Is.Empty);
            Assert.That(_sink.Commands, Has.Exactly(1).StartsWith($"TEXT_STYLES {Id} 0 {First}/{F.FontSize}=f32("));
        }

        [Test]
        public void NoChainUnsetsTheSpanSlots()
        {
            var last = RichText.Empty.AddSpan("a", new TextStyle { Weight = 700 }, TextRole.None, "");
            Write(null, last);
            _sink.Clear();

            var styles = new TextStyleWriter(_sink, Id);
            RichTextWriter.Slots(ref styles, last, null, Map, false);
            styles.End();

            Assert.That(_sink.Commands, Is.EqualTo(new[] { $"TEXT_STYLES {Id} 0 {First}/{F.Weight}=unset" }));
        }
    }
}
