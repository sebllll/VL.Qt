using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Lib.Collections;
using VL.Qt.Elements;
using VL.Qt.Nodes;
using VL.Qt.Tests.Support;

namespace VL.Qt.Tests.Nodes.TextStyling
{
    /// <summary>TextStyle, FontAxis and FontFeature nodes and the Style pin of Text.</summary>
    public class TextStyleNodeTests
    {
        private static TextStyle Update(TextStyleNode node, Optional<float> fontSize = default, Optional<int> weight = default,
            Optional<Spread<FontAxis>> axes = default, Optional<Spread<FontFeature>> features = default)
            => node.Update(default, fontSize, weight, default, default, default, default, default, default, axes, features);

        [Test]
        public void TextStyle_NothingConnected_IsEmpty()
        {
            using var node = new TextStyleNode(null!);
            Assert.That(Update(node).IsEmpty, Is.True);
        }

        [Test]
        public void TextStyle_UnsetPinsStayUnset_SetPinsArrive()
        {
            using var node = new TextStyleNode(null!);
            var s = Update(node, weight: 650, axes: Spread.Create(new FontAxis("wdth", 87)));
            Assert.That(s.Weight, Is.EqualTo(new Optional<int>(650)));
            Assert.That(s.FontSize.HasValue, Is.False);
            Assert.That(s.VariableAxes.Value, Is.EqualTo(Spread.Create(new FontAxis("wdth", 87))));
            Assert.That(s.Features.HasValue, Is.False);
        }

        [Test]
        public void TextStyle_SameInputs_SameInstance_ChangedInput_NewInstance()
        {
            using var node = new TextStyleNode(null!);
            var axes = Spread.Create(new FontAxis("wght", 500));
            var a = Update(node, fontSize: 0.2f, axes: axes);
            Assert.That(Update(node, fontSize: 0.2f, axes: axes), Is.SameAs(a));
            // Equal content in a new spread does not rebuild the style either.
            Assert.That(Update(node, fontSize: 0.2f, axes: Spread.Create(new FontAxis("wght", 500))), Is.SameAs(a));
            Assert.That(Update(node, fontSize: 0.2f, axes: Spread.Create(new FontAxis("wght", 501))), Is.Not.SameAs(a));
        }

        [Test]
        public void TextStyle_UnsetAfterSet_BecomesUnset()
        {
            using var node = new TextStyleNode(null!);
            Update(node, weight: 700);
            Assert.That(Update(node).Weight.HasValue, Is.False);
        }

        [Test]
        public void FontAxis_And_FontFeature_Values_AndCaching()
        {
            using var axis = new FontAxisNode(null!);
            using var feature = new FontFeatureNode(null!);
            var a = axis.Update("wght", 650);
            Assert.That(a, Is.EqualTo(new FontAxis("wght", 650)));
            Assert.That(axis.Update("wght", 700).Value, Is.EqualTo(700));
            var f = feature.Update("smcp", 1);
            Assert.That(f, Is.EqualTo(new FontFeature("smcp", 1)));
            Assert.That(new FontFeature("liga").Value, Is.EqualTo(1));
        }

        [Test]
        public void Text_StylePin_FeedsTheElement_NullByDefault()
        {
            using var text = new TextNode(new RecordingMessages().Errors);
            Assert.That(((Text)text.UpdateText().Element).TextStyle, Is.Null);
            var style = new TextStyle { Weight = 650 };
            Assert.That(((Text)text.UpdateText(style: style).Element).TextStyle, Is.SameAs(style));
        }
    }
}
