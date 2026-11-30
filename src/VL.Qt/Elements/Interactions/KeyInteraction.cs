using VL.Qt.Wire;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Key handler (own QtNative handler): makes the element focusable and reports its key presses and releases and its
    /// keyboard focus.
    /// </summary>
    internal sealed class KeyInteraction : Interaction
    {
        public KeyInteraction(Interaction? previous, FeedbackSlot feedback, bool focusOnPress, bool takeFocus)
            : base(Protocol.ElementType.KeyHandler, previous, feedback)
        {
            FocusOnPress = focusOnPress;
            TakeFocus = takeFocus;
        }

        /// <summary>A press inside the element gives it the focus (<see cref="Protocol.PropertyId.FocusOnPress"/>).</summary>
        public bool FocusOnPress { get; }

        /// <summary>True for the frame of a focus request (<see cref="Protocol.PropertyId.TakeFocus"/>: the change to true takes it).</summary>
        public bool TakeFocus { get; }
    }
}
