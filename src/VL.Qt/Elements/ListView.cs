using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>A list that builds only the rows in view (QtQuick ListView with reused delegates; docs/design/item-views.md).</summary>
    internal sealed class ListView : ItemView
    {
        public ListView() : base(ElementType.ListView) { }
        internal ListView(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.ListView, common, feedback) { }

        /// <summary>Height of every row, in units; 0 = each row reaches down to the bottom of its content.</summary>
        public float RowHeight { get; init; } = 0.4f;
    }
}
