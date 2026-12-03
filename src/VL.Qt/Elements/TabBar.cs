using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Row of tabs (QtQuick.Controls TabBar, style Basic). The children are the tabs, normally <see cref="TabButton"/>s; a
    /// click on a tab comes as EVENT_VALUE (i32 index) into <see cref="Element.Feedback"/>; SET VALUE is never echoed.
    /// </summary>
    internal sealed class TabBar : Container
    {
        public TabBar() : base(ElementType.TabBar) { }
        internal TabBar(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.TabBar, common, feedback) { }

        /// <summary>Index of the current tab; the node keeps it in 0…tabs-1, -1 only without tabs.</summary>
        public int Index { get; init; }

        /// <summary>False greys the tabs out; they then take no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
