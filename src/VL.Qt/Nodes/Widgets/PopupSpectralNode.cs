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
    /// Panel at the place where it is connected in the scene, drawn over everything else and kept inside the window. Transform
    /// and Anchor place it like a Group; it takes no space in a Row or Column. Open shows and hides it; Escape or a
    /// click outside closes it (Close Policy): the new state goes into Open (author "Qt") and to Value, and Has Changed
    /// reports it. Connect to Renderer [Qt] or a Group.
    /// Takes all children as one Spread input (for ForEach regions) instead of a pin group.
    /// </summary>
    /// <remarks>QtQuick.Controls Popup, style Basic, shown in the window overlay.</remarks>
    [ProcessNode(Name = "Popup (Spectral)", Category = Categories.WidgetPopup, Tags = "popover, overlay, panel, flyout, menu, popup")]
    public sealed class PopupSpectralNode : IDisposable
    {
        private readonly ElementNodeCore<Popup, PopupNode.Props> _node;
        private readonly ChildrenInput _children;
        private readonly ValueChannel<bool> _value = new(false);

        public PopupSpectralNode(NodeContext nodeContext)
        {
            _node = new ElementNodeCore<Popup, PopupNode.Props>(nodeContext, PopupNode.Create);
            _children = new ChildrenInput(_node.Messages);
        }

        internal PopupSpectralNode(NodeErrors messages)
        {
            _node = new ElementNodeCore<Popup, PopupNode.Props>(messages, PopupNode.Create);
            _children = new ChildrenInput(_node.Messages);
        }

        /// <param name="input">Spread (or any sequence) of the content of the popup, e.g. from a ForEach region; self-made widgets
        /// (IStylable) are built with the style resolved here. Unconnected inputs are skipped.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the popup takes the size of its content. Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="open">Channel of the open state. Changes from the patch show and hide the popup; a close by Escape or a click
        /// outside is written into it (author "Qt"). A plain value or an IOBox on the pin is the start value and sets the state whenever
        /// it changes. If the patch and the user change it in the same frame, the user wins.</param>
        /// <param name="modal">On: the rest of the window is dimmed and takes no input while the popup is open. Off: it stays usable.</param>
        /// <param name="closePolicy">What closes the popup besides Open: Escape, a click outside, both or None (only Open).</param>
        /// <param name="enabled">False greys the content out; it then takes no input.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <param name="style">Look of the widget; the children inherit it too. Unset fields come from the enclosing Group's style, else from
        /// the base style.</param>
        /// <param name="value">True while the popup is open. Works without a channel too.</param>
        /// <param name="hasChanged">True for one frame when the user closed the popup since the last frame.</param>
        /// <param name="measuredSize">Size of the popup in units (last frame).</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            IEnumerable<IElement?> input,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("3, 2")] Vector2 size,
            Matrix transform,
            [DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(null)] IChannel<bool>? open,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(false)] bool modal,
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
            // A popup stands at its place in the tree like a Group; it is drawn in the window overlay, so Clip, Debug and Effect do not apply.
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, false, false, interaction, null),
                new PopupNode.Props(_children.Update(input), value, modal, closePolicy, enabled, autoSize, style),
                out measuredSize, out _);
        }

        public void Dispose()
        {
            _children.Dispose();
            _node.Dispose();
        }
    }
}
