using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// An entry of a <see cref="Menu"/> (QtQuick.Controls MenuItem, style Basic). Qt's <c>triggered</c> comes as EVENT_CLICK into
    /// <see cref="Element.Feedback"/> and closes the menu; a checkable item toggles its checked state, which comes as EVENT_VALUE
    /// (bool). SET VALUE is never echoed.
    /// </summary>
    internal sealed class MenuItem : Element
    {
        public MenuItem() : base(ElementType.MenuItem) { }
        internal MenuItem(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.MenuItem, common, feedback) { }

        /// <summary>On (default): Size is ignored and the implicit size applies (text + padding of the style). Off: Size counts;
        /// the menu sets the width.</summary>
        public bool AutoSize { get; init; } = true;

        public string Text { get; init; } = string.Empty;

        /// <summary>False greys the item out; it then cannot be triggered.</summary>
        public bool Enabled { get; init; } = true;

        /// <summary>On: a trigger toggles <see cref="Checked"/> and the item shows a check mark.</summary>
        public bool Checkable { get; init; }

        public bool Checked { get; init; }
    }
}
