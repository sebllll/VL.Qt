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
    public sealed class ListViewNode<T> : IRegion<IItemViewDelegate<T>>, IDisposable
    {
        internal readonly record struct Props(ImmutableArray<Element> Children, float RowHeight, int RowCount, int ModelVersion,
            ImmutableArray<ModelEdit> ModelEdits, ImmutableArray<int> SlotRows, int CurrentIndex, SelectionMode SelectionMode,
            Spread<int> Selection);

        private readonly ElementNodeCore<ListView, Props> _node;
        private readonly ItemViewRegion<T> _region = new();

        public ListViewNode(NodeContext nodeContext)
        {
            _node = new ElementNodeCore<ListView, Props>(nodeContext, Create);
        }

        internal ListViewNode(NodeErrors messages, Func<IItemViewDelegate<T>> factory)
        {
            _node = new ElementNodeCore<ListView, Props>(messages, Create);
            _region.Factory = factory;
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
        internal IEnumerable<IItemViewDelegate<T>?> Inlays => _region.Inlays;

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
            [Pin(Visibility = PinVisibility.Optional)] out Spread<int> onRemoved,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            items ??= Spread<T>.Empty;
            _region.Update(items, currentIndex, selection, itemsChannel, _node.Feedback);
            slotCount = _region.SlotCount;
            onActivated = _region.Activated;
            onRemoved = _region.Removed;
            // A list always clips: rows scroll under its edges.
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, true, debug, interaction, effect),
                new Props(_region.Children, rowHeight, items.Count, _region.Version, _region.ModelEdits, _region.SlotRows, _region.Current, selectionMode, _region.Selection),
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
