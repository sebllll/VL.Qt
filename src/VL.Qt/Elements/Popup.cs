using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Panel at the place of its element in the tree, drawn over everything else in the window overlay and kept inside the
    /// window by Qt (QtQuick.Controls Popup, style Basic). Transform and Anchor place it like a Group; it takes no space in a Row, Column or
    /// Group frame. The children are its content.
    /// A close by Qt (Escape, a press outside) comes as EVENT_VALUE (bool false) into <see cref="Element.Feedback"/>; SET VALUE is
    /// never echoed.
    /// </summary>
    internal sealed class Popup : Container
    {
        public Popup() : base(ElementType.Popup) { }
        internal Popup(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.Popup, common, feedback) { }

        public bool Open { get; init; }

        /// <summary>Off (Qt's default for a Popup): the rest of the window stays usable and is not dimmed.</summary>
        public bool Modal { get; init; }

        /// <summary>What closes it besides <see cref="Open"/> (default Escape and a press outside, like Qt).</summary>
        public ClosePolicy ClosePolicy { get; init; } = ClosePolicy.Escape | ClosePolicy.ClickOutside;

        /// <summary>False greys the content out; it then takes no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
