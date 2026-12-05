using VL.Lib.Collections;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Drop-down list (QtQuick.Controls ComboBox, style Basic, not editable). The user's choice comes from Qt's
    /// <c>activated</c> as EVENT_VALUE (i32 index) into <see cref="Element.Feedback"/>; SET VALUE is never echoed.
    /// </summary>
    internal sealed class ComboBox : Element
    {
        public ComboBox() : base(ElementType.ComboBox) { }
        internal ComboBox(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.ComboBox, common, feedback) { }

        /// <summary>On (default): Size is ignored and the implicit size applies. Off: Size counts.</summary>
        public bool AutoSize { get; init; } = true;

        /// <summary>The entries of the list (never null).</summary>
        public Spread<string> Items { get; init; } = Spread<string>.Empty;

        /// <summary>Index of the selected entry; -1 = nothing. The node keeps it in -1…Items.Count-1.</summary>
        public int Index { get; init; } = -1;

        /// <summary>False greys the box out; it then takes no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
