using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>Round push button (QtQuick.Controls RoundButton, style Basic). The RoundButton node.</summary>
    internal sealed class RoundButton : ButtonBase
    {
        public RoundButton() : base(ElementType.RoundButton) { }
        internal RoundButton(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.RoundButton, common, feedback) { }
    }
}
