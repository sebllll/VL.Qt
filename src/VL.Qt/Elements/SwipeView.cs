using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Pages side by side, one shown, changed by swiping (QtQuick.Controls SwipeView, style Basic). The children are the pages;
    /// a swipe to another page comes as EVENT_VALUE (i32 index) into <see cref="Element.Feedback"/>; SET VALUE is never echoed.
    /// </summary>
    internal sealed class SwipeView : Container
    {
        public SwipeView() : base(ElementType.SwipeView) { }
        internal SwipeView(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.SwipeView, common, feedback) { }

        /// <summary>Index of the current page; the node keeps it in 0…pages-1, -1 only without pages.</summary>
        public int Index { get; init; }

        /// <summary>On (Qt's default): the user can swipe. Off: only the patch changes the page.</summary>
        public bool Interactive { get; init; } = true;

        public SwipeOrientation Orientation { get; init; } = SwipeOrientation.Horizontal;

        /// <summary>False greys the view out; it then takes no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
