using System;
using System.Collections.Generic;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Core.Import;
using VL.Lib.Collections;
using VL.Model;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// One look for a text: font, size, weight, color, spacing, decorations, variable font axes and OpenType features. Connect it
    /// to the Style pin of Text. Every pin is optional: a pin you do not connect stays unset and the text keeps the value of its
    /// own pin. A connected pin wins over the matching pin of Text.
    /// </summary>
    [ProcessNode(Name = "TextStyle", Category = Categories.Text)]
    public sealed class TextStyleNode : IDisposable
    {
        private TextStyle? _style;

        public TextStyleNode(NodeContext nodeContext)
        {
        }

        /// <param name="fontFamily">Font family, empty = the default family.</param>
        /// <param name="fontSize">Font size (pixel height), rounded to whole DIP. The unit depends on where the style is used: units of the scene
        /// on Text (0.12 = 12 DIP in DIPTopLeft), DIP on a widget (SetText, 12 = 12 DIP).</param>
        /// <param name="weight">Font weight, 1..1000 (variable fonts take every value, other fonts the nearest face). Named steps: 100
        /// Thin, 200 ExtraLight, 300 Light, 400 Normal, 500 Medium, 600 DemiBold, 700 Bold, 800 ExtraBold, 900 Black.</param>
        /// <param name="italic">Italic style.</param>
        /// <param name="color">Text color.</param>
        /// <param name="lineHeight">Proportional line height (1 = font line height).</param>
        /// <param name="letterSpacing">Extra space between letters. The unit depends on where the style is used: units of the scene on Text,
        /// DIP on a widget (SetText).</param>
        /// <param name="underline">Underline the text.</param>
        /// <param name="strikeout">Strike the text through.</param>
        /// <param name="variableAxes">Axes of a variable font (see FontAxis). Connecting an empty spread switches all axes off.</param>
        /// <param name="features">OpenType features (see FontFeature). Connecting an empty spread switches all features off.</param>
        /// <returns>The style. The same style as in the last frame while no pin changed.</returns>
        [return: Pin(Name = "Output")]
        public TextStyle Update(
            [Pin(Visibility = PinVisibility.Optional)] Optional<string> fontFamily,
            [Pin(Visibility = PinVisibility.Optional)] Optional<float> fontSize,
            [Pin(Visibility = PinVisibility.Optional)] Optional<int> weight,
            [Pin(Visibility = PinVisibility.Optional)] Optional<bool> italic,
            [Pin(Visibility = PinVisibility.Optional)] Optional<Color4> color,
            [Pin(Visibility = PinVisibility.Optional)] Optional<float> lineHeight,
            [Pin(Visibility = PinVisibility.Optional)] Optional<float> letterSpacing,
            [Pin(Visibility = PinVisibility.Optional)] Optional<bool> underline,
            [Pin(Visibility = PinVisibility.Optional)] Optional<bool> strikeout,
            [Pin(Visibility = PinVisibility.Optional)] Optional<Spread<FontAxis>> variableAxes,
            [Pin(Visibility = PinVisibility.Optional)] Optional<Spread<FontFeature>> features)
        {
            var s = _style;
            if (s is null
                || !Same(s.FontFamily, fontFamily) || !Same(s.FontSize, fontSize) || !Same(s.Weight, weight)
                || !Same(s.Italic, italic) || !Same(s.Color, color) || !Same(s.LineHeight, lineHeight)
                || !Same(s.LetterSpacing, letterSpacing) || !Same(s.Underline, underline) || !Same(s.Strikeout, strikeout)
                || !SameList(s.VariableAxes, variableAxes) || !SameList(s.Features, features))
            {
                _style = s = new TextStyle
                {
                    FontFamily = fontFamily,
                    FontSize = fontSize,
                    Weight = weight,
                    Italic = italic,
                    Color = color,
                    LineHeight = lineHeight,
                    LetterSpacing = letterSpacing,
                    Underline = underline,
                    Strikeout = strikeout,
                    VariableAxes = variableAxes,
                    Features = features,
                };
            }
            return s;
        }

        // The default comparer treats NaN as equal to itself, so a NaN pin does not rebuild the style every frame.
        private static bool Same<T>(Optional<T> a, Optional<T> b)
            => a.HasValue == b.HasValue && (!a.HasValue || EqualityComparer<T>.Default.Equals(a.Value, b.Value));

        private static bool SameList<T>(Optional<Spread<T>> a, Optional<Spread<T>> b)
            => a.HasValue == b.HasValue && (!a.HasValue || SpreadEquality.SameContent(a.Value, b.Value));

        public void Dispose()
        {
        }
    }
}
