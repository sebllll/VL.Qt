using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Lib.Collections;
using VL.Qt.Elements;
using VL.Qt.Styles;

namespace VL.Qt.Tests.Styles
{
    /// <summary>The text part of a style: one TextStyle per state, merged field by field (S1), state fallback to Normal.</summary>
    public class TextStatesTests
    {
        private static readonly Color4 red = new(1, 0, 0, 1);
        private static readonly Color4 green = new(0, 1, 0, 1);

        private static StateValues<TextStyle> Of(StyleStates states, TextStyle t) => default(StateValues<TextStyle>).With(states, t);

        [Test]
        public void Merge_PerState_MergesFieldByField()
        {
            var under = Of(StyleStates.Normal, new TextStyle { FontSize = 13, Weight = 400, Color = red })
                .With(StyleStates.Hovered, new TextStyle { Weight = 500 });
            var over = Of(StyleStates.Normal, new TextStyle { Weight = 700 })
                .With(StyleStates.Hovered, new TextStyle { Color = green });

            var m = TextStates.Merge(under, over);

            Assert.That(m.Normal.Value.Weight.Value, Is.EqualTo(700));
            Assert.That(m.Normal.Value.FontSize.Value, Is.EqualTo(13f));
            Assert.That(m.Normal.Value.Color.Value, Is.EqualTo(red));
            Assert.That(m.Hovered.Value.Weight.Value, Is.EqualTo(500));
            Assert.That(m.Hovered.Value.Color.Value, Is.EqualTo(green));
            Assert.That(m.Pressed.HasValue, Is.False);
        }

        [Test]
        public void Merge_StateSetOnOneSideOnly_IsKept()
        {
            var under = Of(StyleStates.Normal, new TextStyle { FontSize = 13 });
            var over = Of(StyleStates.Disabled, new TextStyle { Color = green });

            var m = TextStates.Merge(under, over);

            Assert.That(m.Normal.Value, Is.SameAs(under.Normal.Value));
            Assert.That(m.Disabled.Value, Is.SameAs(over.Disabled.Value));
        }

        [Test]
        public void Merge_UnsetFieldsOfOver_AreInherited()
        {
            var axes = Spread.Create(new FontAxis("wght", 650));
            var under = Of(StyleStates.All, new TextStyle { VariableAxes = axes, Italic = true });
            var over = Of(StyleStates.All, new TextStyle { Weight = 300 });

            var m = TextStates.Merge(under, over);

            for (var s = StyleState.Normal; s <= StyleState.Checked; s++)
            {
                Assert.That(m[s].Value.VariableAxes.Value, Is.SameAs(axes), s.ToString());
                Assert.That(m[s].Value.Italic.Value, Is.True, s.ToString());
                Assert.That(m[s].Value.Weight.Value, Is.EqualTo(300), s.ToString());
            }
        }

        [Test]
        public void Merge_OverAddsNothing_ReturnsEqualUnder()
        {
            var under = Of(StyleStates.All, new TextStyle { FontSize = 13 });
            Assert.That(TextStates.Merge(under, default), Is.EqualTo(under));
            Assert.That(TextStates.Merge(under, Of(StyleStates.Hovered, TextStyle.Empty)).Hovered.Value, Is.SameAs(under.Hovered.Value));
        }

        [Test]
        public void StyleMerge_TextPart_UsesFieldWiseMerge()
        {
            var under = new Style { Text = Of(StyleStates.Normal, new TextStyle { FontSize = 13, Weight = 400 }) };
            var over = new Style { Text = Of(StyleStates.Normal, new TextStyle { Weight = 700 }) };

            var m = StyleMerge.Merge(under, over);

            Assert.That(m.Text.Normal.Value.FontSize.Value, Is.EqualTo(13f));
            Assert.That(m.Text.Normal.Value.Weight.Value, Is.EqualTo(700));
            Assert.That(StyleMerge.Merge(under, under with { }), Is.SameAs(under));
            // over adds nothing: under comes back unchanged.
            Assert.That(StyleMerge.Merge(m, over), Is.SameAs(m));
        }

        [Test]
        public void Resolve_UnsetFieldOfState_FallsBackToNormal()
        {
            var v = Of(StyleStates.Normal, new TextStyle { FontSize = 13, Color = red })
                .With(StyleStates.Hovered, new TextStyle { Color = green });

            var hovered = TextStates.Resolve(v, StyleState.Hovered);
            Assert.That(hovered.Color.Value, Is.EqualTo(green));
            Assert.That(hovered.FontSize.Value, Is.EqualTo(13f));

            // A state that is not set at all reads Normal.
            Assert.That(TextStates.Resolve(v, StyleState.Pressed), Is.SameAs(v.Normal.Value));
            // No Normal: empty style, never null.
            Assert.That(TextStates.Resolve(default, StyleState.Checked).IsEmpty, Is.True);
        }

        [Test]
        public void Getters_ResolveBaseUnderInput_PerStateAndField()
        {
            var style = TextNodes.SetColor(null, green, StyleStates.Hovered);
            Assert.That(TextNodes.Color(style, StyleState.Hovered), Is.EqualTo(green));
            // Not set at Normal: the base style counts.
            Assert.That(TextNodes.Color(style, StyleState.Normal), Is.EqualTo(BaseStyle.Default.Text.Normal.Value.Color.Value));
            // Hovered field not set in input or base: falls back to the Normal size of the base.
            Assert.That(TextNodes.FontSize(style, StyleState.Hovered), Is.EqualTo(13f));
            Assert.That(TextNodes.FontWeight(style, StyleState.Disabled), Is.EqualTo(400));
        }

        [Test]
        public void Setters_RouteIntoTheTextStyleOfEachState()
        {
            var s = TextNodes.SetFontSize(null, 20f, StyleStates.Normal | StyleStates.Pressed);
            s = TextNodes.SetFontWeight(s, 700, StyleStates.Normal);

            Assert.That(s.Text.Normal.Value.FontSize.Value, Is.EqualTo(20f));
            Assert.That(s.Text.Normal.Value.Weight.Value, Is.EqualTo(700));
            Assert.That(s.Text.Pressed.Value.FontSize.Value, Is.EqualTo(20f));
            Assert.That(s.Text.Pressed.Value.Weight.HasValue, Is.False);
            Assert.That(s.Text.Hovered.HasValue, Is.False);
        }

        [Test]
        public void ToString_ListsTheFieldsWithTheirStates()
        {
            var s = new Style { Text = Of(StyleStates.Normal | StyleStates.Hovered, new TextStyle { Weight = 700 }).With(StyleStates.Normal, new TextStyle { Weight = 700, Italic = true }) };
            Assert.That(s.ToString(), Is.EqualTo("Text.Weight[Normal,Hovered], Text.Italic[Normal]"));
        }
    }
}
