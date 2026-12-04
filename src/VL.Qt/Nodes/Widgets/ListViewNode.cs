using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Core.Import;
using VL.Core.PublicAPI;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Model;
using VL.Qt.Elements;
using VL.Qt.Wire;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// A scrollable list of Items that builds only the rows in view. The region is the row: it is patched once and runs once per
    /// row slot that Qt keeps (the rows in view plus a few), with the item, the index and the state (current, selected) of the row
    /// the slot shows. Each slot has its own state, so a Button in a row is its own Button; when a row scrolls out, Qt hands its
    /// slot to the row that scrolls in, and the slot's state goes with it: what a row changes goes back through the Item output
    /// inside the region into Items Channel. A tap or the arrow keys move the current row and select per Selection Mode; a tap
    /// or Enter activates a row. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick ListView with reused delegates (docs/design/item-views.md). A row that comes into view is empty for one
    /// frame until its content is built.</remarks>
    [ProcessNode(Name = "ListView", Category = Categories.WidgetViews, Tags = "list, items, rows, delegate, virtual, scroll")]
    [Region(SupportedBorderControlPoints = ControlPointType.Border)]
    [Smell(SymbolSmell.Experimental)]
    public sealed class ListViewNode<T> : IRegion<IListViewDelegate<T>>, IDisposable
    {
        internal readonly record struct Props(ImmutableArray<Element> Children, float RowHeight, int RowCount, int ModelVersion,
            ImmutableArray<ModelEdit> ModelEdits, ImmutableArray<int> SlotRows, int CurrentIndex, SelectionMode SelectionMode,
            Spread<int> Selection);

        // A slot without content yet (or whose row returned nothing): an empty Group keeps child i in slot i.
        private static readonly Group s_empty = new();

        private sealed class Slot
        {
            public IListViewDelegate<T>? Inlay;
            public int Row = -2;      // row Qt shows in the slot, -1 pooled, -2 no delegate
            public int Built = -1;    // row the content was built for
            public Element Content = s_empty;
            public T ChangedItem = default!; // the inlay's Item output of the last run
            public int ChangedRow = -1;      // row of that run (-1: none yet)
        }

        private readonly ElementNodeCore<ListView, Props> _node;
        private readonly List<Slot> _slots = new();
        private readonly List<(int Slot, int Row)> _records = new();
        private readonly List<ModelEdit> _edits = new();
        private readonly ListModelDiff _diff = new();
        private readonly ViewSelection _view = new();
        private readonly List<(int Row, T Item)> _changes = new();
        private readonly Dictionary<InputDescription, object?> _inputs = new();
        private readonly Dictionary<OutputDescription, object?> _outputs = new();
        private Func<IListViewDelegate<T>>? _factory;
        private Spread<T> _items = Spread<T>.Empty;
        private int _version;
        private ImmutableArray<ModelEdit> _modelEdits = ImmutableArray<ModelEdit>.Empty;
        private ImmutableArray<Element> _children = ImmutableArray<Element>.Empty;
        private ImmutableArray<int> _slotRows = ImmutableArray<int>.Empty;

        public ListViewNode(NodeContext nodeContext)
        {
            _node = new ElementNodeCore<ListView, Props>(nodeContext, Create);
        }

        internal ListViewNode(NodeErrors messages, Func<IListViewDelegate<T>> factory)
        {
            _node = new ElementNodeCore<ListView, Props>(messages, Create);
            _factory = factory;
        }

        private static readonly Func<CommonInputs, Props, FeedbackSlot, ListView> Create = static (c, p, slot) => new ListView(c, slot)
        {
            Children = p.Children,
            RowHeight = p.RowHeight,
            RowCount = p.RowCount,
            ModelVersion = p.ModelVersion,
            ModelEdits = p.ModelEdits,
            SlotRows = p.SlotRows,
            CurrentIndex = p.CurrentIndex,
            SelectionMode = p.SelectionMode,
            Selection = p.Selection,
        };

        internal ElementNodeCore<ListView, Props> Core => _node;

        /// <summary>The patch instance of each slot, in slot order (tests).</summary>
        internal IEnumerable<IListViewDelegate<T>?> Inlays
        {
            get
            {
                foreach (var s in _slots)
                    yield return s.Inlay;
            }
        }

        /// <param name="items">The rows of the list, one item each; any type. A new spread with the same items changes nothing,
        /// an inserted or removed item keeps the scroll position.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='size']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="rowHeight">Height of every row in units of the renderer's Space; the content of a row is placed in it
        /// like in a Group. 0: each row reaches down to the bottom of its content (its translation is a margin above it), known one
        /// frame after the row comes into view; the rows below may move once then.</param>
        /// <param name="currentIndex">Channel of the current row, an index into Items, -1 = none. A tap or the arrow keys write
        /// into it (author "Qt"); the patch sets it, and the list scrolls to it. A plain value or an IOBox on the pin is the start value
        /// and sets the row whenever it changes. If the patch and the user change it in the same frame, the user wins. An inserted or
        /// removed item in front of it moves it along.</param>
        /// <param name="selectionMode">What taps and keys select: None, Single (one row), Multi (a tap toggles a row) or Extended
        /// (Ctrl+tap toggles, Shift+tap selects a range).</param>
        /// <param name="selection">Channel of the selected rows, indices into Items. The user's selection is written into it (author
        /// "Qt"), the patch's is shown; the user wins in a frame with both. Inserted or removed items move it along.</param>
        /// <param name="itemsChannel">Optional channel the list writes edited items into: when the Item output inside the region
        /// changes, the list writes Items with that item replaced (author "Qt"). Connect the channel that also feeds Items.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="slotCount">Number of row slots Qt keeps, each with its own run of the region: the rows in view plus a
        /// few, independent of the number of items.</param>
        /// <param name="onActivated">Index of the row tapped (without Ctrl or Shift) or confirmed with Enter, for one frame; -1
        /// otherwise.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            Spread<T> items,
            [DefaultValue("4, 3")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(0.4f)] float rowHeight,
            [DefaultValue(null)] IChannel<int>? currentIndex,
            [DefaultValue(typeof(SelectionMode), nameof(SelectionMode.Single))] SelectionMode selectionMode,
            [DefaultValue(null)] IChannel<Spread<int>>? selection,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(null)] IChannel<Spread<T>>? itemsChannel,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            out int slotCount,
            out int onActivated,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            items ??= Spread<T>.Empty;
            TakeSlotRecords();
            int version = _version;
            UpdateModel(items);
            var edits = _version != version ? _modelEdits.AsSpan() : ReadOnlySpan<ModelEdit>.Empty;
            _view.Update(currentIndex, selection, _node.Feedback, edits, items.Count);
            BuildRows(items);
            WriteChangedItems(items, itemsChannel);
            slotCount = _slots.Count;
            onActivated = _view.Activated < items.Count ? _view.Activated : -1;
            // A list always clips: rows scroll under its edges.
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, true, debug, interaction, effect),
                new Props(_children, rowHeight, items.Count, _version, _modelEdits, _slotRows, _view.Current, selectionMode, _view.Selection),
                out measuredSize, out sceneBounds);
        }

        /// <summary>Applies the slot -> row reports of the last poll; a new slot gets its patch instance.</summary>
        private void TakeSlotRecords()
        {
            _records.Clear();
            _node.Feedback.TakeSlotRecords(_records);
            foreach (var (slot, row) in _records)
            {
                if (slot < 0)
                    continue;
                while (_slots.Count <= slot)
                    _slots.Add(new Slot());
                var s = _slots[slot];
                s.Row = row;
                if (row >= 0 && s.Inlay is null && _factory is not null)
                    s.Inlay = _factory();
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
            _modelEdits = ImmutableArray.CreateRange(_edits);
            _version++;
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
            bool changed = _children.Length != _slots.Count;
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (s.Inlay is null || s.Row < 0 || s.Row >= items.Count)
                    continue;
                int row = s.Row;
                var item = items[row];
                var content = ElementConversion.ToElement(s.Inlay.Update(item, row, row == _view.Current, _view.IsSelected(row),
                    out var changedItem)) ?? s_empty;
                if (s.ChangedRow == row && !equality.Equals(changedItem, s.ChangedItem) && !equality.Equals(changedItem, item))
                    _changes.Add((row, changedItem));
                s.ChangedItem = changedItem;
                s.ChangedRow = row;
                if (!ReferenceEquals(content, s.Content) || s.Built != s.Row)
                {
                    s.Content = content;
                    s.Built = s.Row;
                    changed = true;
                }
            }
            if (!changed)
                return;
            var children = ImmutableArray.CreateBuilder<Element>(_slots.Count);
            var rows = ImmutableArray.CreateBuilder<int>(_slots.Count);
            foreach (var s in _slots)
            {
                children.Add(s.Content);
                rows.Add(s.Built);
            }
            _children = children.MoveToImmutable();
            _slotRows = rows.MoveToImmutable();
        }

        /// <summary>Writes the items the rows changed into <paramref name="itemsChannel"/>: Items with each replaced at its index.</summary>
        private void WriteChangedItems(Spread<T> items, IChannel<Spread<T>>? itemsChannel)
        {
            if (_changes.Count == 0 || !itemsChannel.IsValid())
                return;
            var builder = new SpreadBuilder<T>(items.Count);
            foreach (var item in items)
                builder.Add(item);
            foreach (var (row, item) in _changes)
                builder[row] = item;
            itemsChannel.EnsureValue(builder.ToSpread(), author: ChannelAuthors.QtChannelAuthor);
        }

        void IRegion<IListViewDelegate<T>>.SetPatchInlayFactory(Func<IListViewDelegate<T>> patchInlayFactory) => _factory = patchInlayFactory;

        void IRegion<IListViewDelegate<T>>.AcknowledgeInput(in InputDescription description, object? outerValue) => _inputs[description] = outerValue;

        void IRegion<IListViewDelegate<T>>.RetrieveInput(in InputDescription description, IListViewDelegate<T> patchInlay, out object? innerValue)
            => _inputs.TryGetValue(description, out innerValue);

        // Border outputs: the value of the last slot that ran (a per-row output is a question of the ListView issue).
        void IRegion<IListViewDelegate<T>>.AcknowledgeOutput(in OutputDescription description, IListViewDelegate<T> patchInlay, object? innerValue)
            => _outputs[description] = innerValue;

        void IRegion<IListViewDelegate<T>>.RetrieveOutput(in OutputDescription description, out object? outerValue)
            => _outputs.TryGetValue(description, out outerValue);

        public void Dispose()
        {
            foreach (var s in _slots)
                (s.Inlay as IDisposable)?.Dispose();
            _slots.Clear();
            _node.Dispose();
        }
    }
}
