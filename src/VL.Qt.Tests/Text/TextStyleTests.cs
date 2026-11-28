using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Qt.Elements;

namespace VL.Qt.Tests.TextStyling
{
    /// <summary>TextStyle.Merge (whole-field cascade) and FontTag.TryPack.</summary>
    public class TextStyleTests
    {
        private static Spread<FontAxis> Axes(params (string, float)[] axes)
        {
            var b = new SpreadBuilder<FontAxis>();
            foreach (var (tag, value) in axes)
                b.Add(new FontAxis(tag, value));
            return b.ToSpread();
        }

        [Test]
        public void EmptyHasNoField()
        {
            Assert.That(TextStyle.Empty.IsEmpty, Is.True);
            Assert.That(new TextStyle { Italic = false }.IsEmpty, Is.False);
        }

        [Test]
        public void EmptyIsIdentity()
        {
            var s = new TextStyle { Weight = 700, FontFamily = "Arial" };
            Assert.That(TextStyle.Empty.Merge(s), Is.SameAs(s));
            Assert.That(s.Merge(TextStyle.Empty), Is.SameAs(s));
            Assert.That(s.Merge(null), Is.SameAs(s));
            Assert.That(s.Merge(s), Is.SameAs(s));
            Assert.That(TextStyle.Empty.Merge(TextStyle.Empty), Is.SameAs(TextStyle.Empty));
        }

        [Test]
        public void SetFieldsOfOverWin()
        {
            var under = new TextStyle { Weight = 400, FontFamily = "Arial", Italic = false };
            var over = new TextStyle { Weight = 700, FontSize = 0.5f };

            var m = under.Merge(over);

            Assert.That(m.Weight.Value, Is.EqualTo(700));
            Assert.That(m.FontSize.Value, Is.EqualTo(0.5f));
        }

        [Test]
        public void UnsetFieldsInherit()
        {
            var under = new TextStyle { Weight = 400, FontFamily = "Arial", Color = new Color4(1, 0, 0, 1) };
            var over = new TextStyle { Weight = 700 };

            var m = under.Merge(over);

            Assert.That(m.FontFamily.Value, Is.EqualTo("Arial"));
            Assert.That(m.Color.Value, Is.EqualTo(new Color4(1, 0, 0, 1)));
            Assert.That(m.FontSize.HasValue, Is.False);
            Assert.That(m.Italic.HasValue, Is.False);
        }

        [Test]
        public void ExplicitFalseOverridesTrue()
        {
            var m = new TextStyle { Italic = true, Underline = true }.Merge(new TextStyle { Italic = false });

            Assert.That(m.Italic.Value, Is.False);
            Assert.That(m.Underline.Value, Is.True);
        }

        [Test]
        public void AxesAreReplacedAsAWholeNotPerTag()
        {
            var under = new TextStyle { VariableAxes = Axes(("wght", 300), ("wdth", 80)) };
            var over = new TextStyle { VariableAxes = Axes(("wght", 800)) };

            var m = under.Merge(over);

            Assert.That(m.VariableAxes.Value, Is.EqualTo(Axes(("wght", 800))));
        }

        [Test]
        public void SetEmptyAxesReplaceAndDoNotInherit()
        {
            var under = new TextStyle { VariableAxes = Axes(("wght", 300)) };
            var over = new TextStyle { VariableAxes = Spread<FontAxis>.Empty };

            var m = under.Merge(over);

            Assert.That(m.VariableAxes.HasValue, Is.True);
            Assert.That(m.VariableAxes.Value.Count, Is.EqualTo(0));
        }

        [Test]
        public void FeaturesAreReplacedAsAWhole()
        {
            var under = new TextStyle { Features = Spread.Create(new FontFeature("liga", 0), new FontFeature("smcp")) };
            var over = new TextStyle { Features = Spread.Create(new FontFeature("tnum")) };

            Assert.That(under.Merge(over).Features.Value, Is.EqualTo(over.Features.Value));
        }

        [Test]
        public void UnsetAxesAndFeaturesInherit()
        {
            var under = new TextStyle { VariableAxes = Axes(("wght", 300)), Features = Spread.Create(new FontFeature("smcp")) };

            var m = under.Merge(new TextStyle { Weight = 700 });

            Assert.That(m.VariableAxes.Value, Is.EqualTo(under.VariableAxes.Value));
            Assert.That(m.Features.Value, Is.EqualTo(under.Features.Value));
        }

        [Test]
        public void MergeDoesNotChangeItsInputs()
        {
            var under = new TextStyle { Weight = 400 };
            var over = new TextStyle { Weight = 700 };

            under.Merge(over);

            Assert.That(under.Weight.Value, Is.EqualTo(400));
            Assert.That(over.Weight.Value, Is.EqualTo(700));
        }

        [TestCase("wght", 0x77676874u)]
        [TestCase("liga", 0x6C696761u)]
        [TestCase("ss01", 0x73733031u)]
        [TestCase("    ", 0x20202020u)]
        [TestCase("~~~~", 0x7E7E7E7Eu)]
        public void ValidTagPacksBigEndian(string tag, uint expected)
        {
            Assert.That(FontTag.TryPack(tag, out var packed), Is.True);
            Assert.That(packed, Is.EqualTo(expected));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("wgh")]
        [TestCase("wghtt")]
        [TestCase("wg\nt")]
        [TestCase("wg\u007Ft")]
        [TestCase("wghä")]
        public void InvalidTagIsRejected(string? tag)
        {
            Assert.That(FontTag.TryPack(tag, out _), Is.False);
        }

        [Test]
        public void AxisAndFeatureExposeTheTag()
        {
            Assert.That(new FontAxis("wght", 1).TryGetTag(out var a), Is.True);
            Assert.That(a, Is.EqualTo(0x77676874u));
            Assert.That(new FontAxis("w", 1).TryGetTag(out _), Is.False);
            Assert.That(new FontFeature("smcp").TryGetTag(out _), Is.True);
            Assert.That(new FontFeature("smcp").Value, Is.EqualTo(1));
            Assert.That(new FontFeature("smcp", -3).WireValue, Is.EqualTo(0u));
            Assert.That(new FontFeature("salt", 2).WireValue, Is.EqualTo(2u));
        }
    }
}
