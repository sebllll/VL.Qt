using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Row with text and icon that the user swipes sideways to show an action behind it (QtQuick.Controls SwipeDelegate, style VLQt). The
    /// SwipeDelegate node. A completed swipe comes as EVENT_LEFT_ACTION or EVENT_RIGHT_ACTION, the swipe position -1..1 as EVENT_VALUE (f32)
    /// into <see cref="Element.Feedback"/>.
    /// </summary>
    internal sealed class SwipeDelegate : DelegateBase
    {
        public SwipeDelegate() : base(ElementType.SwipeDelegate) { }
        internal SwipeDelegate(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.SwipeDelegate, common, feedback) { }

        /// <summary>Label of the action behind the row on the left (shown by swiping right); empty = that side cannot be swiped.</summary>
        public string LeftAction { get; init; } = string.Empty;

        /// <summary>Label of the action behind the row on the right (shown by swiping left); empty = that side cannot be swiped.</summary>
        public string RightAction { get; init; } = string.Empty;

        public SwipeBehavior Behavior { get; init; } = SwipeBehavior.StayOpen;

        /// <summary>Counter of the node's Close pulses: a new value closes the row (SET CLOSE).</summary>
        public int Close { get; init; }
    }
}
