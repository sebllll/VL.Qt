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
    /// Pages on a stack, the top one shown. Current Index is the top page: a higher index pushes the pages up to it (push
    /// transition), a lower one pops back to it (pop transition); the depth is the index + 1. An index set while a transition
    /// runs follows when it ends (only the last one). The user does not change it:
    /// drive it with a Button, a TabBar or the patch. Connect to Renderer [Qt] or a Group.
    /// Takes all children as one Spread input (for ForEach regions) instead of a pin group.
    /// </summary>
    /// <remarks>QtQuick.Controls StackView, style Basic. Each page fills a slot of the view's size and is placed in it like in a Group.</remarks>
    [ProcessNode(Name = "StackView (Spectral)", Category = Categories.WidgetNavigation, Tags = "pages, stack, push, pop, navigation, wizard")]
    public sealed class StackViewSpectralNode : IDisposable
    {
        private readonly ElementNodeCore<StackView, StackViewNode.Props> _node;
        private readonly ChildrenInput _children;
        private readonly ValueChannel<int> _value = new(0);

        public StackViewSpectralNode(NodeContext nodeContext)
        {
            _node = new ElementNodeCore<StackView, StackViewNode.Props>(nodeContext, StackViewNode.Create);
            _children = new ChildrenInput(_node.Messages);
        }

        internal StackViewSpectralNode(NodeErrors messages)
        {
            _node = new ElementNodeCore<StackView, StackViewNode.Props>(messages, StackViewNode.Create);
            _children = new ChildrenInput(_node.Messages);
        }

        /// <param name="input">Spread (or any sequence) of pages in stack order, one element each (a Group for a page of several), e.g.
        /// from a ForEach region; self-made widgets (IStylable) are built
        /// with the style resolved here. Unconnected inputs are skipped.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the view takes the size of its top page. Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="currentIndex">Channel of the index of the current top page. Changes from the patch are shown. A plain value or an
        /// IOBox on the pin is the start value and sets the index whenever it
        /// changes. The same channel can drive a TabBar, a SwipeView and a StackView together.</param>
        /// <param name="enabled">False greys the view out; it then takes no input.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the widget; the children inherit it too. Unset fields come from the enclosing Group's style, else from
        /// the base style.</param>
        /// <param name="value">The index of the top page (depth - 1): the channel's index clamped to the pages (the channel keeps the
        /// patch's value); -1 only
        /// without pages. Works without a channel too.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            IEnumerable<IElement?> input,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(false)] bool autoSize,
            [DefaultValue("4, 3")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(null)] IChannel<int>? currentIndex,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool clip,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            out int value,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            var pages = _children.Update(input);
            value = NavigationIndex.Clamp(_value.Update(currentIndex, _node.Feedback), pages.Length);
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new StackViewNode.Props(pages, value, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose()
        {
            _children.Dispose();
            _node.Dispose();
        }
    }
}
