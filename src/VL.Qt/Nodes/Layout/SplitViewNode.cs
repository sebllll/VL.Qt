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
    /// Panes side by side with handles between them that the user drags to share the space. Each child is a pane. A handle drag
    /// writes the size of every pane into Sizes (author "Qt") and to Value, and Has Changed reports it. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls SplitView, style Basic.</remarks>
    [ProcessNode(Name = "SplitView", Category = Categories.Layout, Tags = "split, splitter, panes, divider, resize, container, layout")]
    [Smell(SymbolSmell.Experimental)]
    public sealed class SplitViewNode : IDisposable
    {
        internal readonly record struct Props(ImmutableArray<Element> Children, SplitOrientation Orientation, Spread<float> Sizes, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<SplitView, Props> _node;
        private readonly ChildrenInput _children;
        private readonly ValueChannel<Spread<float>> _value = new(Spread<float>.Empty, lengths: true);

        public SplitViewNode(NodeContext nodeContext)
        {
            _node = new ElementNodeCore<SplitView, Props>(nodeContext, Create);
            _children = new ChildrenInput(_node.Messages);
        }

        internal SplitViewNode(NodeErrors messages)
        {
            _node = new ElementNodeCore<SplitView, Props>(messages, Create);
            _children = new ChildrenInput(_node.Messages);
        }

        internal static readonly Func<CommonInputs, Props, FeedbackSlot, SplitView> Create = static (c, p, slot) => new SplitView(c, slot)
            {
                Style = p.Style,
                Children = p.Children,
                AutoSize = p.AutoSize,
                Orientation = p.Orientation,
                Sizes = p.Sizes,
                Enabled = p.Enabled,
            };

        internal ElementNodeCore<SplitView, Props> Core => _node;
        internal ChildrenInput Children => _children;

        /// <param name="children">The panes, one element each (a Group for a pane of several), in order; self-made widgets (IStylable)
        /// are built with the style resolved here. Unconnected inputs are skipped.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the view takes the size of its panes side by side. Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="orientation">Horizontal: the panes lie side by side. Vertical: one below the other.</param>
        /// <param name="sizes">Channel of the size of each pane along Orientation in units, in child order. Changes from the patch resize the
        /// panes; a handle drag writes the sizes of all panes into it (author "Qt"). A missing entry or one of 0 or less leaves that pane to
        /// Qt (its own size; the last pane fills the rest); empty leaves all to Qt. If the patch and the user change it in the same frame,
        /// the user wins.</param>
        /// <param name="enabled">False greys the content out; it then takes no input.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the widget; the children inherit it too. Unset fields come from the enclosing Group's style, else from
        /// the base style.</param>
        /// <param name="value">The sizes the patch or the user asked for, in units (the channel's value). Works without a channel too.</param>
        /// <param name="hasChanged">True for one frame when the user dragged a handle since the last frame.</param>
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
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(SplitOrientation), nameof(SplitOrientation.Horizontal))] SplitOrientation orientation,
            [DefaultValue(null)] IChannel<Spread<float>>? sizes,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool clip,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            out Spread<float> value,
            out bool hasChanged,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            value = _value.Update(sizes, _node.Feedback);
            hasChanged = _value.Bang;
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new Props(_children.Update(children), orientation, value, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose()
        {
            _children.Dispose();
            _node.Dispose();
        }
    }
}
