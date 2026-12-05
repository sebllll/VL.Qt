using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using VL.Lib.Collections;
using VL.Qt.Wire;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// The model of a TreeView (docs/design/item-views.md, Model): an outline, one depth per item in depth-first order. The depths are
    /// normalized (the first item at depth 0, each next at most one deeper than the one before it, missing depths 0), so a depth
    /// spread of any form gives one tree. The model edits are those of the items (<see cref="ListModelDiff"/>) with the depths of the
    /// rows they bring; a frame in which the depth of a kept row changed sends a reset with all depths instead. An unchanged depth
    /// spread costs one walk and allocates nothing.
    /// </summary>
    internal sealed class TreeOutline
    {
        private ImmutableArray<int> _depths = ImmutableArray<int>.Empty;
        private ImmutableArray<int> _previous = ImmutableArray<int>.Empty;
        private Spread<int>? _source;
        private bool _depthsChanged;
        private readonly List<int> _simulation = new();

        /// <summary>The normalized depth of every item.</summary>
        public ImmutableArray<int> Depths => _depths;

        /// <summary>Counts the model changes; <see cref="Edits"/> and <see cref="EditDepths"/> lead from version - 1 to this one.</summary>
        public int Version { get; private set; }

        /// <summary>The edits of the last model change.</summary>
        public ImmutableArray<ModelEdit> Edits { get; private set; } = ImmutableArray<ModelEdit>.Empty;

        /// <summary>The depths of the rows <see cref="Edits"/> bring, in the order of the edits.</summary>
        public ImmutableArray<int> EditDepths { get; private set; } = ImmutableArray<int>.Empty;

        /// <summary>Depth of the item at <paramref name="index"/>; 0 outside.</summary>
        public int DepthOf(int index) => (uint)index < (uint)_depths.Length ? _depths[index] : 0;

        /// <summary>Returns true if the item at <paramref name="index"/> has children: the next item is deeper.</summary>
        public bool HasChildren(int index) => (uint)(index + 1) < (uint)_depths.Length && _depths[index + 1] > _depths[index];

        /// <summary>Returns how many rows the item at <paramref name="index"/> and its subtree take: the item and the deeper items after it.</summary>
        public int SubtreeSize(int index)
        {
            if ((uint)index >= (uint)_depths.Length)
                return 1;
            int end = index + 1;
            while (end < _depths.Length && _depths[end] > _depths[index])
                end++;
            return end - index;
        }

        /// <summary>
        /// Takes the depths of this frame for <paramref name="count"/> items. Call before the model edits of the frame are known
        /// (<see cref="UpdateModel"/>); the rows read <see cref="DepthOf"/> after it.
        /// </summary>
        public void SetDepths(Spread<int>? depth, int count)
        {
            depth ??= Spread<int>.Empty;
            _depthsChanged = false;
            if (ReferenceEquals(depth, _source) && count == _depths.Length)
                return;
            _source = depth;
            if (Matches(depth, count))
                return;
            var builder = ImmutableArray.CreateBuilder<int>(count);
            int before = -1;
            for (int i = 0; i < count; i++)
            {
                before = Normalized(depth, i, before);
                builder.Add(before);
            }
            _previous = _depths;
            _depths = builder.MoveToImmutable();
            _depthsChanged = true;
        }

        private bool Matches(Spread<int> depth, int count)
        {
            if (count != _depths.Length)
                return false;
            int before = -1;
            for (int i = 0; i < count; i++)
            {
                before = Normalized(depth, i, before);
                if (before != _depths[i])
                    return false;
            }
            return true;
        }

        private static int Normalized(Spread<int> depth, int i, int before)
        {
            int d = i < depth.Count ? depth[i] : 0;
            return Math.Clamp(d, 0, before + 1);
        }

        /// <summary>
        /// The model change of the frame from <paramref name="itemEdits"/> (the edits of the items, empty if none) and the depths of
        /// <see cref="SetDepths"/>: the item edits with the depths of the rows they bring, or a reset with all depths if a kept row
        /// changed its depth or the depths changed alone.
        /// </summary>
        public void UpdateModel(ReadOnlySpan<ModelEdit> itemEdits)
        {
            if (itemEdits.Length == 0 && !_depthsChanged)
                return;
            var old = _depthsChanged ? _previous : _depths;
            if (itemEdits.Length > 0 && TryEditDepths(itemEdits, old) is { } depths)
            {
                Edits = itemEdits.ToImmutableArray();
                EditDepths = depths;
            }
            else
            {
                Edits = ImmutableArray.Create(ModelEdit.Reset(_depths.Length));
                EditDepths = _depths;
            }
            Version++;
            _depthsChanged = false;
        }

        /// <summary>
        /// Runs <paramref name="edits"/> over the old rows; returns the new depths of the rows they bring, in the order of the edits, or
        /// null if they do not lead to the new depths (a kept row changed its depth, a reset, a count that does not fit).
        /// </summary>
        private ImmutableArray<int>? TryEditDepths(ReadOnlySpan<ModelEdit> edits, ImmutableArray<int> old)
        {
            // Each row as its old index, or -1 - k for the k-th row the edits bring.
            var rows = _simulation;
            rows.Clear();
            for (int i = 0; i < old.Length; i++)
                rows.Add(i);
            int brought = 0;
            foreach (var e in edits)
            {
                switch (e.Kind)
                {
                    case Protocol.ModelEdit.Insert:
                        if (e.A < 0 || e.A > rows.Count || e.B <= 0)
                            return null;
                        for (int k = 0; k < e.B; k++)
                            rows.Insert(e.A + k, -1 - brought++);
                        break;
                    case Protocol.ModelEdit.Remove:
                        if (e.A < 0 || e.B <= 0 || e.A + e.B > rows.Count)
                            return null;
                        rows.RemoveRange(e.A, e.B);
                        break;
                    case Protocol.ModelEdit.Move:
                        if (e.A < 0 || e.C <= 0 || e.A + e.C > rows.Count || e.B < 0 || e.B + e.C > rows.Count)
                            return null;
                        var block = rows.GetRange(e.A, e.C);
                        rows.RemoveRange(e.A, e.C);
                        rows.InsertRange(e.B, block);
                        break;
                    default:
                        return null;
                }
            }
            if (rows.Count != _depths.Length)
                return null;
            var depths = new int[brought];
            for (int p = 0; p < rows.Count; p++)
            {
                int row = rows[p];
                if (row >= 0)
                {
                    if (old[row] != _depths[p])
                        return null;
                }
                else
                {
                    depths[-1 - row] = _depths[p];
                }
            }
            return ImmutableArray.Create(depths);
        }
    }
}
