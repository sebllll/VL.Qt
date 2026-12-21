using System;
using System.ComponentModel;
using System.Reactive;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Core.Import;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Model;
using VL.Qt.Elements;
using VL.Qt.Styles;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// An entry of a Menu: connect it to an input of Menu. A click or Enter triggers it: Bang and the On Triggered channel report
    /// it, and the menu closes. A checkable item also toggles its check mark: the new state goes into Checked (author "Qt") and to
    /// Value, and Has Changed reports it.
    /// </summary>
    /// <remarks>QtQuick.Controls MenuItem, style Basic.</remarks>
    [ProcessNode(Name = "MenuItem", Category = Categories.WidgetMenu, Tags = "menu entry, action, command")]
    public sealed class MenuItemNode : IDisposable
    {
        internal readonly record struct Props(string Text, bool Enabled, bool Checkable, bool Checked, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<MenuItem, Props> _node;
        private readonly ValueChannel<bool> _value = new(false);

        public MenuItemNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<MenuItem, Props>(nodeContext, s_create);

        internal MenuItemNode(NodeErrors messages)
            => _node = new ElementNodeCore<MenuItem, Props>(messages, s_create);

        private static readonly Func<CommonInputs, Props, FeedbackSlot, MenuItem> s_create = static (c, p, slot) => new MenuItem(c, slot)
            {
                Style = p.Style,
                AutoSize = p.AutoSize,
                Text = p.Text,
                Enabled = p.Enabled,
                Checkable = p.Checkable,
                Checked = p.Checked,
            };

        internal ElementNodeCore<MenuItem, Props> Core => _node;

        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size applies (text + padding of the style). Off: Size counts;
        /// the menu sets the width.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="onTriggered">Channel that receives one value per trigger (author "Qt"). The triggers come from the item itself, no
        /// Interaction node is needed.</param>
        /// <param name="text">Label of the item.</param>
        /// <param name="enabled">False greys the item out; it then cannot be triggered.</param>
        /// <param name="checkable">On: a trigger toggles the check mark.</param>
        /// <param name="checked">Channel of the check mark of a checkable item. Changes from the patch are shown; a toggle by the user is
        /// written into it (author "Qt"). A plain value or an IOBox on the pin is the start value and sets the state whenever it
        /// changes. If the patch and the user change it in the same frame, the user wins.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the item. Unset fields come from the Menu's style, else from the enclosing Group's, else from the
        /// base style.</param>
        /// <param name="bang">True for one frame when the item was triggered since the last frame.</param>
        /// <param name="value">True while the check mark is shown. Works without a channel too.</param>
        /// <param name="hasChanged">True for one frame when the user toggled the check mark since the last frame.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("2, 0.4")] Vector2 size,
            [Pin(Visibility = PinVisibility.Optional)] Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(null)] IChannel<Unit>? onTriggered,
            [DefaultValue("MenuItem")] string text,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional)] bool checkable,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(null)] IChannel<bool>? @checked,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool clip,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            out bool bang,
            [Pin(Visibility = PinVisibility.Optional)] out bool value,
            [Pin(Visibility = PinVisibility.Optional)] out bool hasChanged,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            // Triggers come from Qt triggered (EVENT_CLICK), a toggle of a checkable item as EVENT_VALUE.
            bang = ClickChannel.Update(onTriggered, _node.Feedback) > 0;
            value = _value.Update(@checked, _node.Feedback);
            hasChanged = _value.Bang;
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new Props(text ?? string.Empty, enabled, checkable, value, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose() => _node.Dispose();
    }
}
