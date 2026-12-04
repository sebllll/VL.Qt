using System.Collections.Immutable;
using VL.Lib.Collections;
using VL.Qt.Nodes;
using VL.Qt.Wire;

namespace VL.Qt.Elements
{
    /// <summary>
    /// A list that builds only the rows in view (QtQuick ListView with reused delegates; docs/design/item-views.md).
    /// QtNative holds only the number of rows; each delegate Qt makes is a slot, and the children are the slot contents, child i in
    /// slot i. Which row a slot shows comes as EVENT_VIEW_SLOT into <see cref="Element.Feedback"/>.
    /// </summary>
    internal sealed class ListView : Container
    {
        public ListView() : base(ElementType.ListView) { AutoSize = false; }
        internal ListView(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.ListView, common, feedback) { AutoSize = false; }

        /// <summary>Height of every row, in units; 0 = each row reaches down to the bottom of its content.</summary>
        public float RowHeight { get; init; } = 0.4f;

        /// <summary>Number of rows of the model.</summary>
        public int RowCount { get; init; }

        /// <summary>Counts the model changes of the node; <see cref="ModelEdits"/> lead from version - 1 to this one.</summary>
        public int ModelVersion { get; init; }

        /// <summary>The edits from the model of <see cref="ModelVersion"/> - 1 to this one (SET_MODEL).</summary>
        public ImmutableArray<ModelEdit> ModelEdits { get; init; } = ImmutableArray<ModelEdit>.Empty;

        /// <summary>Per slot the row its child was built for (-1 = none).</summary>
        public ImmutableArray<int> SlotRows { get; init; } = ImmutableArray<int>.Empty;

        /// <summary>The current row, -1 = none (VALUE).</summary>
        public int CurrentIndex { get; init; } = -1;

        /// <summary>What taps and keys select.</summary>
        public SelectionMode SelectionMode { get; init; } = SelectionMode.Single;

        /// <summary>The selected rows (SELECTION).</summary>
        public Spread<int> Selection { get; init; } = Spread<int>.Empty;
    }
}
