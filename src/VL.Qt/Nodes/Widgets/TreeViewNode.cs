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
using VL.Qt.Styles;
using VL.Qt.Wire;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// A scrollable tree of Items that builds only the rows in view. The tree is an outline: Items in depth-first order and one Depth
    /// per item (0 = top level, each item at most one deeper than the one before it), like a table of contents; FlattenTree makes it
    /// from a tree. A row with deeper items after it has children and an indicator that expands and collapses it. The region is the
    /// content of a row, right of the indentation and the indicator: it is patched once and runs once per row slot that Qt keeps (the
    /// rows in view plus a few), with the item, its index, its state (current, selected, expanded) and its place in the tree. All
    /// indices are indices into Items, also of rows hidden under a collapsed one. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick TreeView with reused TreeViewDelegates (docs/design/item-views.md), built like ListView. The indicator and
    /// the indentation come from the TreeViewDelegate of style VLQt. A row that comes into view is empty for one frame until its
    /// content is built.</remarks>
    [ProcessNode(Name = "TreeView", Category = Categories.WidgetViews, Tags = "tree, outline, hierarchy, folders, expand, collapse, delegate, virtual, scroll")]
    [Region(SupportedBorderControlPoints = ControlPointType.Border)]
    [Smell(SymbolSmell.Experimental)]
    public sealed class TreeViewNode<T> : IRegion<ITreeViewDelegate<T>>, IDisposable
    {
        internal readonly record struct Props(ImmutableArray<Element> Children, float RowHeight, float Indentation, int RowCount, int ModelVersion,
            ImmutableArray<ModelEdit> ModelEdits, ImmutableArray<int> ModelDepths, ImmutableArray<int> Depths, ImmutableArray<int> SlotRows,
            int CurrentIndex, SelectionMode SelectionMode, Spread<int> Selection, Spread<int> Expanded, Style? Style);

        private readonly ElementNodeCore<TreeView, Props> _node;
        private readonly ItemViewRegion<T> _region = new();
        private readonly TreeOutline _outline = new();
        private readonly IndexSetChannel _expanded = new();
        private readonly ModelEditsAction _afterModel;
        private IChannel<Spread<int>>? _expandedChannel;

        public TreeViewNode(NodeContext nodeContext)
        {
            _node = new ElementNodeCore<TreeView, Props>(nodeContext, Create);
            _afterModel = AfterModel;
            _region.RemoveSpan = _outline.SubtreeSize;
        }

        internal TreeViewNode(NodeErrors messages, Func<ITreeViewDelegate<T>> factory)
        {
            _node = new ElementNodeCore<TreeView, Props>(messages, Create);
            _afterModel = AfterModel;
            _region.RemoveSpan = _outline.SubtreeSize;
            SetFactory(factory);
        }

        private static readonly Func<CommonInputs, Props, FeedbackSlot, TreeView> Create = static (c, p, slot) => new TreeView(c, slot)
        {
            Style = p.Style,
            Children = p.Children,
            RowHeight = p.RowHeight,
            Indentation = p.Indentation,
            RowCount = p.RowCount,
            ModelVersion = p.ModelVersion,
            ModelEdits = p.ModelEdits,
            ModelDepths = p.ModelDepths,
            Depths = p.Depths,
            SlotRows = p.SlotRows,
            CurrentIndex = p.CurrentIndex,
            SelectionMode = p.SelectionMode,
            Selection = p.Selection,
            Expanded = p.Expanded,
        };

        internal ElementNodeCore<TreeView, Props> Core => _node;

        /// <summary>The patch instance of each slot, in slot order (tests).</summary>
        internal IEnumerable<ITreeViewDelegate<T>?> Inlays
        {
            get
            {
                foreach (var row in _region.Inlays)
                    yield return (row as TreeRow)?.Inlay;
            }
        }

        /// <param name="items">The rows of the tree in depth-first order, one item each; any type. A new spread with the same items changes
        /// nothing, an inserted or removed item keeps the scroll position, the expanded rows and the selection.</param>
        /// <param name="depth">Level of each item, 0 = top level; an item one deeper than the one before it is its child. A depth more than one
        /// deeper counts as one deeper, a missing one as 0.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='size']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="rowHeight">Height of every row in units of the renderer's Space; 0 = each row reaches down to the bottom of its
        /// content, one frame after it comes into view.</param>
        /// <param name="indentation">How far each level of depth moves a row to the right, in units of the renderer's Space.</param>
        /// <param name="currentIndex">Channel of the current row, an index into Items, -1 = none. A tap or the arrow keys write into it
        /// (author "Qt"); the patch sets it, and the tree scrolls to it if it is shown. A plain value or an IOBox on the pin is the start value
        /// and sets the row whenever it changes. If the patch and the user change it in the same frame, the user wins. An inserted or removed
        /// item in front of it moves it along.</param>
        /// <param name="selectionMode">What taps and keys select: None, Single (one row), Multi (a tap toggles a row) or Extended (Ctrl+tap
        /// toggles, Shift+tap selects the rows shown between).</param>
        /// <param name="selection">Channel of the selected rows, indices into Items; a row stays selected while it is hidden under a
        /// collapsed one. The user's selection is written into it (author "Qt"), the patch's is shown; the user wins in a frame with both.
        /// Inserted or removed items move it along.</param>
        /// <param name="expanded">Channel of the expanded rows, indices into Items. A tap on the indicator, Right and Left write into it
        /// (author "Qt"); the patch sets it. A row under a collapsed one keeps its state and shows it when its parent expands; a row
        /// without children is kept and expands once it has some. Inserted or removed items move it along.</param>
        /// <param name="itemsChannel">Optional channel the tree writes edited items into: when the Item output inside the region changes,
        /// the tree writes Items with that item replaced (author "Qt"). A row whose Remove output rises is taken out of it with the rows
        /// below it, if Depth Channel is connected, too. Connect the channel that also feeds Items.</param>
        /// <param name="depthChannel">Optional channel that feeds Depth: the tree takes the depths of the removed rows out of it, together
        /// with their items out of Items Channel. Without it a removal is only reported in On Removed and Items Channel stays as it is,
        /// because Items and Depth would no longer fit.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the indicator (its Indicator color and size). Unset fields come from the enclosing Group's style,
        /// else from the base style.</param>
        /// <param name="slotCount">Number of row slots Qt keeps, each with its own run of the region: the rows in view plus a few,
        /// independent of the number of items.</param>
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
            Spread<int> depth,
            [DefaultValue("4, 3")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(0.4f)] float rowHeight,
            [DefaultValue(0.2f)] float indentation,
            [DefaultValue(null)] IChannel<int>? currentIndex,
            [DefaultValue(typeof(SelectionMode), nameof(SelectionMode.Single))] SelectionMode selectionMode,
            [DefaultValue(null)] IChannel<Spread<int>>? selection,
            [DefaultValue(null)] IChannel<Spread<int>>? expanded,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(null)] IChannel<Spread<T>>? itemsChannel,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(null)] IChannel<Spread<int>>? depthChannel,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            out int slotCount,
            out int onActivated,
            [Pin(Visibility = PinVisibility.Optional)] out Spread<int> onRemoved,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            items ??= Spread<T>.Empty;
            _outline.SetDepths(depth, items.Count);
            _expandedChannel = expanded;
            _region.Update(items, currentIndex, selection, itemsChannel, _node.Feedback, _afterModel, depthChannel.IsValid());
            WriteDepths(depthChannel);
            slotCount = _region.SlotCount;
            onActivated = _region.Activated;
            onRemoved = _region.Removed;
            // A tree always clips: rows scroll under its edges.
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, true, debug, interaction, effect),
                new Props(_region.Children, rowHeight, indentation, items.Count, _outline.Version, _outline.Edits, _outline.EditDepths,
                    _outline.Depths, _region.SlotRows, _region.Current, selectionMode, _region.Selection, _expanded.Value, style),
                out measuredSize, out sceneBounds);
        }

        // A removed row and the rows below it leave Depth together with their items (Items Channel is written by the region).
        private void WriteDepths(IChannel<Spread<int>>? depthChannel)
        {
            var removed = _region.Removed;
            if (removed.Count == 0 || !depthChannel.IsValid())
                return;
            var depths = _outline.Depths;
            var builder = new SpreadBuilder<int>(depths.Length);
            int next = 0; // removed is ascending
            for (int i = 0; i < depths.Length; i++)
            {
                if (next < removed.Count && removed[next] == i)
                    next++;
                else
                    builder.Add(depths[i]);
            }
            depthChannel.EnsureValue(builder.ToSpread(), author: ChannelAuthors.QtChannelAuthor);
        }

        // Between the model edits and the rows of the frame: the tree edits from the item edits, Expanded moved through them.
        private void AfterModel(ReadOnlySpan<ModelEdit> edits)
        {
            _outline.UpdateModel(edits);
            _expanded.Update(_expandedChannel, _node.Feedback.TakeExpanded(), edits);
        }

        private void SetFactory(Func<ITreeViewDelegate<T>> factory) => _region.Factory = () => new TreeRow(factory(), this);

        void IRegion<ITreeViewDelegate<T>>.SetPatchInlayFactory(Func<ITreeViewDelegate<T>> patchInlayFactory) => SetFactory(patchInlayFactory);

        void IRegion<ITreeViewDelegate<T>>.AcknowledgeInput(in InputDescription description, object? outerValue) => _region.AcknowledgeInput(description, outerValue);

        void IRegion<ITreeViewDelegate<T>>.RetrieveInput(in InputDescription description, ITreeViewDelegate<T> patchInlay, out object? innerValue)
            => _region.RetrieveInput(description, out innerValue);

        void IRegion<ITreeViewDelegate<T>>.AcknowledgeOutput(in OutputDescription description, ITreeViewDelegate<T> patchInlay, object? innerValue)
            => _region.AcknowledgeOutput(description, innerValue);

        void IRegion<ITreeViewDelegate<T>>.RetrieveOutput(in OutputDescription description, out object? outerValue)
            => _region.RetrieveOutput(description, out outerValue);

        public void Dispose()
        {
            _region.Dispose();
            _node.Dispose();
        }

        // The patch instance of a slot as the row of the shared region: adds the place of the row in the tree.
        private sealed class TreeRow : IItemViewDelegate<T>, IDisposable
        {
            private readonly TreeViewNode<T> _tree;

            public TreeRow(ITreeViewDelegate<T> inlay, TreeViewNode<T> tree)
            {
                Inlay = inlay;
                _tree = tree;
            }

            public ITreeViewDelegate<T> Inlay { get; }

            public IElement? Update(T item, int index, bool isCurrent, bool isSelected, out T changedItem, out bool remove)
            {
                // Qt shows a row expanded only while it has children; the channel keeps the others.
                bool hasChildren = _tree._outline.HasChildren(index);
                return Inlay.Update(item, index, isCurrent, isSelected, _tree._outline.DepthOf(index),
                    hasChildren && _tree._expanded.Contains(index), hasChildren, out changedItem, out remove);
            }

            public void Dispose() => (Inlay as IDisposable)?.Dispose();
        }
    }
}
