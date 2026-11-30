using Stride.Core.Mathematics;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Places its children in the cells of a grid. Only the size of a child is used, Transform acts around the child's Anchor.
    /// Lengths in units.
    /// </summary>
    internal sealed class Grid : Container
    {
        public Grid() : base(ElementType.Grid) { }
        internal Grid(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.Grid, common, feedback) { }

        /// <summary>
        /// Column count; 0 or less = from <see cref="Rows"/> and the child count. Default 3, which QtNative sets when it makes the
        /// item (Qt's is 4).
        /// </summary>
        public int Columns { get; init; } = 3;
        /// <summary>Row count; 0 or less = from <see cref="Columns"/> and the child count.</summary>
        public int Rows { get; init; }
        public FlowDirection Direction { get; init; } = FlowDirection.LeftToRight;
        /// <summary>X: gap between columns, Y: gap between rows.</summary>
        public Vector2 Spacing { get; init; }
        /// <summary>Uniform padding on all sides.</summary>
        public float Padding { get; init; }
        /// <summary>The horizontal alignment of a child in its cell.</summary>
        public HorizontalAlignment HorizontalAlignment { get; init; } = HorizontalAlignment.Left;
        /// <summary>The vertical alignment of a child in its cell.</summary>
        public VerticalAlignment VerticalAlignment { get; init; } = VerticalAlignment.Top;
    }
}
