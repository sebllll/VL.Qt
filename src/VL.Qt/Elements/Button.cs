using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>Push button (QtQuick.Controls Button, style Basic). The Button node.</summary>
    internal sealed class Button : ButtonBase
    {
        public Button() : base(ElementType.Button) { }
        internal Button(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.Button, common, feedback) { }
    }
}
