using VL.Qt.Nodes;
using Stride.Core.Mathematics;

namespace VL.Qt.Elements
{
    /// <summary>A grid that builds only the cells in view (QtQuick GridView with reused delegates; docs/design/item-views.md).</summary>
    internal sealed class GridView : ItemView
    {
        public GridView() : base(ElementType.GridView) { }
        internal GridView(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.GridView, common, feedback) { }

        /// <summary>Size of every cell, in units.</summary>
        public Vector2 CellSize { get; init; } = new(1, 1);

        /// <summary>The order in which the cells fill the grid.</summary>
        public FlowDirection Flow { get; init; } = FlowDirection.LeftToRight;
    }
}
