using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Places its children side by side and wraps at its width (top to bottom: at its height). Only the size of a child is
    /// used, Transform acts around the child's Anchor. Lengths in units.
    /// </summary>
    internal sealed class Flow : Container
    {
        public Flow() : base(ElementType.Flow) { }
        internal Flow(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.Flow, common, feedback) { }

        public FlowDirection Direction { get; init; } = FlowDirection.LeftToRight;
        /// <summary>Gap between children and between lines.</summary>
        public float Spacing { get; init; }
        /// <summary>Uniform padding on all sides.</summary>
        public float Padding { get; init; }
        /// <summary>Left to right: the alignment of each line in the width. Top to bottom: of each child in its column.</summary>
        public HorizontalAlignment HorizontalAlignment { get; init; } = HorizontalAlignment.Left;
        /// <summary>Left to right: the alignment of each child in its line. Top to bottom: of each column in the height.</summary>
        public VerticalAlignment VerticalAlignment { get; init; } = VerticalAlignment.Top;
    }
}
