using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using VL.Core;
using VL.Core.PublicAPI;
using VL.Lib.Collections;
using VL.Lib.Reactive;
using VL.Qt.Elements;
using VL.Qt.Wire;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// What ListView, GridView and TableView share (docs/design/item-views.md): the delegate slots with their patch instances, the model
    /// edits (<see cref="ListModelDiff"/>), the way back (<see cref="ViewSelection"/>) and the plumbing of the region. A view node
    /// owns one, calls <see cref="Update"/> once per frame and reads the children, slot rows and model state for its element.
    /// </summary>
    internal sealed class ItemViewRegion<T> : IDisposable
    {
        // A slot without content yet (or whose row returned nothing): an empty Group keeps child i in slot i.
        private static readonly Group s_empty = new();

        // Runs the patch instance of a slot; the column is -1 in a list or grid.
        private delegate IElement? SlotRun(T item, int row, int column, bool isCurrent, bool isSelected, out T changedItem, out bool remove);

        private sealed class Slot
        {
            public object? Inlay;     // IItemViewDelegate<T> or ITableViewDelegate<T>
            public SlotRun? Run;
            public int Column = -1;   // table: column Qt shows in the slot (EVENT_VIEW_SLOT_COLUMN), -1 pooled or none
            public int BuiltColumn = -1; // table: column the content was built for
            public int ChangedColumn = -1;
            public int Row = -2;      // row Qt shows in the slot, -1 pooled, -2 no delegate
            public int Built = -1;    // row the content was built for
            public Element Content = s_empty;
            public T ChangedItem = default!; // the inlay's Item output of the last run
            public int ChangedRow = -1;      // row of that run (-1: none yet)
            public bool RemoveHeld;          // the Remove output was true in the last run
        }

        private readonly List<Slot> _slots = new();
        private readonly List<(int Slot, int Row)> _records = new();
        private readonly List<(int Slot, int Column)> _columnRecords = new();
        private readonly List<ModelEdit> _edits = new();
        private readonly ListModelDiff _diff = new();
        private readonly ViewSelection _view = new();
        private readonly List<(int Row, T Item)> _changes = new();
        private readonly List<int> _removeRows = new();
        private readonly Dictionary<InputDescription, object?> _inputs = new();
        private readonly Dictionary<OutputDescription, object?> _outputs = new();
        private Func<IItemViewDelegate<T>>? _factory;
        private Func<ITableViewDelegate<T>>? _cellFactory;
        private Spread<T> _items = Spread<T>.Empty;
        private Spread<int> _removed = Spread<int>.Empty;

        /// <summary>Counts the model changes; <see cref="ModelEdits"/> lead from version - 1 to this one.</summary>
        public int Version { get; private set; }

        /// <summary>The edits of the last model change.</summary>
        public ImmutableArray<ModelEdit> ModelEdits { get; private set; } = ImmutableArray<ModelEdit>.Empty;

        /// <summary>The slot contents, child i in slot i.</summary>
        public ImmutableArray<Element> Children { get; private set; } = ImmutableArray<Element>.Empty;

        /// <summary>Per slot the row its child was built for (-1 = none).</summary>
        public ImmutableArray<int> SlotRows { get; private set; } = ImmutableArray<int>.Empty;

        /// <summary>Table: per slot the column its child was built for (-1 = none).</summary>
        public ImmutableArray<int> SlotColumns { get; private set; } = ImmutableArray<int>.Empty;

        /// <summary>Table: the number of columns (a slot showing a column beyond it does not run), -1 = no columns (list, grid).</summary>
        public int Columns { get; set; } = -1;

        /// <summary>Table: the current column, -1 = none; a cell is current only in it (all of the current row while none is).</summary>
        public int CurrentColumn { get; set; } = -1;

        /// <summary>The current row, -1 = none.</summary>
        public int Current => _view.Current;

        /// <summary>The selected rows.</summary>
        public Spread<int> Selection => _view.Selection;

        /// <summary>The row the user activated this frame, -1 = none.</summary>
        public int Activated { get; private set; } = -1;

        /// <summary>The rows removed this frame through a slot's Remove output, indices into the items of the frame, ascending; empty if none.</summary>
        public Spread<int> Removed => _removed;

        /// <summary>
        /// Returns how many rows a removed row takes with it, counted from the row (at least 1): a TreeView removes the subtree. Unset: 1.
        /// </summary>
        public Func<int, int>? RemoveSpan { get; set; }

        public int SlotCount => _slots.Count;

        /// <summary>The patch instance of each slot, in slot order (tests).</summary>
        public IEnumerable<IItemViewDelegate<T>?> Inlays
        {
            get
            {
                foreach (var s in _slots)
                    yield return s.Inlay as IItemViewDelegate<T>;
            }
        }

        /// <summary>The patch instance of each slot of a table, in slot order (tests).</summary>
        public IEnumerable<ITableViewDelegate<T>?> CellInlays
        {
            get
            {
                foreach (var s in _slots)
                    yield return s.Inlay as ITableViewDelegate<T>;
            }
        }

        public Func<IItemViewDelegate<T>>? Factory
        {
            set => _factory = value;
        }

        /// <summary>The factory of a table's cells (instead of <see cref="Factory"/>).</summary>
        public Func<ITableViewDelegate<T>>? CellFactory
        {
            set => _cellFactory = value;
        }

        /// <summary>
        /// One frame: applies the slot -> row reports of the last poll (a new slot gets its patch instance), diffs the model,
        /// moves current row and selection, runs the patch of every slot that shows a row and writes edited items back.
        /// <paramref name="afterModel"/> (TreeView) runs with the frame's edits before the rows are built. A slot whose Remove output
        /// rises removes its row: the indices are in <see cref="Removed"/> and, if <paramref name="removeFromItems"/>, the rows are taken
        /// out of <paramref name="itemsChannel"/>.
        /// </summary>
        public void Update(Spread<T> items, IChannel<int>? currentIndex, IChannel<Spread<int>>? selection,
            IChannel<Spread<T>>? itemsChannel, ElementFeedback feedback, ModelEditsAction? afterModel = null,
            bool removeFromItems = true)
        {
            TakeSlotRecords(feedback);
            int version = Version;
            UpdateModel(items);
            var edits = Version != version ? ModelEdits.AsSpan() : ReadOnlySpan<ModelEdit>.Empty;
            _view.Update(currentIndex, selection, feedback, edits, items.Count);
            afterModel?.Invoke(edits);
            BuildRows(items);
            CollectRemoved(items.Count);
            WriteItems(items, itemsChannel, removeFromItems);
            Activated = _view.Activated < items.Count ? _view.Activated : -1;
        }

        private void TakeSlotRecords(ElementFeedback feedback)
        {
            _records.Clear();
            feedback.TakeSlotRecords(_records);
            _columnRecords.Clear();
            feedback.TakeSlotColumnRecords(_columnRecords);
            foreach (var (slot, column) in _columnRecords)
            {
                if (slot < 0)
                    continue;
                while (_slots.Count <= slot)
                    _slots.Add(new Slot());
                _slots[slot].Column = column;
            }
            foreach (var (slot, row) in _records)
            {
                if (slot < 0)
                    continue;
                while (_slots.Count <= slot)
                    _slots.Add(new Slot());
                var s = _slots[slot];
                s.Row = row;
                if (row >= 0 && s.Inlay is null)
                    CreateInlay(s);
            }
        }

        private void CreateInlay(Slot s)
        {
            if (_cellFactory is not null)
            {
                var cell = _cellFactory();
                s.Inlay = cell;
                s.Run = cell.Update;
            }
            else if (_factory is not null)
            {
                var inlay = _factory();
                s.Inlay = inlay;
                s.Run = (T item, int row, int column, bool isCurrent, bool isSelected, out T changed, out bool remove)
                    => inlay.Update(item, row, isCurrent, isSelected, out changed, out remove);
            }
        }

        /// <summary>
        /// Model edits from the last items to these (<see cref="ListModelDiff"/>). The same spread or a new one with the same items
        /// costs one compare and allocates nothing; edits allocate only in frames that change the rows.
        /// </summary>
        private void UpdateModel(Spread<T> items)
        {
            if (ReferenceEquals(items, _items))
                return;
            var old = _items;
            _items = items;
            if (SpreadEquality.SameContent(old, items))
                return;
            _diff.Diff(old.AsSpan(), items.AsSpan(), _edits);
            if (_edits.Count == 0)
                return;
            ModelEdits = ImmutableArray.CreateRange(_edits);
            Version++;
        }

        /// <summary>
        /// Runs the patch of every slot that shows a row; children and slot rows change only when a slot's content did. An Item
        /// output that changed since the slot's last run for the same row and differs from the row's item is an edit (an unpatched
        /// output never changes; a slot's first run for a row only sets the baseline).
        /// </summary>
        private void BuildRows(Spread<T> items)
        {
            var equality = EqualityComparer<T>.Default;
            _changes.Clear();
            _removeRows.Clear();
            bool changed = Children.Length != _slots.Count;
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (s.Run is null || s.Row < 0 || s.Row >= items.Count)
                    continue;
                if (Columns >= 0 && (s.Column < 0 || s.Column >= Columns))
                    continue;
                int row = s.Row;
                int column = Columns >= 0 ? s.Column : -1;
                var item = items[row];
                bool current = row == _view.Current && (column < 0 || CurrentColumn < 0 || column == CurrentColumn);
                var content = ElementConversion.ToElement(s.Run(item, row, column, current, _view.IsSelected(row), out var changedItem, out bool remove)) ?? s_empty;
                // Remove counts at its rising edge, per slot: while it stays true the slot may show other rows (the rows behind a
                // removed one move up, a slot is reused) without removing them.
                if (remove && !s.RemoveHeld)
                    _removeRows.Add(row);
                s.RemoveHeld = remove;
                if (s.ChangedRow == row && s.ChangedColumn == column && !equality.Equals(changedItem, s.ChangedItem) && !equality.Equals(changedItem, item))
                    _changes.Add((row, changedItem));
                s.ChangedItem = changedItem;
                s.ChangedRow = row;
                s.ChangedColumn = column;
                if (!ReferenceEquals(content, s.Content) || s.Built != s.Row || s.BuiltColumn != column)
                {
                    s.Content = content;
                    s.Built = s.Row;
                    s.BuiltColumn = column;
                    changed = true;
                }
            }
            if (!changed)
                return;
            var children = ImmutableArray.CreateBuilder<Element>(_slots.Count);
            var rows = ImmutableArray.CreateBuilder<int>(_slots.Count);
            var columns = Columns >= 0 ? ImmutableArray.CreateBuilder<int>(_slots.Count) : null;
            foreach (var s in _slots)
            {
                children.Add(s.Content);
                rows.Add(s.Built);
                columns?.Add(s.BuiltColumn);
            }
            Children = children.MoveToImmutable();
            SlotRows = rows.MoveToImmutable();
            if (columns is not null)
                SlotColumns = columns.MoveToImmutable();
        }

        /// <summary>Turns the rows whose Remove rose this frame into <see cref="Removed"/>: ascending, without doubles (the cells of
        /// a row), with the rows <see cref="RemoveSpan"/> adds. Allocates only in a frame with a removal.</summary>
        private void CollectRemoved(int count)
        {
            if (_removeRows.Count == 0)
            {
                if (_removed.Count > 0)
                    _removed = Spread<int>.Empty;
                return;
            }
            var rows = new SortedSet<int>();
            foreach (var row in _removeRows)
            {
                int span = Math.Max(RemoveSpan?.Invoke(row) ?? 1, 1);
                for (int i = row; i < Math.Min(row + span, count); i++)
                    rows.Add(i);
            }
            var builder = new SpreadBuilder<int>(rows.Count);
            foreach (var row in rows)
                builder.Add(row);
            _removed = builder.ToSpread();
        }

        /// <summary>Writes the items the rows changed and without the removed rows into <paramref name="itemsChannel"/>: Items with each
        /// changed item replaced at its index.</summary>
        private void WriteItems(Spread<T> items, IChannel<Spread<T>>? itemsChannel, bool removeFromItems)
        {
            bool remove = removeFromItems && _removed.Count > 0;
            if ((_changes.Count == 0 && !remove) || !itemsChannel.IsValid())
                return;
            var kept = new T[items.Count];
            for (int i = 0; i < kept.Length; i++)
                kept[i] = items[i];
            foreach (var (row, item) in _changes)
                kept[row] = item;
            var builder = new SpreadBuilder<T>(kept.Length);
            int next = 0; // _removed is ascending
            for (int i = 0; i < kept.Length; i++)
            {
                if (remove && next < _removed.Count && _removed[next] == i)
                    next++;
                else
                    builder.Add(kept[i]);
            }
            itemsChannel.EnsureValue(builder.ToSpread(), author: ChannelAuthors.QtChannelAuthor);
        }

        // The border of the region: inputs go in as the outer values, outputs come out as the value of the last slot that ran (a
        // per-row output is a question of the ListView issue).
        public void AcknowledgeInput(in InputDescription description, object? outerValue) => _inputs[description] = outerValue;

        public void RetrieveInput(in InputDescription description, out object? innerValue) => _inputs.TryGetValue(description, out innerValue);

        public void AcknowledgeOutput(in OutputDescription description, object? innerValue) => _outputs[description] = innerValue;

        public void RetrieveOutput(in OutputDescription description, out object? outerValue) => _outputs.TryGetValue(description, out outerValue);

        public void Dispose()
        {
            foreach (var s in _slots)
                (s.Inlay as IDisposable)?.Dispose();
            _slots.Clear();
        }
    }
}
