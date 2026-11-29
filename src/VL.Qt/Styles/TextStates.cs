using System;
using System.Text;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Qt.Elements;

namespace VL.Qt.Styles
{
    /// <summary>
    /// The text part of a style: one <see cref="TextStyle"/> per state. Font size is in DIP here (widgets get no unit
    /// conversion, unlike the Text element); family "" = the default font.
    /// <para>
    /// Merge rule (S1) per state, field by field through <see cref="TextStyle.Merge"/>. State fallback when a state is read:
    /// each field of a state that is unset comes from Normal (<see cref="Resolve"/>), like QtNative.
    /// </para>
    /// </summary>
    internal static class TextStates
    {
        /// <summary>Per state, <paramref name="over"/> laid over <paramref name="under"/> field by field.</summary>
        public static StateValues<TextStyle> Merge(in StateValues<TextStyle> under, in StateValues<TextStyle> over) => new(
            MergeState(under.Normal, over.Normal),
            MergeState(under.Hovered, over.Hovered),
            MergeState(under.Pressed, over.Pressed),
            MergeState(under.Disabled, over.Disabled),
            MergeState(under.Checked, over.Checked));

        private static Optional<TextStyle> MergeState(Optional<TextStyle> under, Optional<TextStyle> over)
        {
            if (!over.HasValue)
                return under;
            if (!under.HasValue)
                return over;
            var merged = under.Value.Merge(over.Value);
            return ReferenceEquals(merged, over.Value) ? over : ReferenceEquals(merged, under.Value) ? under : new Optional<TextStyle>(merged);
        }

        /// <summary>Copy of <paramref name="values"/> with the set fields of <paramref name="patch"/> laid over every state in
        /// <paramref name="states"/>.</summary>
        public static StateValues<TextStyle> With(in StateValues<TextStyle> values, StyleStates states, TextStyle patch)
            => patch.IsEmpty ? values : Merge(values, default(StateValues<TextStyle>).With(states, patch));

        /// <summary>The text style of <paramref name="state"/> with each unset field taken from Normal (never null).</summary>
        public static TextStyle Resolve(in StateValues<TextStyle> values, StyleState state)
        {
            var normal = values.Normal.HasValue ? values.Normal.Value : TextStyle.Empty;
            if (state == StyleState.Normal)
                return normal;
            var own = values[state];
            return own.HasValue ? normal.Merge(own.Value) : normal;
        }

        /// <summary>Appends the set fields for <see cref="Style.ToString"/>, one entry per field with the states that set it.</summary>
        public static void Describe(StringBuilder sb, in StateValues<TextStyle> values)
        {
            if (values.IsEmpty)
                return;
            Style.Describe(sb, "Text.FontFamily", Field(values, static t => t.FontFamily));
            Style.Describe(sb, "Text.FontSize", Field(values, static t => t.FontSize));
            Style.Describe(sb, "Text.Weight", Field(values, static t => t.Weight));
            Style.Describe(sb, "Text.Italic", Field(values, static t => t.Italic));
            Style.Describe(sb, "Text.Color", Field(values, static t => t.Color));
            Style.Describe(sb, "Text.LineHeight", Field(values, static t => t.LineHeight));
            Style.Describe(sb, "Text.LetterSpacing", Field(values, static t => t.LetterSpacing));
            Style.Describe(sb, "Text.Underline", Field(values, static t => t.Underline));
            Style.Describe(sb, "Text.Strikeout", Field(values, static t => t.Strikeout));
            Style.Describe(sb, "Text.VariableAxes", Field(values, static t => t.VariableAxes));
            Style.Describe(sb, "Text.Features", Field(values, static t => t.Features));
        }

        /// <summary>One field of every state as <see cref="StateValues{T}"/>, as the old per-field wire format wants it.</summary>
        public static StateValues<T> Field<T>(in StateValues<TextStyle> values, Func<TextStyle, Optional<T>> field) => new(
            Pick(values.Normal, field),
            Pick(values.Hovered, field),
            Pick(values.Pressed, field),
            Pick(values.Disabled, field),
            Pick(values.Checked, field));

        private static Optional<T> Pick<T>(Optional<TextStyle> state, Func<TextStyle, Optional<T>> field)
            => state.HasValue ? field(state.Value) : default;

        public static StateValues<Color4> Color(in StateValues<TextStyle> values) => Field(values, static t => t.Color);

        public static StateValues<string> FontFamily(in StateValues<TextStyle> values) => Field(values, static t => t.FontFamily);

        public static StateValues<float> FontSize(in StateValues<TextStyle> values) => Field(values, static t => t.FontSize);

        public static StateValues<int> Weight(in StateValues<TextStyle> values) => Field(values, static t => t.Weight);
    }
}
