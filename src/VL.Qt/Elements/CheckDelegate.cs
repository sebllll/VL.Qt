using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Row with a check box on the right (QtQuick.Controls CheckDelegate, style VLQt). The CheckDelegate node. User changes come from Qt's
    /// <c>toggled</c> as EVENT_VALUE (bool) into <see cref="Element.Feedback"/>; SET VALUE is never echoed.
    /// </summary>
    internal sealed class CheckDelegate : DelegateBase
    {
        public CheckDelegate() : base(ElementType.CheckDelegate) { }
        internal CheckDelegate(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.CheckDelegate, common, feedback) { }

        /// <summary>Checked state.</summary>
        public bool Value { get; init; }
    }
}
