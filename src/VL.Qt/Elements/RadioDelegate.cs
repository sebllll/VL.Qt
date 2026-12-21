using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Row with a radio button on the right (QtQuick.Controls RadioDelegate, style VLQt, not auto-exclusive). The RadioDelegate node. The group
    /// lives in the patch (one channel for all radios): a click comes as EVENT_CLICK into <see cref="Element.Feedback"/>, the node decides
    /// <see cref="Checked"/> and sends it as VALUE (bool).
    /// </summary>
    internal sealed class RadioDelegate : DelegateBase
    {
        public RadioDelegate() : base(ElementType.RadioDelegate) { }
        internal RadioDelegate(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.RadioDelegate, common, feedback) { }

        /// <summary>Checked state, decided by the node (index of the radio equals the channel's value).</summary>
        public bool Checked { get; init; }
    }
}
