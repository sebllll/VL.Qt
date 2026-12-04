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
    /// Menu of items: connect MenuItem, MenuSeparator and Menu nodes (a Menu inside a Menu is a submenu, its Title is the entry).
    /// On its own it is a popup at the place where it is connected in the scene, drawn over everything else and kept inside the
    /// window; Transform and Anchor place it like a Group and it takes no space in a Row or Column. In a MenuBar its Title is the
    /// entry of the bar and it opens below it. Open shows and hides it; Qt opens and closes it too (a MenuBar entry, a submenu on
    /// hover, a triggered item, Escape, a click outside): the new state goes into Open (author "Qt") and to Value, and Has Changed
    /// reports it.
    /// Takes all items as one Spread input (for ForEach regions) instead of a pin group.
    /// </summary>
    /// <remarks>QtQuick.Controls Menu, style Basic, shown in the window overlay.</remarks>
    [ProcessNode(Name = "Menu (Spectral)", Category = Categories.WidgetMenu, Tags = "context menu, popup menu, dropdown, submenu, options")]
    public sealed class MenuSpectralNode : IDisposable
    {
        private readonly ElementNodeCore<Menu, MenuNode.Props> _node;
        private readonly ChildrenInput _children;
        private readonly ValueChannel<bool> _value = new(false);

        public MenuSpectralNode(NodeContext nodeContext)
        {
            _node = new ElementNodeCore<Menu, MenuNode.Props>(nodeContext, MenuNode.Create);
            _children = new ChildrenInput(_node.Messages);
        }

        internal MenuSpectralNode(NodeErrors messages)
        {
            _node = new ElementNodeCore<Menu, MenuNode.Props>(messages, MenuNode.Create);
            _children = new ChildrenInput(_node.Messages);
        }

        /// <param name="input">Spread (or any sequence) of the items of the menu, e.g. from a ForEach region: MenuItem, MenuSeparator,
        /// Menu (a submenu); self-made widgets (IStylable) are built with the style resolved here. Unconnected inputs are skipped.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the menu takes the size of its items. Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="open">Channel of the open state. Changes from the patch show and hide the menu; an open or close by Qt is written
        /// into it (author "Qt"). A plain value or an IOBox on the pin is the start value and sets the state whenever it changes. If the
        /// patch and the user change it in the same frame, the user wins.</param>
        /// <param name="title">Entry of the menu in a MenuBar, or in the parent Menu when it is a submenu. Not shown on its own.</param>
        /// <param name="closePolicy">What closes the menu besides Open and a triggered item: Escape, a click outside, both or None.</param>
        /// <param name="enabled">False greys the items out; they then take no input. In a MenuBar or a Menu the entry is greyed out too.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <param name="style">Look of the menu; the items inherit it too. Unset fields come from the enclosing Group's style, else from
        /// the base style.</param>
        /// <param name="value">True while the menu is open. Works without a channel too.</param>
        /// <param name="hasChanged">True for one frame when Qt opened or closed the menu since the last frame.</param>
        /// <param name="measuredSize">Size of the menu in units (last frame).</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            IEnumerable<IElement?> input,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("2, 2")] Vector2 size,
            Matrix transform,
            [DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(null)] IChannel<bool>? open,
            [DefaultValue("Menu")] string title,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(ClosePolicy), "Escape, ClickOutside")] ClosePolicy closePolicy,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            out bool value,
            out bool hasChanged,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize)
        {
            value = _value.Update(open, _node.Feedback);
            hasChanged = _value.Bang;
            // A menu stands at its place in the tree like a Popup; it is drawn in the window overlay, so Clip, Debug and Effect do not apply.
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, false, false, interaction, null),
                new MenuNode.Props(_children.Update(input), value, title ?? string.Empty, closePolicy, enabled, autoSize, style),
                out measuredSize, out _);
        }

        public void Dispose()
        {
            _children.Dispose();
            _node.Dispose();
        }
    }
}
