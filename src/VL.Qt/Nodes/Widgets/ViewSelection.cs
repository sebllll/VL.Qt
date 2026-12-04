using System;
using System.Collections.Generic;
using VL.Core;
using VL.Lib.Collections;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Wire;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// The way back of an item view (ListView and GridView; TreeView and TableView take it over): the Current Index and Selection
    /// channels, the user's changes from the feedback (EVENT_VALUE, EVENT_VIEW_SELECTION, EVENT_VIEW_ACTIVATED) and the rows they
    /// name moved through the model edits of the frame, as QtNative's selection model moves them. Indices refer to Items.
    /// <list type="bullet">
    /// <item>Both channels follow <see cref="ValueChannel{T}"/>: a user change is written with author "Qt", the patch's change is
    /// shown, the user wins in a frame with both. Unconnected, the view keeps its own value.</item>
    /// <item>A user change refers to the rows before this frame's edits, and so does a channel value the patch did not change
    /// this frame: both are moved through the edits (an index of a removed row is dropped) and written back with author "Qt".
    /// A value the patch set this frame refers to the new rows and stays.</item>
    /// </list>
    /// Main thread only. Allocates only in frames with a change (a user change, a new selection, an edit that moves rows).
    /// </summary>
    internal sealed class ViewSelection
    {
        private readonly ValueChannel<int> _current = new(-1);
        private readonly HashSet<int> _selected = new();
        private IChannel<Spread<int>>? _selectionChannel;
        private Spread<int> _selection = Spread<int>.Empty;
        private Spread<int>? _selectedOf;

        /// <summary>The current row, -1 = none or outside the rows (the channel keeps the patch's value).</summary>
        public int Current { get; private set; } = -1;

        /// <summary>The selected rows: the channel's value (the own value while unconnected).</summary>
        public Spread<int> Selection => _selection;

        /// <summary>The row the user activated since the last frame, -1 = none.</summary>
        public int Activated { get; private set; } = -1;

        /// <summary>
        /// Takes the user's changes from <paramref name="feedback"/> and the patch's from the channels, and moves both through
        /// <paramref name="edits"/> (the model edits of this frame, empty if none); <paramref name="count"/> is the number of rows
        /// after them. Call once per Update, after the edits are known and before <see cref="IsSelected"/>.
        /// </summary>
        public void Update(IChannel<int>? currentChannel, IChannel<Spread<int>>? selectionChannel, ElementFeedback feedback,
            ReadOnlySpan<ModelEdit> edits, int count)
        {
            int previous = _current.Value;
            int current = _current.Update(currentChannel, feedback);
            if (edits.Length > 0 && (_current.Bang || current == previous))
            {
                int moved = MoveIndex(current, edits);
                if (moved != current)
                {
                    _current.Set(moved);
                    current = moved;
                }
            }
            Current = current >= 0 && current < count ? current : -1;

            UpdateSelection(selectionChannel, feedback, edits);

            int activated = feedback.TakeActivated();
            Activated = activated >= 0 && edits.Length > 0 ? MoveIndex(activated, edits) : activated;
        }

        private void UpdateSelection(IChannel<Spread<int>>? channel, ElementFeedback feedback, ReadOnlySpan<ModelEdit> edits)
        {
            _selectionChannel = channel;
            var previous = _selection;
            bool user = false;
            if (feedback.TakeSelection() is { } rows)
            {
                // the user wins over a patch change of the same frame: written first, read back below
                _selection = rows.ToSpread();
                user = true;
                if (channel.IsValid())
                    channel.EnsureValue(_selection, author: ChannelAuthors.QtChannelAuthor);
            }
            if (channel.IsValid())
                _selection = channel.Value ?? Spread<int>.Empty;
            if (edits.Length == 0 || !(user || SpreadEquality.SameContent(_selection, previous)))
                return;
            if (MoveIndices(_selection, edits) is { } moved)
            {
                _selection = moved;
                if (channel.IsValid())
                    channel.EnsureValue(moved, author: ChannelAuthors.QtChannelAuthor);
            }
        }

        /// <summary>Returns true if <paramref name="row"/> is in <see cref="Selection"/>. No allocation unless the selection changed.</summary>
        public bool IsSelected(int row)
        {
            if (!ReferenceEquals(_selectedOf, _selection))
            {
                _selectedOf = _selection;
                _selected.Clear();
                foreach (var r in _selection)
                    _selected.Add(r);
            }
            return _selected.Contains(row);
        }

        /// <summary>Returns the index of the row at <paramref name="index"/> after <paramref name="edits"/>; -1 if the row was
        /// removed (a reset keeps the rows below the new count).</summary>
        internal static int MoveIndex(int index, ReadOnlySpan<ModelEdit> edits)
        {
            foreach (var e in edits)
            {
                if (index < 0)
                    return -1;
                switch (e.Kind)
                {
                    case Protocol.ModelEdit.Reset:
                        if (index >= e.A)
                            index = -1;
                        break;
                    case Protocol.ModelEdit.Insert:
                        if (index >= e.A)
                            index += e.B;
                        break;
                    case Protocol.ModelEdit.Remove:
                        if (index >= e.A + e.B)
                            index -= e.B;
                        else if (index >= e.A)
                            index = -1;
                        break;
                    case Protocol.ModelEdit.Move:
                        // a = from, b = to (first moved row after the move), c = count: out of the block, then into it at b.
                        if (index >= e.A && index < e.A + e.C)
                        {
                            index = index - e.A + e.B;
                        }
                        else
                        {
                            if (index >= e.A + e.C)
                                index -= e.C;
                            if (index >= e.B)
                                index += e.C;
                        }
                        break;
                }
            }
            return index;
        }

        /// <summary>Returns <paramref name="indices"/> moved through <paramref name="edits"/> without the removed rows, in their order;
        /// null if no index changed.</summary>
        internal static Spread<int>? MoveIndices(Spread<int> indices, ReadOnlySpan<ModelEdit> edits)
        {
            SpreadBuilder<int>? builder = null;
            for (int i = 0; i < indices.Count; i++)
            {
                int moved = MoveIndex(indices[i], edits);
                if (builder is null && moved == indices[i])
                    continue;
                if (builder is null)
                {
                    builder = new SpreadBuilder<int>(indices.Count);
                    for (int k = 0; k < i; k++)
                        builder.Add(indices[k]);
                }
                if (moved >= 0)
                    builder.Add(moved);
            }
            return builder?.ToSpread();
        }
    }
}
