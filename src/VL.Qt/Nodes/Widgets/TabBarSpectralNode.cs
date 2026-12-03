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
    /// Row of tabs; a click on a tab makes it the current one: its index goes into Current Index (author "Qt") and to Value,
    /// and Has Changed reports it. Connect TabButton nodes to it; the same channel couples it with a SwipeView or StackView.
    /// Connect to Renderer [Qt] or a Group.
    /// Takes all children as one Spread input (for ForEach regions) instead of a pin group.
    /// </summary>
    /// <remarks>QtQuick.Controls TabBar, style Basic.</remarks>
    [ProcessNode(Name = "TabBar (Spectral)", Category = Categories.WidgetNavigation, Tags = "tabs, navigation, pages")]
    public sealed class TabBarSpectralNode : IDisposable
    {
        private readonly ElementNodeCore<TabBar, TabBarNode.Props> _node;
        private readonly ChildrenInput _children;
        private readonly ValueChannel<int> _value = new(0);

        public TabBarSpectralNode(NodeContext nodeContext)
        {
            _node = new ElementNodeCore<TabBar, TabBarNode.Props>(nodeContext, TabBarNode.Create);
            _children = new ChildrenInput(_node.Messages);
        }

        internal TabBarSpectralNode(NodeErrors messages)
        {
            _node = new ElementNodeCore<TabBar, TabBarNode.Props>(messages, TabBarNode.Create);
            _children = new ChildrenInput(_node.Messages);
        }

        /// <param name="input">Spread (or any sequence) of tabs, normally TabButton elements, e.g. from a ForEach region; self-made
        /// widgets (IStylable) are built
        /// with the style resolved here. Unconnected inputs are skipped.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size applies (the tabs side by side). Off: Size counts; the tabs
        /// share the width.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="currentIndex">Channel of the index of the current tab. Changes from the patch are shown; a change by the user
        /// is written into it (author "Qt"). A plain value or an IOBox on the pin is the start value and sets the index whenever it
        /// changes. The same channel can drive a TabBar, a SwipeView and a StackView together. If the patch and the user change it in the
        /// same frame, the user wins.</param>
        /// <param name="enabled">False greys the tabs out; they then take no input.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the widget; the children inherit it too. Unset fields come from the enclosing Group's style, else from
        /// the base style.</param>
        /// <param name="value">The index shown: the channel's index clamped to the tabs (the channel keeps the patch's value); -1 only
        /// without tabs. Works without a channel too.</param>
        /// <param name="hasChanged">True for one frame when the user chose another tab since the last frame.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            IEnumerable<IElement?> input,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("4, 0.4")] Vector2 size,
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
            out bool hasChanged,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            var tabs = _children.Update(input);
            value = NavigationIndex.Clamp(_value.Update(currentIndex, _node.Feedback), tabs.Length);
            hasChanged = _value.Bang;
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new TabBarNode.Props(tabs, value, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose()
        {
            _children.Dispose();
            _node.Dispose();
        }
    }
}
