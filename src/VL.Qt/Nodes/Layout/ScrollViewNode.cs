using System;
using System.Collections.Generic;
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
    /// View that scrolls its content when it is larger than the view: by wheel, touch or the scroll bars. The children lie free in it
    /// like in a Group; the scrollable area is their bounding box. A scroll by the user goes into Scroll Position (author "Qt") and to
    /// Value, and Has Changed reports it. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls ScrollView with ScrollBar or ScrollIndicator, style Basic.</remarks>
    [ProcessNode(Name = "ScrollView", Category = Categories.Layout, Tags = "scroll, scrollbar, scroll indicator, viewport, overflow, container, layout")]
    [Smell(SymbolSmell.Experimental)]
    public sealed class ScrollViewNode : IDisposable
    {
        internal readonly record struct Props(ImmutableArray<Element> Children, Vector2 ScrollPosition, ScrollBarPolicy HorizontalScrollBar, ScrollBarPolicy VerticalScrollBar, ScrollBarKind ScrollBarKind, Optional<float> Padding, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<ScrollView, Props> _node;
        private readonly ChildrenInput _children;
        private readonly ValueChannel<Vector2> _value = new(Vector2.Zero, lengths: true);

        public ScrollViewNode(NodeContext nodeContext)
        {
            _node = new ElementNodeCore<ScrollView, Props>(nodeContext, Create);
            _children = new ChildrenInput(_node.Messages);
        }

        internal ScrollViewNode(NodeErrors messages)
        {
            _node = new ElementNodeCore<ScrollView, Props>(messages, Create);
            _children = new ChildrenInput(_node.Messages);
        }

        internal static readonly Func<CommonInputs, Props, FeedbackSlot, ScrollView> Create = static (c, p, slot) => new ScrollView(c, slot)
            {
                Style = p.Style,
                Children = p.Children,
                AutoSize = p.AutoSize,
                ScrollPosition = p.ScrollPosition,
                HorizontalScrollBar = p.HorizontalScrollBar,
                VerticalScrollBar = p.VerticalScrollBar,
                ScrollBarKind = p.ScrollBarKind,
                Padding = p.Padding,
                Enabled = p.Enabled,
            };

        internal ElementNodeCore<ScrollView, Props> Core => _node;
        internal ChildrenInput Children => _children;

        /// <param name="children">The content to scroll, in order; self-made widgets (IStylable) are built with the style resolved here. Unconnected inputs
        /// are skipped.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the view takes the size of its content (nothing to scroll). Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="scrollPosition">Channel of the scroll offset of the content in units (0, 0 = top left). Changes from the patch
        /// scroll the view; a scroll by the user is written into it (author "Qt"). A plain value or an IOBox on the pin is the start value
        /// and scrolls whenever it changes. Qt keeps the view inside the content. If the patch and the user change it in the same frame, the
        /// user wins.</param>
        /// <param name="horizontalScrollBar">When the bar at the bottom shows: As Needed (content wider than the view), Always On or Always Off.</param>
        /// <param name="verticalScrollBar">When the bar at the right shows: As Needed (content higher than the view), Always On or Always Off.</param>
        /// <param name="scrollBarKind">Bar: scroll bars that can be dragged. Indicator: thin marks of the position that show only while
        /// scrolling and take no input.</param>
        /// <param name="padding">Space between the edge and the content in units. Unset: the padding of the style.</param>
        /// <param name="enabled">False greys the content out; it then takes no input.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the widget; the children inherit it too. Unset fields come from the enclosing Group's style, else from
        /// the base style.</param>
        /// <param name="value">The scroll position the patch or the user asked for, in units (the channel's value). Works without a channel too.</param>
        /// <param name="hasChanged">True for one frame when the user scrolled since the last frame.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Name = "Input", PinGroupKind = PinGroupKind.Collection, PinGroupDefaultCount = 2)] Spread<IElement?> children,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(false)] bool autoSize,
            [DefaultValue("4, 3")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(null)] IChannel<Vector2>? scrollPosition,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(ScrollBarPolicy), nameof(ScrollBarPolicy.AsNeeded))] ScrollBarPolicy horizontalScrollBar,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(ScrollBarPolicy), nameof(ScrollBarPolicy.AsNeeded))] ScrollBarPolicy verticalScrollBar,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(ScrollBarKind), nameof(ScrollBarKind.Bar))] ScrollBarKind scrollBarKind,
            [Pin(Visibility = PinVisibility.Optional)] Optional<float> padding,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool clip,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            out Vector2 value,
            out bool hasChanged,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            value = _value.Update(scrollPosition, _node.Feedback);
            hasChanged = _value.Bang;
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new Props(_children.Update(children), value, horizontalScrollBar, verticalScrollBar, scrollBarKind, padding, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose()
        {
            _children.Dispose();
            _node.Dispose();
        }
    }
}
