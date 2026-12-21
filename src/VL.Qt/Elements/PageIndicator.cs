using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Row of dots, one per page, the current one highlighted (QtQuick.Controls PageIndicator, style Basic). While
    /// <see cref="Interactive"/>, a click on a dot comes as EVENT_VALUE (i32 index) into <see cref="Element.Feedback"/>;
    /// SET VALUE is never echoed.
    /// </summary>
    internal sealed class PageIndicator : Element
    {
        public PageIndicator() : base(ElementType.PageIndicator) { }
        internal PageIndicator(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.PageIndicator, common, feedback) { }

        /// <summary>On (default): Size is ignored and the implicit size applies. Off: Size counts.</summary>
        public bool AutoSize { get; init; } = true;

        /// <summary>Number of dots, at least 0 (Qt's default 0).</summary>
        public int Count { get; init; }

        /// <summary>Index of the highlighted dot; the node keeps it in 0…Count-1, -1 only without dots.</summary>
        public int Index { get; init; }

        /// <summary>On: a click on a dot is reported. Off (Qt's default): display only.</summary>
        public bool Interactive { get; init; }

        /// <summary>False greys the dots out; they then take no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}