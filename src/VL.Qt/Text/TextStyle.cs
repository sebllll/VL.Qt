using Stride.Core.Mathematics;
using VL.Core;
using VL.Lib.Collections;

namespace VL.Qt.Elements
{
    /// <summary>
    /// One look for text: font, size, weight, color, spacing, decorations, variable font axes and OpenType features. Immutable;
    /// every field is optional and an unset field inherits (the pins of Text, later the role style below it).
    /// Lengths are units of the scene on Text and DIP on a widget (SetText).
    /// </summary>
    public sealed record TextStyle
    {
        /// <summary>A style with no field set: inherits everything.</summary>
        public static readonly TextStyle Empty = new();

        /// <summary>Font family; empty = the default family of the app.</summary>
        public Optional<string> FontFamily { get; init; }

        /// <summary>Font size (pixel height), rounded to whole DIP: units of the scene on Text, DIP on a widget.</summary>
        public Optional<float> FontSize { get; init; }

        /// <summary>Font weight 1..1000 (400 Normal, 700 Bold).</summary>
        public Optional<int> Weight { get; init; }

        public Optional<bool> Italic { get; init; }

        public Optional<Color4> Color { get; init; }

        /// <summary>Proportional line height (1 = font line height).</summary>
        public Optional<float> LineHeight { get; init; }

        /// <summary>Extra space between letters: units of the scene on Text, DIP on a widget.</summary>
        public Optional<float> LetterSpacing { get; init; }

        public Optional<bool> Underline { get; init; }

        public Optional<bool> Strikeout { get; init; }

        /// <summary>Variable font axes; a set empty spread means "no axes" and does not inherit.</summary>
        public Optional<Spread<FontAxis>> VariableAxes { get; init; }

        /// <summary>OpenType features; a set empty spread means "no features" and does not inherit.</summary>
        public Optional<Spread<FontFeature>> Features { get; init; }

        /// <summary>True if no field is set.</summary>
        public bool IsEmpty => !FontFamily.HasValue && !FontSize.HasValue && !Weight.HasValue && !Italic.HasValue && !Color.HasValue
            && !LineHeight.HasValue && !LetterSpacing.HasValue && !Underline.HasValue && !Strikeout.HasValue
            && !VariableAxes.HasValue && !Features.HasValue;

        /// <summary>
        /// Returns this style with the set fields of <paramref name="over"/> on top (whole fields: a set axis spread replaces the
        /// one below, it is not merged per tag). Returns this or <paramref name="over"/> itself when one side adds nothing.
        /// </summary>
        public TextStyle Merge(TextStyle? over)
        {
            if (over is null || ReferenceEquals(over, this) || over.IsEmpty)
                return this;
            if (IsEmpty)
                return over;
            return new TextStyle
            {
                FontFamily = Pick(over.FontFamily, FontFamily),
                FontSize = Pick(over.FontSize, FontSize),
                Weight = Pick(over.Weight, Weight),
                Italic = Pick(over.Italic, Italic),
                Color = Pick(over.Color, Color),
                LineHeight = Pick(over.LineHeight, LineHeight),
                LetterSpacing = Pick(over.LetterSpacing, LetterSpacing),
                Underline = Pick(over.Underline, Underline),
                Strikeout = Pick(over.Strikeout, Strikeout),
                VariableAxes = Pick(over.VariableAxes, VariableAxes),
                Features = Pick(over.Features, Features),
            };
        }

        private static Optional<T> Pick<T>(Optional<T> over, Optional<T> under) => over.HasValue ? over : under;
    }
}
