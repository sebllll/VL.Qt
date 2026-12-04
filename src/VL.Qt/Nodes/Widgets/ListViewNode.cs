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
using VL.Model;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// A scrollable list of Items that builds only the rows in view. The region is the row: it is patched once and runs once per
    /// row slot that Qt keeps (the rows in view plus a few), with the item and the index of the row the slot shows. Each slot has
    /// its own state, so a Button in a row is its own Button; when a row scrolls out, Qt hands its slot to the row that scrolls
    /// in, and the slot's state goes with it. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>Spike (docs/design/item-views.md): QtQuick ListView with reused delegates. A row that comes into view
    /// is empty for one frame until its content is built.</remarks>
    [ProcessNode(Name = "ListView", Category = Categories.WidgetViews, Tags = "list, items, rows, delegate, virtual, scroll")]
    [Region(SupportedBorderControlPoints = ControlPointType.Border)]
    [Smell(SymbolSmell.Experimental)]
    public sealed class ListViewNode<T> : IRegion<IListViewDelegate<T>>, IDisposable
    {
        internal readonly record struct Props(ImmutableArray<Element> Children, float RowHeight, int RowCount, int ModelVersion,
            ImmutableArray<int> ModelEdits, ImmutableArray<int> SlotRows);

        // A slot without content yet (or whose row returned nothing): an empty Group keeps child i in slot i.
        private static readonly Group s_empty = new();

        private sealed class Slot
        {
            public IListViewDelegate<T>? Inlay;
            public int Row = -2;      // row Qt shows in the slot, -1 pooled, -2 no delegate
            public int Built = -1;    // row the content was built for
            public Element Content = s_empty;
        }

        private readonly ElementNodeCore<ListView, Props> _node;
        private readonly List<Slot> _slots = new();
        private readonly List<(int Slot, int Row)> _records = new();
        private readonly List<int> _edits = new();
        private readonly Dictionary<InputDescription, object?> _inputs = new();
        private readonly Dictionary<OutputDescription, object?> _outputs = new();
        private Func<IListViewDelegate<T>>? _factory;
        private Spread<T> _items = Spread<T>.Empty;
        private int _version;
        private ImmutableArray<int> _modelEdits = ImmutableArray<int>.Empty;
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
        /// like in a Group.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="slotCount">Number of row slots Qt keeps, each with its own run of the region: the rows in view plus a
        /// few, independent of the number of items.</param>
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
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            out int slotCount,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            items ??= Spread<T>.Empty;
            TakeSlotRecords();
            UpdateModel(items);
            BuildRows(items);
            slotCount = _slots.Count;
            // A list always clips: rows scroll under its edges.
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, true, debug, interaction, effect),
                new Props(_children, rowHeight, items.Count, _version, _modelEdits, _slotRows),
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
        /// Model edits from the last items to these: the common head and tail stay, the rows between are removed and inserted
        /// (none when only their content changed: the content lives here, not in Qt). The bounded diff of the design note is
        /// left to the ListView issue.
        /// </summary>
        private void UpdateModel(Spread<T> items)
        {
            if (ReferenceEquals(items, _items))
                return;
            var old = _items;
            _items = items;
            var cmp = EqualityComparer<T>.Default;
            int n = Math.Min(old.Count, items.Count);
            int head = 0;
            while (head < n && cmp.Equals(old[head], items[head]))
                head++;
            int tail = 0;
            while (tail < n - head && cmp.Equals(old[old.Count - 1 - tail], items[items.Count - 1 - tail]))
                tail++;
            int removed = old.Count - head - tail, inserted = items.Count - head - tail;
            if (removed == inserted)
                return;
            _edits.Clear();
            if (removed > 0)
            {
                _edits.Add(2);
                _edits.Add(head);
                _edits.Add(removed);
            }
            if (inserted > 0)
            {
                _edits.Add(1);
                _edits.Add(head);
                _edits.Add(inserted);
            }
            _modelEdits = ImmutableArray.CreateRange(_edits);
            _version++;
        }

        /// <summary>Runs the patch of every slot that shows a row; children and slot rows change only when a slot's content did.</summary>
        private void BuildRows(Spread<T> items)
        {
            bool changed = _children.Length != _slots.Count;
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (s.Inlay is null || s.Row < 0 || s.Row >= items.Count)
                    continue;
                var content = ElementConversion.ToElement(s.Inlay.Update(items[s.Row], s.Row)) ?? s_empty;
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
