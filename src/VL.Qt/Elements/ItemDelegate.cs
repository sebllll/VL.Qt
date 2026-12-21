using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Row with text and icon (QtQuick.Controls ItemDelegate, style VLQt). The ItemDelegate node. A click (release over the delegate) comes as
    /// EVENT_CLICK into <see cref="Element.Feedback"/>.
    /// </summary>
    internal sealed class ItemDelegate : DelegateBase
    {
        public ItemDelegate() : base(ElementType.ItemDelegate) { }
        internal ItemDelegate(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.ItemDelegate, common, feedback) { }
    }
}
