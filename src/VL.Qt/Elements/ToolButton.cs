using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>Flat push button for tool bars (QtQuick.Controls ToolButton, style Basic). The ToolButton node.</summary>
    internal sealed class ToolButton : ButtonBase
    {
        public ToolButton() : base(ElementType.ToolButton) { }
        internal ToolButton(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.ToolButton, common, feedback) { }
    }
}
