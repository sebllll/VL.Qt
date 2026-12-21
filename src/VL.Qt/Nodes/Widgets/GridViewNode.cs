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
    /// A scrollable grid of Items that builds only the cells in view. The region is the cell: it is patched once and runs once per
    /// cell slot that Qt keeps (the cells in view plus a few), with the item, the index and the state (current, selected) of the
    /// cell the slot shows. Each slot has its own state, so a Button in a cell is its own Button; when a cell scrolls out, Qt hands
    /// its slot to the cell that scrolls in, and the slot's state goes with it: what a cell changes goes back through the Item
    /// output inside the region into Items Channel. A tap or the arrow keys (in all four directions) move the current cell and
    /// select per Selection Mode; a tap or Enter activates a cell. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick GridView with reused delegates (docs/design/item-views.md), built like ListView. A cell that comes into
    /// view is empty for one frame until its content is built.</remarks>
    [ProcessNode(Name = "GridView", Category = Categories.WidgetViews, Tags = "grid, items, cells, tiles, delegate, virtual, scroll")]
    [Region(SupportedBorderControlPoints = ControlPointType.Border)]
    [Smell(SymbolSmell.Experimental)]
    public sealed class GridViewNode<T> : IRegion<IItemViewDelegate<T>>, IDisposable
    {
        internal readonly record struct Props(ImmutableArray<Element> Children, Vector2 CellSize, FlowDirection Flow, int RowCount, int ModelVersion,
            ImmutableArray<ModelEdit> ModelEdits, ImmutableArray<int> SlotRows, int CurrentIndex, SelectionMode SelectionMode,
            Spread<int> Selection);

        private readonly ElementNodeCore<GridView, Props> _node;
        private readonly ItemViewRegion<T> _region = new();

        public GridViewNode(NodeContext nodeContext)
        {
            _node = new ElementNodeCore<GridView, Props>(nodeContext, Create);
        }

        internal GridViewNode(NodeErrors messages, Func<IItemViewDelegate<T>> factory)
        {
            _node = new ElementNodeCore<GridView, Props>(messages, Create);
            _region.Factory = factory;
        }

        private static readonly Func<CommonInputs, Props, FeedbackSlot, GridView> Create = static (c, p, slot) => new GridView(c, slot)
        {
            Children = p.Children,
            CellSize = p.CellSize,
            Flow = p.Flow,
            RowCount = p.RowCount,
            ModelVersion = p.ModelVersion,
            ModelEdits = p.ModelEdits,
            SlotRows = p.SlotRows,
            CurrentIndex = p.CurrentIndex,
            SelectionMode = p.SelectionMode,
            Selection = p.Selection,
        };

        internal ElementNodeCore<GridView, Props> Core => _node;

        /// <summary>The patch instance of each slot, in slot order (tests).</summary>
        internal IEnumerable<IItemViewDelegate<T>?> Inlays => _region.Inlays;

        /// <param name="items">The cells of the grid, one item each; any type. A new spread with the same items changes nothing,
        /// an inserted or removed item keeps the scroll position.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='size']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="cellSize">Size of every cell in units of the renderer's Space; the content of a cell is placed in it like
        /// in a Group.</param>
        /// <param name="flow">The order of the cells: LeftToRight fills a row, then the next one below, and scrolls down; TopToBottom
        /// fills a column, then the next one to the right, and scrolls sideways.</param>
        /// <param name="currentIndex">Channel of the current cell, an index into Items, -1 = none. A tap or the arrow keys write
        /// into it (author "Qt"); the patch sets it, and the grid scrolls to it. A plain value or an IOBox on the pin is the start value
        /// and sets the cell whenever it changes. If the patch and the user change it in the same frame, the user wins. An inserted or
        /// removed item in front of it moves it along.</param>
        /// <param name="selectionMode">What taps and keys select: None, Single (one cell), Multi (a tap toggles a cell) or Extended
        /// (Ctrl+tap toggles, Shift+tap selects a range).</param>
        /// <param name="selection">Channel of the selected cells, indices into Items. The user's selection is written into it (author
        /// "Qt"), the patch's is shown; the user wins in a frame with both. Inserted or removed items move it along.</param>
        /// <param name="itemsChannel">Optional channel the grid writes edited items into: when the Item output inside the region
        /// changes, the grid writes Items with that item replaced (author "Qt"). Connect the channel that also feeds Items.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="slotCount">Number of cell slots Qt keeps, each with its own run of the region: the cells in view plus a
        /// few, independent of the number of items.</param>
        /// <param name="onActivated">Index of the cell tapped (without Ctrl or Shift) or confirmed with Enter, for one frame; -1
        /// otherwise.</param>
        /// <param name="onRemoved">Indices into Items of the cells removed this frame because their delegate's Remove output rose (see Items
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
            [DefaultValue("1, 1")] Vector2 cellSize,
            [DefaultValue(typeof(FlowDirection), nameof(FlowDirection.LeftToRight))] FlowDirection flow,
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
            [Pin(Visibility = PinVisibility.Optional)] out Spread<int> onRemoved,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            items ??= Spread<T>.Empty;
            _region.Update(items, currentIndex, selection, itemsChannel, _node.Feedback);
            slotCount = _region.SlotCount;
            onActivated = _region.Activated;
            onRemoved = _region.Removed;
            // A grid always clips: cells scroll under its edges.
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, true, debug, interaction, effect),
                new Props(_region.Children, cellSize, flow, items.Count, _region.Version, _region.ModelEdits, _region.SlotRows, _region.Current, selectionMode, _region.Selection),
                out measuredSize, out sceneBounds);
        }

        void IRegion<IItemViewDelegate<T>>.SetPatchInlayFactory(Func<IItemViewDelegate<T>> patchInlayFactory) => _region.Factory = patchInlayFactory;

        void IRegion<IItemViewDelegate<T>>.AcknowledgeInput(in InputDescription description, object? outerValue) => _region.AcknowledgeInput(description, outerValue);

        void IRegion<IItemViewDelegate<T>>.RetrieveInput(in InputDescription description, IItemViewDelegate<T> patchInlay, out object? innerValue)
            => _region.RetrieveInput(description, out innerValue);

        void IRegion<IItemViewDelegate<T>>.AcknowledgeOutput(in OutputDescription description, IItemViewDelegate<T> patchInlay, object? innerValue)
            => _region.AcknowledgeOutput(description, innerValue);

        void IRegion<IItemViewDelegate<T>>.RetrieveOutput(in OutputDescription description, out object? outerValue)
            => _region.RetrieveOutput(description, out outerValue);

        public void Dispose()
        {
            _region.Dispose();
            _node.Dispose();
        }
    }
}
