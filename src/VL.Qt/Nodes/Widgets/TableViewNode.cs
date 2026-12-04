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
    /// A scrollable table of Items (one row each) and Column Count columns that builds only the cells in view. The region is the
    /// cell: it is patched once and runs once per cell slot that Qt keeps (the cells in view plus a few), with the item of the row,
    /// the row, the column and the state (current, selected) of the cell the slot shows. Each slot has its own state, so a Button in
    /// a cell is its own Button; when a cell scrolls out, Qt hands its slot to the cell that scrolls in, and the slot's state goes
    /// with it: what a cell changes goes back through the Item output inside the region into Items Channel. A tap or the arrow keys
    /// move the current cell (Up and Down the row, Left and Right the column) and select rows per Selection Mode; a tap or Enter
    /// activates a row. Put a HorizontalHeaderView above and a VerticalHeaderView beside it for the titles: they follow the table
    /// when it scrolls. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick TableView with reused delegates (docs/design/item-views.md), built like ListView. A cell that comes into
    /// view is empty for one frame until its content is built.</remarks>
    [ProcessNode(Name = "TableView", Category = Categories.WidgetViews, Tags = "table, grid, columns, rows, cells, delegate, virtual, scroll")]
    [Region(SupportedBorderControlPoints = ControlPointType.Border)]
    [Smell(SymbolSmell.Experimental)]
    public sealed class TableViewNode<T> : IRegion<ITableViewDelegate<T>>, IDisposable
    {
        internal readonly record struct Props(ImmutableArray<Element> Children, int LinkKey, int ColumnCount, Spread<float> ColumnWidths, float RowHeight,
            int RowCount, int ModelVersion, ImmutableArray<ModelEdit> ModelEdits, ImmutableArray<int> SlotRows, ImmutableArray<int> SlotColumns,
            int CurrentIndex, int CurrentColumn, SelectionMode SelectionMode, Spread<int> Selection);

        private readonly ElementNodeCore<TableView, Props> _node;
        private readonly ItemViewRegion<T> _region = new();
        private readonly int _linkKey = TableView.NextLinkKey();
        private int _column = -1;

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
            SlotColumns = p.SlotColumns,
            CurrentIndex = p.CurrentIndex,
            CurrentColumn = p.CurrentColumn,
            SelectionMode = p.SelectionMode,
            Selection = p.Selection,
        };

        internal ElementNodeCore<TableView, Props> Core => _node;

        /// <summary>The patch instance of each slot, in slot order (tests).</summary>
        internal IEnumerable<ITableViewDelegate<T>?> Inlays => _region.CellInlays;

        /// <param name="items">The rows of the table, one item each; any type. A new spread with the same items changes nothing,
        /// an inserted or removed item keeps the scroll position.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='size']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="columnCount">Number of columns. The region runs once per cell, with the column in it.</param>
        /// <param name="columnWidths">The width of each column in units of the renderer's Space; a column without an entry (or with
        /// one that is not above 0) is 1.5 wide.</param>
        /// <param name="rowHeight">Height of every row in units of the renderer's Space; the content of a cell is placed in its
        /// cell like in a Group.</param>
        /// <param name="currentIndex">Channel of the current row, an index into Items, -1 = none. A tap or the arrow keys write
        /// into it (author "Qt"); the patch sets it, and the table scrolls to it. A plain value or an IOBox on the pin is the start value
        /// and sets the row whenever it changes. If the patch and the user change it in the same frame, the user wins. An inserted or
        /// removed item in front of it moves it along.</param>
        /// <param name="currentColumn">Channel of the current column, -1 = none. A tap or the Left and Right keys write into it (author
        /// "Qt"); the patch sets it, like Current Index.</param>
        /// <param name="selectionMode">What taps and keys select: None, Single (one row), Multi (a tap toggles a row) or Extended
        /// (Ctrl+tap toggles, Shift+tap selects a range). Rows are selected, not cells.</param>
        /// <param name="selection">Channel of the selected rows, indices into Items. The user's selection is written into it (author
        /// "Qt"), the patch's is shown; the user wins in a frame with both. Inserted or removed items move it along.</param>
        /// <param name="itemsChannel">Optional channel the table writes edited items into: when the Item output inside the region
        /// changes, the table writes Items with that item replaced (author "Qt"). Connect the channel that also feeds Items.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="slotCount">Number of cell slots Qt keeps, each with its own run of the region: the cells in view plus a
        /// few, independent of the number of items.</param>
        /// <param name="onActivated">Index of the row tapped (without Ctrl or Shift) or confirmed with Enter, for one frame; -1
        /// otherwise.</param>
        /// <param name="onRemoved">Indices into Items of the rows removed this frame because their delegate's Remove output rose (see Items
        /// Channel, which they are taken out of); empty if none. Use it to remove them from your own data when Items Channel is not connected.</param>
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
            [DefaultValue(null)] IChannel<int>? currentColumn,
            [DefaultValue(typeof(SelectionMode), nameof(SelectionMode.Single))] SelectionMode selectionMode,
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
            UpdateColumn(currentColumn);
            _region.Columns = columnCount;
            _region.CurrentColumn = Column(columnCount);
            _region.Update(items, currentIndex, selection, itemsChannel, _node.Feedback);
            slotCount = _region.SlotCount;
            onActivated = _region.Activated;
            onRemoved = _region.Removed;
            // A table always clips: cells scroll under its edges.
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, true, debug, interaction, effect),
                new Props(_region.Children, _linkKey, columnCount, columnWidths, rowHeight, items.Count, _region.Version, _region.ModelEdits,
                    _region.SlotRows, _region.SlotColumns, _region.Current, Column(columnCount), selectionMode, _region.Selection),
                out measuredSize, out sceneBounds);
        }

        // The current column like ValueChannel: the user's change (EVENT_VIEW_CURRENT_COLUMN) is written into the channel with author
        // "Qt" and wins over a change of the patch in the same frame; the channel is the truth while it is connected.
        private void UpdateColumn(IChannel<int>? channel)
        {
            int user = _node.Feedback.TakeCurrentColumn();
            if (user >= 0)
            {
                _column = user;
                if (channel.IsValid())
                    channel.EnsureValue(user, author: ChannelAuthors.QtChannelAuthor);
            }
            if (channel.IsValid())
                _column = channel.Value;
        }

        private int Column(int columnCount) => _column >= 0 && _column < columnCount ? _column : -1;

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
