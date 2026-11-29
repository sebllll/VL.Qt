using Stride.Core.Mathematics;
using VL.Core;
using VL.Core.Import;
using VL.Qt.Elements;

namespace VL.Qt.Styles
{
    /// <summary>Text part: the text style of the control's label or input text, one per state.</summary>
    [SkipCategory]
    [Category("Qt.Style.Text")]
    public static class TextNodes
    {
        // Shared implementation of SetText and SetColors: the set fields of patch go over the text style of each state in states.
        internal static Style Apply(Style? input, StyleStates states, TextStyle? patch)
        {
            var style = input ?? Style.Empty;
            // Widget text: sizes are DIP, no unit conversion.
            return states == StyleStates.None || patch is null || patch.IsEmpty ? style : style with { Text = TextStates.With(style.Text, states, patch) };
        }

        // Text style of one state as it resolves: base style under the input (per state, field by field), unset fields of the state from Normal.
        private static TextStyle Resolved(Style? input, StyleState state)
            => TextStates.Resolve(TextStates.Merge(BaseStyle.Default.Text, input?.Text ?? default), state);

        private static T Or<T>(Optional<T> value, T fallback) => value.HasValue ? value.Value : fallback;

        /// <summary>Returns the text style of one state; unset fields come from the base style, and fields the state does not set from Normal.</summary>
        /// <param name="input">Style to read from. Empty or not connected reads the base style.</param>
        /// <param name="state">State to read.</param>
        /// <returns>The text style of the state. Font size and spacing are in DIP.</returns>
        public static TextStyle Text(Style? input, StyleState state = StyleState.Normal)
            => Resolved(input, state);

        /// <summary>Returns the text color in one state; unset fields come from the base style.</summary>
        /// <param name="input">Style to read from. Empty or not connected reads the base style.</param>
        /// <param name="state">State to read.</param>
        /// <returns>The text color.</returns>
        [Smell(SymbolSmell.Advanced)]
        public static Color4 Color(Style? input, StyleState state = StyleState.Normal)
            => Or(Resolved(input, state).Color, default);
        /// <summary>Returns the font family of the text, empty = the default font in one state; unset fields come from the base style.</summary>
        /// <param name="input">Style to read from. Empty or not connected reads the base style.</param>
        /// <param name="state">State to read.</param>
        /// <returns>The font family of the text, empty = the default font.</returns>
        [Smell(SymbolSmell.Advanced)]
        public static string FontFamily(Style? input, StyleState state = StyleState.Normal)
            => Or(Resolved(input, state).FontFamily, "");
        /// <summary>Returns the font size of the text in DIP in one state; unset fields come from the base style.</summary>
        /// <param name="input">Style to read from. Empty or not connected reads the base style.</param>
        /// <param name="state">State to read.</param>
        /// <returns>The font size of the text in DIP.</returns>
        [Smell(SymbolSmell.Advanced)]
        public static float FontSize(Style? input, StyleState state = StyleState.Normal)
            => Or(Resolved(input, state).FontSize, 0);
        /// <summary>Returns the font weight of the text, 1..1000 (400 Normal, 700 Bold) in one state; unset fields come from the base style.</summary>
        /// <param name="input">Style to read from. Empty or not connected reads the base style.</param>
        /// <param name="state">State to read.</param>
        /// <returns>The font weight of the text, 1..1000 (400 Normal, 700 Bold).</returns>
        [Smell(SymbolSmell.Advanced)]
        public static int Weight(Style? input, StyleState state = StyleState.Normal)
            => Or(Resolved(input, state).Weight, 0);
    }
}
