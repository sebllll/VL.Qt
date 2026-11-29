using NUnit.Framework;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Lib.Collections;
using VL.Qt.Elements;
using VL.Qt.Nodes;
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
            var style = SetText(null, new TextStyle { Color = green }, StyleStates.Hovered);
            Assert.That(TextNodes.Color(style, StyleState.Hovered), Is.EqualTo(green));
            // Not set at Normal: the base style counts.
            Assert.That(TextNodes.Color(style, StyleState.Normal), Is.EqualTo(BaseStyle.Default.Text.Normal.Value.Color.Value));
            // Hovered field not set in input or base: falls back to the Normal size of the base.
            Assert.That(TextNodes.FontSize(style, StyleState.Hovered), Is.EqualTo(13f));
            Assert.That(TextNodes.Weight(style, StyleState.Disabled), Is.EqualTo(400));
        }

        [Test]
        public void SetText_RoutesIntoTheTextStyleOfEachState()
        {
            var s = SetText(null, new TextStyle { FontSize = 20f }, StyleStates.Normal | StyleStates.Pressed);
            s = SetText(s, new TextStyle { Weight = 700 }, StyleStates.Normal);

            Assert.That(s.Text.Normal.Value.FontSize.Value, Is.EqualTo(20f));
            Assert.That(s.Text.Normal.Value.Weight.Value, Is.EqualTo(700));
            Assert.That(s.Text.Pressed.Value.FontSize.Value, Is.EqualTo(20f));
            Assert.That(s.Text.Pressed.Value.Weight.HasValue, Is.False);
            Assert.That(s.Text.Hovered.HasValue, Is.False);
        }

        [Test]
        public void SetText_ReachesEveryFieldOfTheTextStyle()
        {
            var axes = Spread.Create(new FontAxis("wght", 650));
            var features = Spread.Create(new FontFeature("liga", 0));
            var all = new TextStyle
            {
                FontFamily = "Inter", FontSize = 18f, Weight = 600, Italic = true, Color = red, LineHeight = 1.2f,
                LetterSpacing = 1.5f, Underline = true, Strikeout = true, VariableAxes = axes, Features = features,
            };

            var s = SetText(null, all, StyleStates.Hovered);

            // Unit-free: the stored style is the one that was set, so widgets see DIP as given.
            Assert.That(s.Text.Hovered.Value, Is.EqualTo(all));
            Assert.That(s.Text.Normal.HasValue, Is.False);
        }

        [Test]
        public void SetText_LaysTheStyleOverWhatTheInputHasPerField()
        {
            var under = SetText(null, new TextStyle { FontSize = 13f, Weight = 400, Color = red });
            var s = SetText(under, new TextStyle { Weight = 700, Italic = true }, StyleStates.Hovered | StyleStates.Normal);

            var normal = s.Text.Normal.Value;
            Assert.That((normal.FontSize.Value, normal.Weight.Value, normal.Italic.Value, normal.Color.Value), Is.EqualTo((13f, 700, true, red)));
            Assert.That(s.Text.Pressed.Value.Weight.Value, Is.EqualTo(400));
        }

        [Test]
        public void SetText_NoStyleOrEmptyStyle_SetsNothing()
        {
            var a = SetText(null, new TextStyle { Weight = 700 });
            Assert.That(SetText(a, null), Is.SameAs(a));
            Assert.That(SetText(a, TextStyle.Empty), Is.SameAs(a));
            Assert.That(SetText(null, null), Is.SameAs(Style.Empty));
        }

        [Test]
        public void SetText_SameInputs_ReturnTheSameStyle()
        {
            var node = new SetTextNode();
            var input = SetText(null, new TextStyle { Weight = 300 });
            var a = node.Update(input, new TextStyle { Weight = 700 }, StyleStates.All);

            Assert.That(node.Update(input, new TextStyle { Weight = 700 }, StyleStates.All), Is.SameAs(a));
            Assert.That(node.Update(input, new TextStyle { Weight = 800 }, StyleStates.All), Is.Not.SameAs(a));
        }

        [Test]
        public void SetColors_WritesTheTextColorIntoTheTextStyle()
        {
            var s = StyleNodes.ApplyColors(null, StyleStates.Pressed, default, default, green, default, default, default);
            Assert.That(s.Text.Pressed.Value.Color.Value, Is.EqualTo(green));
            Assert.That(s.Text.Pressed.Value.FontSize.HasValue, Is.False);
        }

        [Test]
        public void TextReader_ReturnsTheResolvedTextStyleOfOneState()
        {
            var style = SetText(null, new TextStyle { Weight = 700, Italic = true });
            style = SetText(style, new TextStyle { Color = green }, StyleStates.Hovered);

            var hovered = TextNodes.Text(style, StyleState.Hovered);
            // Set at Hovered; the rest from Normal of the input; what neither has, from the base style.
            Assert.That((hovered.Color.Value, hovered.Weight.Value, hovered.Italic.Value, hovered.FontSize.Value), Is.EqualTo((green, 700, true, 13f)));
            // Same rule as the wire: Pressed is not set, so it reads Normal.
            Assert.That(TextNodes.Text(style, StyleState.Pressed), Is.EqualTo(TextNodes.Text(style, StyleState.Normal)));
            Assert.That(TextNodes.Text(null).FontSize.Value, Is.EqualTo(13f));
        }

        private static Style SetText(Style? input, TextStyle? style, StyleStates states = StyleStates.All)
            => new SetTextNode().Update(input, style, states);

        [Test]
        public void ToString_ListsTheFieldsWithTheirStates()
        {
            var s = new Style { Text = Of(StyleStates.Normal | StyleStates.Hovered, new TextStyle { Weight = 700 }).With(StyleStates.Normal, new TextStyle { Weight = 700, Italic = true }) };
            Assert.That(s.ToString(), Is.EqualTo("Text.Weight[Normal,Hovered], Text.Italic[Normal]"));
        }
    }
}
