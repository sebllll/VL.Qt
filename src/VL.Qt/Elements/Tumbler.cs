using VL.Lib.Collections;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Spinning wheel of entries (QtQuick.Controls Tumbler, style Basic). A move by the user comes as EVENT_VALUE (i32
    /// index) into <see cref="Element.Feedback"/>; SET VALUE is never echoed.
    /// </summary>
    internal sealed class Tumbler : Element
    {
        public Tumbler() : base(ElementType.Tumbler) { }
        internal Tumbler(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.Tumbler, common, feedback) { }

        /// <summary>On (default): Size is ignored and the implicit size applies. Off: Size counts.</summary>
        public bool AutoSize { get; init; } = true;

        /// <summary>The entries of the wheel (never null).</summary>
        public Spread<string> Items { get; init; } = Spread<string>.Empty;

        /// <summary>Index of the entry in the middle; -1 only while there are no entries.</summary>
        public int Index { get; init; } = -1;

        /// <summary>Entries visible at once, at least 1 (Qt's default 5).</summary>
        public int VisibleItemCount { get; init; } = 5;

        /// <summary>The wheel turns past the last entry to the first.</summary>
        public bool Wrap { get; init; } = true;

        /// <summary>False greys the wheel out; it then takes no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
