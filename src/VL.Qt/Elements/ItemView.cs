using System.Collections.Immutable;
using VL.Lib.Collections;
using VL.Qt.Nodes;
using VL.Qt.Wire;

namespace VL.Qt.Elements
{
    /// <summary>
    /// What ListView and GridView share (docs/design/item-views.md): a view that builds only the rows or cells in view. QtNative
    /// holds only the number of rows; each delegate Qt makes is a slot, and the children are the slot contents, child i in
    /// slot i. Which row a slot shows comes as EVENT_VIEW_SLOT into <see cref="Element.Feedback"/>.
    /// </summary>
    internal abstract class ItemView : Container
    {
        protected ItemView(ElementType type) : base(type) { AutoSize = false; }
        protected ItemView(ElementType type, in CommonInputs common, FeedbackSlot feedback) : base(type, common, feedback) { AutoSize = false; }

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
