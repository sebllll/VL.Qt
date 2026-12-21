using System;
using System.ComponentModel;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Core.Import;
using VL.Core.PublicAPI;
using VL.Model;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Qt.Elements;
using VL.Qt.Wire;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// The titles above the columns of a TableView. It follows the table it is connected to: it scrolls sideways with it and has
    /// the width of its columns. Put it in a Column above the table.
    /// </summary>
    /// <remarks>QtQuick.Controls HorizontalHeaderView with syncView. The link goes by a key the TableView carries in its element, so
    /// the header and the table need not be neighbors in the element tree (docs/design/item-views.md).</remarks>
    [ProcessNode(Name = "HorizontalHeaderView", Category = Categories.WidgetViews, Tags = "table, header, columns, titles")]
    [Smell(SymbolSmell.Experimental)]
    public sealed class HorizontalHeaderViewNode : IDisposable
    {
        private readonly HeaderViewCore<HorizontalHeaderView> _core;
        public HorizontalHeaderViewNode(NodeContext nodeContext) : this(new NodeErrors(nodeContext)) { }

        internal HorizontalHeaderViewNode(NodeErrors messages)
        {
            _core = new HeaderViewCore<HorizontalHeaderView>(messages, static (c, p, slot) => new HorizontalHeaderView(c, slot)
            {
                LinkKey = p.LinkKey,
                Count = p.Count,
                Titles = p.Titles,
            });
        }

        internal ElementNodeCore<HorizontalHeaderView, HeaderViewCore<HorizontalHeaderView>.Props> Core => _core.Node;

        /// <param name="table">The output of the TableView whose columns this header shows. Nothing else links it.</param>
        /// <param name="size">Size in units of the renderer's Space: the width of the header (the visible part of the columns) and its height.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="titles">The title of each column; a column without an entry has an empty one.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            IElement? table,
            [DefaultValue("4, 0.4")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            Spread<string> titles,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
            => _core.Describe(table, false, titles, new CommonInputs(size, transform, anchor, opacity, true, debug, interaction, effect), out measuredSize, out sceneBounds);

        public void Dispose() => _core.Dispose();
    }
}
