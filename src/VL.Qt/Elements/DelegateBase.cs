using VL.Qt.Images;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// The four delegate widgets (ItemDelegate, CheckDelegate, RadioDelegate, SwitchDelegate): a row of a list with text, an optional icon
    /// and, for the last three, an indicator on the right. They know nothing of a model; an item view's inlay connects them to the row.
    /// Lengths in units.
    /// </summary>
    internal abstract class DelegateBase : Element
    {
        private protected DelegateBase(ElementType type) : base(type) { }
        private protected DelegateBase(ElementType type, in CommonInputs common, FeedbackSlot feedback) : base(type, common, feedback) { }

        /// <summary>On (default): Size is ignored and the implicit size applies (icon + text + indicator + padding of the style). Off: Size counts.</summary>
        public bool AutoSize { get; init; } = true;

        public string Text { get; init; } = string.Empty;

        /// <summary>The icon left of the text, null = none. Compared by reference; QtNative gets its resource id (<see cref="Image"/>).</summary>
        public QtImage? Icon { get; init; }

        /// <summary>False greys the delegate out; it then takes no input.</summary>
        public bool Enabled { get; init; } = true;

        /// <summary>Draws the delegate as the current row: the Checked state of the style.</summary>
        public bool Highlighted { get; init; }
    }
}
