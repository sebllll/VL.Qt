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
    /// A scrollable table whose cells show the Items, one item per cell, row by row in Column Count columns (like a GridSpread: item
    /// i is in row i / Column Count and column i % Column Count; the last row may be partly empty). It builds only the cells in view.
    /// The region is the cell: it is patched once and runs once per cell slot that Qt keeps (the cells in view plus a few), with the
    /// item, index, row, column and state (current, selected) of the cell the slot shows. Each slot has its own state, so a Button in
    /// a cell is its own Button; when a cell scrolls out, Qt hands its slot to the cell that scrolls in, and the slot's state goes
    /// with it: what a cell changes goes back through the Item output inside the region into Items Channel. A tap or the arrow keys
    /// move the current cell and select the cells of Selection Behavior per Selection Mode; a tap or Enter activates a cell. Remove
    /// in a cell removes its whole row. Put a HorizontalHeaderView above and a VerticalHeaderView beside it for the titles: they
    /// follow the table when it scrolls. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick TableView with reused delegates (docs/design/item-views.md), built like ListView. A cell that comes into
    /// view is empty for one frame until its content is built.</remarks>
    [ProcessNode(Name = "TableView", Category = Categories.WidgetViews, Tags = "table, grid, columns, rows, cells, delegate, virtual, scroll")]
    [Region(SupportedBorderControlPoints = ControlPointType.Border)]
    [Smell(SymbolSmell.Experimental)]
    public sealed class TableViewNode<T> : IRegion<ITableViewDelegate<T>>, IDisposable
    {
        internal readonly record struct Props(ImmutableArray<Element> Children, int LinkKey, int ColumnCount, Spread<float> ColumnWidths, float RowHeight,
            int RowCount, int ModelVersion, ImmutableArray<ModelEdit> ModelEdits, ImmutableArray<int> SlotRows,
            int CurrentIndex, SelectionMode SelectionMode, SelectionBehavior SelectionBehavior, Spread<int> Selection);

        private readonly ElementNodeCore<TableView, Props> _node;
        private readonly ItemViewRegion<T> _region = new();
        private readonly int _linkKey = TableView.NextLinkKey();

        public TableViewNode(NodeContext nodeContext)
        {
            _node = new ElementNodeCore<TableView, Props>(nodeContext, Create);
        }

        internal TableViewNode(NodeErrors messages, Func<ITableViewDelegate<T>> factory)
        {
            _node = new ElementNodeCore<TableView, Props>(messages, Create);
            _region.CellFactory = factory;
        }

        private static readonly Func<CommonInputs, Props, FeedbackSlot, TableView> Create = static (c, p, slot) => new TableView(c, slot)
        {
            Children = p.Children,
            LinkKey = p.LinkKey,
            ColumnCount = p.ColumnCount,
            ColumnWidths = p.ColumnWidths,
            RowHeight = p.RowHeight,
            RowCount = p.RowCount,
            ModelVersion = p.ModelVersion,
            ModelEdits = p.ModelEdits,
            SlotRows = p.SlotRows,
            CurrentIndex = p.CurrentIndex,
            SelectionMode = p.SelectionMode,
            SelectionBehavior = p.SelectionBehavior,
            Selection = p.Selection,
        };

        internal ElementNodeCore<TableView, Props> Core => _node;

        /// <summary>The patch instance of each slot, in slot order (tests).</summary>
        internal IEnumerable<ITableViewDelegate<T>?> Inlays => _region.CellInlays;

        /// <param name="items">The cells of the table, one item each, row by row; any type. A new spread with the same items changes
        /// nothing.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='size']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="columnCount">Number of columns the items fill row by row; the number of rows follows from it.</param>
        /// <param name="columnWidths">The width of each column in units of the renderer's Space; a column without an entry (or with
        /// one that is not above 0) is 1.5 wide.</param>
        /// <param name="rowHeight">Height of every row in units of the renderer's Space; the content of a cell is placed in its
        /// cell like in a Group.</param>
        /// <param name="currentIndex">Channel of the current cell, an index into Items, -1 = none. A tap or the arrow keys (Left and
        /// Right inside the row, Up and Down by a row) write into it (author "Qt"); the patch sets it, and the table scrolls to it. A
        /// plain value or an IOBox on the pin is the start value and sets the cell whenever it changes. If the patch and the user change
        /// it in the same frame, the user wins. An inserted or removed item in front of it moves it along.</param>
        /// <param name="selectionMode">How a tap combines the cells of Selection Behavior with the selection: None, Single (only
        /// them), Multi (a tap toggles them) or Extended (Ctrl+tap toggles, Shift+tap selects a range).</param>
        /// <param name="selectionBehavior">What a tap on a cell selects: the Cell, all cells of its Row, all cells of its Column;
        /// the flags combine (Row | Column selects a cross).</param>
        /// <param name="selection">Channel of the selected cells, indices into Items. The user's selection is written into it (author
        /// "Qt"), the patch's is shown; the user wins in a frame with both. Inserted or removed items move it along.</param>
        /// <param name="itemsChannel">Optional channel the table writes edited items into: when the Item output inside the region
        /// changes, the table writes Items with that item replaced (author "Qt"). Connect the channel that also feeds Items.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="slotCount">Number of cell slots Qt keeps, each with its own run of the region: the cells in view plus a
        /// few, independent of the number of items.</param>
        /// <param name="onActivated">Index of the cell tapped (without Ctrl or Shift) or confirmed with Enter, for one frame; -1
        /// otherwise.</param>
        /// <param name="onRemoved">Indices into Items of the cells removed this frame: all cells of each row in which a cell's Remove
        /// output rose (see Items Channel, which they are taken out of, so the table stays rectangular); empty if none. Use it to remove
        /// them from your own data when Items Channel is not connected.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            Spread<T> items,
            [DefaultValue("4, 3")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(3)] int columnCount,
            Spread<float> columnWidths,
            [DefaultValue(0.4f)] float rowHeight,
            [DefaultValue(null)] IChannel<int>? currentIndex,
            [DefaultValue(typeof(SelectionMode), nameof(SelectionMode.Single))] SelectionMode selectionMode,
            [DefaultValue(typeof(SelectionBehavior), nameof(SelectionBehavior.Cell))] SelectionBehavior selectionBehavior,
            [DefaultValue(null)] IChannel<Spread<int>>? selection,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(null)] IChannel<Spread<T>>? itemsChannel,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            out int slotCount,
            out int onActivated,
            [Pin(Visibility = PinVisibility.Optional)] out Spread<int> onRemoved,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            items ??= Spread<T>.Empty;
            columnWidths ??= Spread<float>.Empty;
            columnCount = Math.Max(columnCount, 0);
            _region.Columns = columnCount;
            _region.Update(items, currentIndex, selection, itemsChannel, _node.Feedback);
            slotCount = _region.SlotCount;
            onActivated = _region.Activated;
            onRemoved = _region.Removed;
            // A table always clips: cells scroll under its edges.
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, true, debug, interaction, effect),
                new Props(_region.Children, _linkKey, columnCount, columnWidths, rowHeight, items.Count, _region.Version, _region.ModelEdits,
                    _region.SlotRows, _region.Current, selectionMode, selectionBehavior, _region.Selection),
                out measuredSize, out sceneBounds);
        }

        void IRegion<ITableViewDelegate<T>>.SetPatchInlayFactory(Func<ITableViewDelegate<T>> patchInlayFactory) => _region.CellFactory = patchInlayFactory;

        void IRegion<ITableViewDelegate<T>>.AcknowledgeInput(in InputDescription description, object? outerValue) => _region.AcknowledgeInput(description, outerValue);

        void IRegion<ITableViewDelegate<T>>.RetrieveInput(in InputDescription description, ITableViewDelegate<T> patchInlay, out object? innerValue)
            => _region.RetrieveInput(description, out innerValue);

        void IRegion<ITableViewDelegate<T>>.AcknowledgeOutput(in OutputDescription description, ITableViewDelegate<T> patchInlay, object? innerValue)
            => _region.AcknowledgeOutput(description, innerValue);

        void IRegion<ITableViewDelegate<T>>.RetrieveOutput(in OutputDescription description, out object? outerValue)
            => _region.RetrieveOutput(description, out outerValue);

        public void Dispose()
        {
            _region.Dispose();
            _node.Dispose();
        }
    }
}
