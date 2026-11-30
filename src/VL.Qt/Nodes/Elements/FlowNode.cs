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
    /// Places its inputs side by side and starts a new line where the next one does not fit in the width (Qt Flow positioner;
    /// Direction Top To Bottom: columns that wrap at the height). Only the size of a child is used, its Transform position is
    /// ignored (Transform stays visual, around the child's Anchor); children of size 0 take no space (children with Opacity 0
    /// keep theirs). Ctrl+/Ctrl- adds/removes inputs.
    /// Lengths in units of the renderer's space (DIPTopLeft: 1 unit = 100 DIP).
    /// </summary>
    [ProcessNode(Name = "Flow", Category = Categories.Elements)]
    public sealed class FlowNode : IDisposable
    {
        internal readonly record struct Props(ImmutableArray<Element> Children, FlowDirection Direction, float Spacing, float Padding,
            HorizontalAlignment HorizontalAlignment, VerticalAlignment VerticalAlignment, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<Flow, Props> _node;
        private readonly ChildrenInput _children;

        public FlowNode(NodeContext nodeContext)
        {
            _node = new ElementNodeCore<Flow, Props>(nodeContext, Create);
            _children = new ChildrenInput(_node.Messages);
        }

        internal FlowNode(NodeErrors messages)
        {
            _node = new ElementNodeCore<Flow, Props>(messages, Create);
            _children = new ChildrenInput(_node.Messages);
        }

        internal static readonly Func<CommonInputs, Props, FeedbackSlot, Flow> Create = static (c, p, slot) => new Flow(c, slot)
            {
                Children = p.Children,
                Direction = p.Direction,
                Spacing = p.Spacing,
                Padding = p.Padding,
                HorizontalAlignment = p.HorizontalAlignment,
                VerticalAlignment = p.VerticalAlignment,
                AutoSize = p.AutoSize,
                Style = p.Style,
            };

        internal ElementNodeCore<Flow, Props> Core => _node;
        internal ChildrenInput Children => _children;

        /// <param name="children">Child elements, in the order of Direction; self-made widgets (IStylable) are built with the style resolved here.
        /// Unconnected inputs are skipped.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: the flow wraps at Size.X (Top To Bottom: at Size.Y) and takes the other side from its content (+ padding).
        /// Off: Size counts on both sides, also 0.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="direction">Left To Right fills lines from left to right and wraps at the width, Top To Bottom fills columns from top to
        /// bottom and wraps at the height.</param>
        /// <param name="spacing">Gap between children and between lines.</param>
        /// <param name="padding">Padding on all sides.</param>
        /// <param name="horizontalAlignment">Left To Right: the alignment of each line in the width. Top To Bottom: the alignment of each child in
        /// its column.</param>
        /// <param name="verticalAlignment">Left To Right: the alignment of each child in its line. Top To Bottom: the alignment of each column in
        /// the height.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='container']/param[@name='style']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='enabled']"/>
        /// <param name="measuredSize">Size the flow takes with Auto Size on (content + padding), in units (last frame).</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Name = "Input", PinGroupKind = PinGroupKind.Collection, PinGroupDefaultCount = 2)] Spread<IElement?> children,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("1, 1")] Vector2 size,
            [Pin(Visibility = PinVisibility.Optional)] Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [Pin(Visibility = PinVisibility.Optional)] FlowDirection direction,
            [Pin(Visibility = PinVisibility.Optional)] float spacing,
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
                new Props(_children.Update(children), direction, spacing, padding, horizontalAlignment, verticalAlignment, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose()
        {
            _children.Dispose();
            _node.Dispose();
        }
    }
}
