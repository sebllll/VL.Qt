using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Multi-line text input (QtQuick.Controls TextArea in a ScrollView, style Basic). User changes come on focus loss,
    /// only if the text changed, as EVENT_VALUE (string) into <see cref="Element.Feedback"/>; SET VALUE is never echoed.
    /// </summary>
    internal sealed class TextArea : Element
    {
        public TextArea() : base(ElementType.TextArea) { }
        internal TextArea(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.TextArea, common, feedback) { }

        /// <summary>On (default): Size is ignored and the implicit size applies (it grows with the text). Off: Size counts
        /// and the text scrolls.</summary>
        public bool AutoSize { get; init; } = true;

        /// <summary>Current text (never null).</summary>
        public string Value { get; init; } = string.Empty;

        /// <summary>Text shown while the area is empty (never null).</summary>
        public string Placeholder { get; init; } = string.Empty;

        /// <summary>Lines wrap at the width (at word boundaries, else anywhere); false = one line per paragraph.</summary>
        public bool Wrap { get; init; } = true;

        /// <summary>The text can be edited (false = read-only).</summary>
        public bool Editable { get; init; } = true;

        /// <summary>False greys the area out; it then takes no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
