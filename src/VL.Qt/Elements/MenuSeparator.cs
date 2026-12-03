using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>Line between the items of a <see cref="Menu"/> (QtQuick.Controls MenuSeparator, style Basic). Display only.</summary>
    internal sealed class MenuSeparator : Element
    {
        public MenuSeparator() : base(ElementType.MenuSeparator) { }
        internal MenuSeparator(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.MenuSeparator, common, feedback) { }

        /// <summary>On (default): Size is ignored and the implicit size applies. Off: Size counts; the menu sets the width.</summary>
        public bool AutoSize { get; init; } = true;
    }
}
