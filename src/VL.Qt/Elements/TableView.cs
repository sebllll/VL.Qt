using System.Collections.Immutable;
using VL.Lib.Collections;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// A table that builds only the cells in view (QtQuick TableView with reused delegates; docs/design/item-views.md). The rows
    /// are the model of <see cref="ItemView"/>; the children are the contents of the cell slots, child i in slot i, and a slot
    /// shows a cell (row, column): its row comes as EVENT_VIEW_SLOT, its column as EVENT_VIEW_SLOT_COLUMN.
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

        /// <summary>Width of each column in units, one per column.</summary>
        public Spread<float> ColumnWidths { get; init; } = Spread<float>.Empty;

        /// <summary>Height of every row, in units.</summary>
        public float RowHeight { get; init; } = 0.4f;

        /// <summary>The current column, -1 = none (CURRENT_COLUMN).</summary>
        public int CurrentColumn { get; init; } = -1;

        /// <summary>Per slot the column its child was built for (-1 = none).</summary>
        public ImmutableArray<int> SlotColumns { get; init; } = ImmutableArray<int>.Empty;
    }
}
