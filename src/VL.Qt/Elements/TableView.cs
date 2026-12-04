using VL.Lib.Collections;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// A table that builds only the cells in view (QtQuick TableView with reused delegates; docs/design/item-views.md). The cells
    /// are the model of <see cref="ItemView"/> (<see cref="ItemView.RowCount"/> is the number of cells, current index and selection
    /// are cell indices); they fill <see cref="Rows"/> rows of <see cref="ColumnCount"/> cells row-major. The children are the
    /// contents of the cell slots, child i in slot i; the cell a slot shows comes as EVENT_VIEW_SLOT.
    /// </summary>
    internal sealed class TableView : ItemView
    {
        public TableView() : base(ElementType.TableView) { }
        internal TableView(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.TableView, common, feedback) { }

        /// <summary>Width of a column without an entry in <see cref="ColumnWidths"/>, in units.</summary>
        public const float DefaultColumnWidth = 1.5f;

        private static int s_nextLinkKey;

        /// <summary>A new link key, unique per process (never 0).</summary>
        internal static int NextLinkKey() => System.Threading.Interlocked.Increment(ref s_nextLinkKey);

        /// <summary>Key the header views find this table under (VIEW_LINK); unique per process, 0 = none.</summary>
        public int LinkKey { get; init; }

        /// <summary>Number of columns.</summary>
        public int ColumnCount { get; init; }

        /// <summary>Number of rows the cells fill (the last one may be partly empty); 0 without columns.</summary>
        public int Rows => ColumnCount > 0 ? (int)(((long)RowCount + ColumnCount - 1) / ColumnCount) : 0;

        /// <summary>Width of each column in units, one per column.</summary>
        public Spread<float> ColumnWidths { get; init; } = Spread<float>.Empty;

        /// <summary>Height of every row, in units.</summary>
        public float RowHeight { get; init; } = 0.4f;

        /// <summary>The cells a tap selects (SELECTION_BEHAVIOR).</summary>
        public SelectionBehavior SelectionBehavior { get; init; } = SelectionBehavior.Cell;
    }
}
