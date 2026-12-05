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
    /// The titles beside the rows of a TableView. It follows the table it is connected to: it scrolls up and down with it and has
    /// the height of its rows. Put it in a Row beside the table.
    /// </summary>
    /// <remarks>QtQuick.Controls VerticalHeaderView with syncView, linked like HorizontalHeaderView.</remarks>
    [ProcessNode(Name = "VerticalHeaderView", Category = Categories.WidgetViews, Tags = "table, header, rows, titles")]
    [Smell(SymbolSmell.Experimental)]
    public sealed class VerticalHeaderViewNode : IDisposable
    {
        private readonly HeaderViewCore<VerticalHeaderView> _core;

        public VerticalHeaderViewNode(NodeContext nodeContext) : this(new NodeErrors(nodeContext)) { }

        internal VerticalHeaderViewNode(NodeErrors messages)
        {
            _core = new HeaderViewCore<VerticalHeaderView>(messages, static (c, p, slot) => new VerticalHeaderView(c, slot)
            {
                LinkKey = p.LinkKey,
                Count = p.Count,
                Titles = p.Titles,
            });
        }

        internal ElementNodeCore<VerticalHeaderView, HeaderViewCore<VerticalHeaderView>.Props> Core => _core.Node;

        /// <param name="table">The output of the TableView whose rows this header shows. Nothing else links it.</param>
        /// <param name="size">Size in units of the renderer's Space: the width of the header and its height (the visible part of the rows).</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="titles">The title of each row; a row without an entry has an empty one.</param>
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
            [DefaultValue("0.6, 3")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            Spread<string> titles,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
            => _core.Describe(table, true, titles, new CommonInputs(size, transform, anchor, opacity, true, debug, interaction, effect), out measuredSize, out sceneBounds);

        public void Dispose() => _core.Dispose();
    }
}
