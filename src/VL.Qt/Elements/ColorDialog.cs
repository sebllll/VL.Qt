using Stride.Core.Mathematics;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>Dialog that picks a color (QtQuick.Dialogs ColorDialog); the selection is a color.</summary>
    internal sealed class ColorDialog : SystemDialog
    {
        public ColorDialog() : base(ElementType.ColorDialog) { }
        internal ColorDialog(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.ColorDialog, common, feedback) { }

        /// <summary>Color selected when the dialog opens (default opaque white).</summary>
        public Color4 Color { get; init; } = Color4.White;

        /// <summary>On: alpha can be edited too.</summary>
        public bool ShowAlpha { get; init; }
    }
}
