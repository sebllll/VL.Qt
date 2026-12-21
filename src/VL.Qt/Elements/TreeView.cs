using System.Collections.Immutable;
using VL.Lib.Collections;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// A tree that builds only the rows in view (QtQuick TreeView with reused TreeViewDelegates; docs/design/item-views.md). The
    /// model is an outline: one depth per item, depth-first; rows are indices into it, also while a row is hidden under a collapsed
    /// one.
    /// </summary>
    internal sealed class TreeView : ItemView
    {
        public TreeView() : base(ElementType.TreeView) { }
        internal TreeView(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.TreeView, common, feedback) { }

        /// <summary>Height of every row, in units; 0 = each row reaches down to the bottom of its content.</summary>
        public float RowHeight { get; init; } = 0.4f;

        /// <summary>Indentation of each level of depth, in units.</summary>
        public float Indentation { get; init; } = 0.2f;

        /// <summary>The depth of every row (the outline), for a reset of the model.</summary>
        public ImmutableArray<int> Depths { get; init; } = ImmutableArray<int>.Empty;

        /// <summary>The depths of the rows <see cref="ItemView.ModelEdits"/> bring (INSERT and RESET, in the order of the edits).</summary>
        public ImmutableArray<int> ModelDepths { get; init; } = ImmutableArray<int>.Empty;

        /// <summary>The expanded rows (EXPANDED).</summary>
        public Spread<int> Expanded { get; init; } = Spread<int>.Empty;
    }
}
