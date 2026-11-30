using System;
using System.Collections.Immutable;
using System.ComponentModel;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Core.Import;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Model;
using VL.Qt.Elements;
using VL.Qt.Styles;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// Places its inputs in the cells of a grid (Qt Grid positioner): row by row (or column by column with Direction Top To
    /// Bottom), each column as wide as its widest child, each row as high as its highest child. Only the size of a child is used,
    /// its Transform position is ignored (Transform stays visual, around the child's Anchor); children of size 0 take no cell
    /// (children with Opacity 0 keep theirs). Ctrl+/Ctrl- adds/removes inputs.
    /// Lengths in units of the renderer's space (DIPTopLeft: 1 unit = 100 DIP).
    /// </summary>
    [ProcessNode(Name = "Grid", Category = Categories.Elements)]
    public sealed class GridNode : IDisposable
    {
        internal readonly record struct Props(ImmutableArray<Element> Children, int Columns, int Rows, FlowDirection Direction, Vector2 Spacing,
            float Padding, HorizontalAlignment HorizontalAlignment, VerticalAlignment VerticalAlignment, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<Grid, Props> _node;
        private readonly ChildrenInput _children;

        public GridNode(NodeContext nodeContext)
        {
            _node = new ElementNodeCore<Grid, Props>(nodeContext, Create);
            _children = new ChildrenInput(_node.Messages);
        }

        internal GridNode(NodeErrors messages)
        {
            _node = new ElementNodeCore<Grid, Props>(messages, Create);
            _children = new ChildrenInput(_node.Messages);
        }

        internal static readonly Func<CommonInputs, Props, FeedbackSlot, Grid> Create = static (c, p, slot) => new Grid(c, slot)
            {
                Children = p.Children,
                Columns = p.Columns,
                Rows = p.Rows,
                Direction = p.Direction,
                Spacing = p.Spacing,
                Padding = p.Padding,
                HorizontalAlignment = p.HorizontalAlignment,
                VerticalAlignment = p.VerticalAlignment,
                AutoSize = p.AutoSize,
                Style = p.Style,
            };

        internal ElementNodeCore<Grid, Props> Core => _node;
        internal ChildrenInput Children => _children;

        /// <param name="children">Child elements, in the order of Direction; self-made widgets (IStylable) are built with the style resolved here.
        /// Unconnected inputs are skipped.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size applies (content + padding). Off: Size counts, also 0.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="columns">Number of columns. 0: as many as Rows and the number of children need.</param>
        /// <param name="rows">Number of rows. 0: as many as Columns and the number of children need. With both 0 the children form one row.</param>
        /// <param name="direction">Left To Right fills row by row, Top To Bottom column by column.</param>
        /// <param name="spacing">X: gap between columns, Y: gap between rows.</param>
        /// <param name="padding">Padding on all sides.</param>
        /// <param name="horizontalAlignment">The horizontal alignment of a child in its cell.</param>
        /// <param name="verticalAlignment">The vertical alignment of a child in its cell.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='container']/param[@name='style']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='enabled']"/>
        /// <param name="measuredSize">Size the grid takes with Auto Size on (content + padding), in units (last frame).</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Name = "Input", PinGroupKind = PinGroupKind.Collection, PinGroupDefaultCount = 2)] Spread<IElement?> children,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("1, 1")] Vector2 size,
            [Pin(Visibility = PinVisibility.Optional)] Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(3)] int columns,
            [Pin(Visibility = PinVisibility.Optional)] int rows,
            [Pin(Visibility = PinVisibility.Optional)] FlowDirection direction,
            [Pin(Visibility = PinVisibility.Optional)] Vector2 spacing,
            [Pin(Visibility = PinVisibility.Optional)] float padding,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(HorizontalAlignment), nameof(HorizontalAlignment.Left))] HorizontalAlignment horizontalAlignment,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(VerticalAlignment), nameof(VerticalAlignment.Top))] VerticalAlignment verticalAlignment,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool clip,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect, enabled),
                new Props(_children.Update(children), columns, rows, direction, spacing, padding, horizontalAlignment, verticalAlignment, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose()
        {
            _children.Dispose();
            _node.Dispose();
        }
    }
}
