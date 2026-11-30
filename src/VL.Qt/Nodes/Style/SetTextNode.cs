using System.ComponentModel;
using VL.Core;
using VL.Core.Import;
using VL.Qt.Elements;
using VL.Qt.Styles;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// Sets the text style of a widget for the given states: font, size, weight, italic, color, spacing, decorations,
    /// variable font axes and OpenType features of a TextStyle. Fields of the TextStyle you did not set stay as they are
    /// (inherited). Sizes and spacing are in DIP here (the Font Size of the TextStyle node is DIP, not scene units).
    /// </summary>
    [ProcessNode(Name = "SetText", Category = "Qt.Style.Text")]
    public sealed class SetTextNode
    {
        private readonly record struct Key(TextStyle? style, StyleStates states);

        private StyleCache<Key> _cache;

        /// <param name="input">Style to add to. Empty if not connected.</param>
        /// <param name="style">The text style to set, for example from the TextStyle node. Unconnected or empty sets nothing.</param>
        /// <param name="states">States the style applies to, combinable with |.</param>
        /// <returns>The style with the text style set. The same style as in the last frame while no input changed.</returns>
        [return: Pin(Name = "Output")]
        public Style Update(
            Style? input,
            TextStyle? style,
            [DefaultValue(typeof(StyleStates), nameof(StyleStates.All))] StyleStates states)
        {
            var key = new Key(style, states);
            return _cache.Get(input, key) ?? _cache.Store(input, key, TextNodes.Apply(input, states, style));
        }
    }
}
