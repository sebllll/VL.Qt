using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Row with a switch on the right (QtQuick.Controls SwitchDelegate, style VLQt). The SwitchDelegate node. User changes come from Qt's
    /// <c>toggled</c> as EVENT_VALUE (bool) into <see cref="Element.Feedback"/>; SET VALUE is never echoed.
    /// </summary>
    internal sealed class SwitchDelegate : DelegateBase
    {
        public SwitchDelegate() : base(ElementType.SwitchDelegate) { }
        internal SwitchDelegate(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.SwitchDelegate, common, feedback) { }

        /// <summary>Checked state.</summary>
        public bool Value { get; init; }
    }
}
