using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>Line between groups of widgets in a Row or Column (QtQuick.Controls ToolSeparator, style Basic). Display only.</summary>
    internal sealed class ToolSeparator : Element
    {
        public ToolSeparator() : base(ElementType.ToolSeparator) { }
        internal ToolSeparator(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.ToolSeparator, common, feedback) { }

        /// <summary>On (default): Size is ignored and the implicit size applies. Off: Size counts.</summary>
        public bool AutoSize { get; init; } = true;

        /// <summary>Vertical (Qt's default): a line between widgets of a Row. Horizontal: between widgets of a Column.</summary>
        public SeparatorOrientation Orientation { get; init; } = SeparatorOrientation.Vertical;
    }
}
