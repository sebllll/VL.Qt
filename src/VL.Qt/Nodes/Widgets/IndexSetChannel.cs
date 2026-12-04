using System;
using System.Collections.Generic;
using VL.Lib.Collections;
using VL.Lib.Reactive;
using VL.Qt.Wire;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// A set of indices into Items in a channel, as an item view keeps its selection and a TreeView its expanded rows: the user's change
    /// from the feedback is written with author "Qt", the patch's change is shown, the user wins in a frame with both. A user change and
    /// a value the patch did not change this frame refer to the rows before the frame's edits and are moved through them (an index of a
    /// removed row is dropped) and written back; a value the patch set this frame refers to the new rows and stays. Unconnected, the set
    /// keeps its own value. Main thread only; allocates only in frames with a change.
    /// </summary>
    internal sealed class IndexSetChannel
    {
        private readonly HashSet<int> _set = new();
        private Spread<int> _value = Spread<int>.Empty;
        private Spread<int>? _setOf;

        /// <summary>The indices: the channel's value (the own value while unconnected).</summary>
        public Spread<int> Value => _value;

        /// <summary>
        /// Takes <paramref name="user"/> (the user's change since the last frame, null if none) and the patch's value from
        /// <paramref name="channel"/>, and moves them through <paramref name="edits"/> (the model edits of this frame, empty if none).
        /// </summary>
        public void Update(IChannel<Spread<int>>? channel, int[]? user, ReadOnlySpan<ModelEdit> edits)
        {
            var previous = _value;
            if (user is not null)
            {
                // the user wins over a patch change of the same frame: written first, read back below
                _value = user.ToSpread();
                if (channel.IsValid())
                    channel.EnsureValue(_value, author: ChannelAuthors.QtChannelAuthor);
            }
            if (channel.IsValid())
                _value = channel.Value ?? Spread<int>.Empty;
            if (edits.Length == 0 || !(user is not null || SpreadEquality.SameContent(_value, previous)))
                return;
            if (ViewSelection.MoveIndices(_value, edits) is { } moved)
            {
                _value = moved;
                if (channel.IsValid())
                    channel.EnsureValue(moved, author: ChannelAuthors.QtChannelAuthor);
            }
        }

        /// <summary>Returns true if <paramref name="index"/> is in <see cref="Value"/>. No allocation unless the value changed.</summary>
        public bool Contains(int index)
        {
            if (!ReferenceEquals(_setOf, _value))
            {
                _setOf = _value;
                _set.Clear();
                foreach (var i in _value)
                    _set.Add(i);
            }
            return _set.Contains(index);
        }
    }
}
