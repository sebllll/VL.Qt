using System;
using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Qt.Elements;
using VL.Qt.Tests.Support;
using VL.Qt.Wire;
using F = VL.Qt.Wire.Protocol.TextStyleField;

namespace VL.Qt.Tests.TextStyling
{
    /// <summary>TextStyleWriter: field-level diff of a style slot into SET_TEXT_STYLES.</summary>
    public class TextStyleWriterTests
    {
        private const uint Id = 7;
        private static readonly SpaceMapping Map = SpaceMapping.Default;

        private sealed class NoOpSink : NullCommandSink
        {
        }

        private RecordingSink _sink = null!;

        [SetUp]
        public void SetUp() => _sink = new RecordingSink();

        private bool Write(TextStyle? cur, TextStyle? last, ushort slot = 0, bool rescale = false, bool clear = false)
        {
            var w = new TextStyleWriter(_sink, Id, clear);
            var wrote = w.Slot(slot, cur, last, Map, rescale);
            w.End();
            return wrote;
        }

        private static string Line(ushort flags, params string[] entries) =>
            $"TEXT_STYLES {Id} {flags}" + string.Concat(Array.ConvertAll(entries, e => " " + e));

        [Test]
        public void FirstSendWritesSetFieldsOnly()
        {
            var style = new TextStyle { Weight = 700, Italic = true, FontFamily = "Arial" };

            Assert.That(Write(style, null), Is.True);

            Assert.That(_sink.Commands, Is.EqualTo(new[]
            {
                Line(0, $"0/{F.FontFamily}=string(Arial)", $"0/{F.Weight}=i32(700)", $"0/{F.Italic}=bool(1)"),
            }));
        }

        [Test]
        public void FirstSendOfEmptyStyleWritesNothing()
        {
            Assert.That(Write(TextStyle.Empty, null), Is.False);
            Assert.That(Write(null, null), Is.False);
            Assert.That(_sink.Count, Is.EqualTo(0));
        }

        [Test]
        public void UnchangedStyleWritesNoCommand()
        {
            var style = new TextStyle { Weight = 700, VariableAxes = Spread.Create(new FontAxis("wght", 650)) };
            var same = style with { };

            Assert.That(Write(same, style), Is.False);
            Assert.That(Write(style, style), Is.False);
            Assert.That(_sink.Count, Is.EqualTo(0));
        }

        [Test]
        public void SameAxesByContentWriteNoCommand()
        {
            var last = new TextStyle { VariableAxes = Spread.Create(new FontAxis("wght", 650)), Features = Spread.Create(new FontFeature("smcp")) };
            var cur = new TextStyle { VariableAxes = Spread.Create(new FontAxis("wght", 650)), Features = Spread.Create(new FontFeature("smcp")) };

            Assert.That(Write(cur, last), Is.False);
            Assert.That(_sink.Count, Is.EqualTo(0));
        }

        [Test]
        public void ChangedAxisValueWritesExactlyThatField()
        {
            var last = new TextStyle { Weight = 400, Italic = true, VariableAxes = Spread.Create(new FontAxis("wght", 300), new FontAxis("wdth", 90)) };
            var cur = last with { VariableAxes = Spread.Create(new FontAxis("wght", 650), new FontAxis("wdth", 90)) };

            Assert.That(Write(cur, last), Is.True);

            Assert.That(_sink.Commands, Is.EqualTo(new[] { Line(0, $"0/{F.VariableAxes}=axes(wght:650,wdth:90)") }));
        }

        [Test]
        public void ChangedFeatureWritesExactlyThatField()
        {
            var last = new TextStyle { Features = Spread.Create(new FontFeature("liga", 0)) };
            var cur = new TextStyle { Features = Spread.Create(new FontFeature("liga", 0), new FontFeature("smcp")) };

            Write(cur, last);

            Assert.That(_sink.Commands, Is.EqualTo(new[] { Line(0, $"0/{F.Features}=features(liga:0,smcp:1)") }));
        }

        [Test]
        public void FieldBecomingUnsetWritesUnset()
        {
            var last = new TextStyle { Weight = 700, Color = new Color4(1, 0, 0, 1), VariableAxes = Spread.Create(new FontAxis("wght", 650)) };
            var cur = new TextStyle { Weight = 700 };

            Write(cur, last);

            Assert.That(_sink.Commands, Is.EqualTo(new[] { Line(0, $"0/{F.Color}=unset", $"0/{F.VariableAxes}=unset") }));
        }

        [Test]
        public void StyleBecomingNullUnsetsEveryFieldOfTheLast()
        {
            Write(null, new TextStyle { Weight = 700, FontFamily = "Arial" });

            Assert.That(_sink.Commands, Is.EqualTo(new[] { Line(0, $"0/{F.FontFamily}=unset", $"0/{F.Weight}=unset") }));
        }

        [Test]
        public void SetEmptyAxesAreWrittenAsEmptyListNotUnset()
        {
            var last = new TextStyle { VariableAxes = Spread.Create(new FontAxis("wght", 650)) };
            var cur = new TextStyle { VariableAxes = Spread<FontAxis>.Empty };

            Write(cur, last);

            Assert.That(_sink.Commands, Is.EqualTo(new[] { Line(0, $"0/{F.VariableAxes}=axes()") }));
        }

        [Test]
        public void ClearFlagIsInTheHeader()
        {
            Write(new TextStyle { Weight = 700 }, null, clear: true);

            Assert.That(_sink.Commands, Is.EqualTo(new[] { Line(Protocol.TextStyleSet.Clear, $"0/{F.Weight}=i32(700)") }));
        }

        [Test]
        public void SlotNumberIsWritten()
        {
            Write(new TextStyle { Weight = 700 }, null, slot: 3);

            Assert.That(_sink.Commands, Is.EqualTo(new[] { Line(0, $"3/{F.Weight}=i32(700)") }));
        }

        [Test]
        public void SeveralSlotsShareOneCommand()
        {
            var w = new TextStyleWriter(_sink, Id);
            w.Slot(0, new TextStyle { Weight = 700 }, null, Map, false);
            w.Slot(1, new TextStyle { Italic = true }, null, Map, false);
            w.End();

            Assert.That(_sink.Commands, Is.EqualTo(new[] { Line(0, $"0/{F.Weight}=i32(700)", $"1/{F.Italic}=bool(1)") }));
            Assert.That(w.Entries, Is.EqualTo(0), "End closes the command");
        }

        [Test]
        public void LengthsAreConvertedWithTheMapping()
        {
            var style = new TextStyle { FontSize = 0.2f, LetterSpacing = 0.05f };

            Write(style, null);

            Assert.That(_sink.Commands, Is.EqualTo(new[]
            {
                Line(0, $"0/{F.FontSize}=f32({Map.ToFontPixels(0.2f):R})", $"0/{F.LetterSpacing}=f32({Map.ToQt(0.05f):R})"),
            }));
        }

        [Test]
        public void RescaleWritesLengthsAgainEvenIfUnchanged()
        {
            var style = new TextStyle { FontSize = 0.2f, Weight = 700 };

            Assert.That(Write(style with { }, style, rescale: true), Is.True);

            Assert.That(_sink.Commands, Is.EqualTo(new[] { Line(0, $"0/{F.FontSize}=f32({Map.ToFontPixels(0.2f):R})") }));
        }

        [Test]
        public void NothingChangedAllocatesNothing()
        {
            var style = new TextStyle
            {
                Weight = 700, FontSize = 0.2f, FontFamily = "Arial", Color = new Color4(1, 0, 0, 1),
                VariableAxes = Spread.Create(new FontAxis("wght", 650)), Features = Spread.Create(new FontFeature("smcp")),
            };
            var same = style with { };

            Assert.That(Allocations.Fewest(Frame(same, style)), Is.EqualTo(0));
        }

        [Test]
        public void ContentEqualSpreadsAllocateNothing()
        {
            var last = new TextStyle { VariableAxes = Spread.Create(new FontAxis("wght", 650)) };
            var cur = new TextStyle { VariableAxes = Spread.Create(new FontAxis("wght", 650)) };

            Assert.That(Allocations.Fewest(Frame(cur, last)), Is.EqualTo(0));
        }

        private static Action Frame(TextStyle cur, TextStyle last)
        {
            var sink = new NoOpSink();
            var mapping = Map;
            Action frame = () =>
            {
                var w = new TextStyleWriter(sink, Id);
                w.Slot(0, cur, last, mapping, false);
                w.End();
            };
            frame();
            return frame;
        }
    }
}
