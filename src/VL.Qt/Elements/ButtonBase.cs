using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Push button types that report clicks (Button, RoundButton, ToolButton): Qt's <c>clicked</c> comes into
    /// <see cref="Element.Feedback"/> as EVENT_CLICK (release over the button; AutoRepeat repeats while held). Lengths in units.
    /// </summary>
    internal abstract class ButtonBase : Element
    {
        private protected ButtonBase(ElementType type) : base(type) { }
        private protected ButtonBase(ElementType type, in CommonInputs common, FeedbackSlot feedback) : base(type, common, feedback) { }

        /// <summary>On (default): Size is ignored and the implicit size applies (text + padding of the style). Off: Size counts.</summary>
        public bool AutoSize { get; init; } = true;

        public string Text { get; init; } = string.Empty;

        /// <summary>False greys the button out; it then sends no clicks.</summary>
        public bool Enabled { get; init; } = true;

        /// <summary>Repeats clicked while the button is held down.</summary>
        public bool AutoRepeat { get; init; }
    }
}
