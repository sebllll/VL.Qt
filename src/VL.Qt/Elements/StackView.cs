using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Pages on a stack, the top one shown (QtQuick.Controls StackView, style Basic). The children are all pages in stack order;
    /// <see cref="Index"/> is the top page (depth - 1): a higher index pushes up to it, a lower one pops back to it. No events.
    /// </summary>
    internal sealed class StackView : Container
    {
        public StackView() : base(ElementType.StackView) { }
        internal StackView(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.StackView, common, feedback) { }

        /// <summary>Index of the top page; the node keeps it in 0…pages-1, -1 only without pages (empty stack).</summary>
        public int Index { get; init; }

        /// <summary>False greys the view out; it then takes no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
