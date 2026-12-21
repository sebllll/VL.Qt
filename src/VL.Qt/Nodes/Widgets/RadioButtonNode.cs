using System;
using System.ComponentModel;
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
    /// Radio button: one choice out of several. All radios of a group share one Value channel and each has its own Index; the
    /// radio whose Index equals the channel's value is checked, and a click writes its Index into the channel (author "Qt").
    /// The group is the channel, not the parent. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls RadioButton, style Basic.</remarks>
    [ProcessNode(Name = "RadioButton", Category = Categories.WidgetButtons)]
    public sealed class RadioButtonNode : IDisposable
    {
        internal readonly record struct Props(string Text, bool Checked, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<RadioButton, Props> _node;
        // Value of the group while the Value pin is unconnected: nothing is checked until the first click.
        private int _value = -1;

        public RadioButtonNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<RadioButton, Props>(nodeContext, s_create);

        internal RadioButtonNode(NodeErrors messages)
            => _node = new ElementNodeCore<RadioButton, Props>(messages, s_create);

        private static readonly Func<CommonInputs, Props, FeedbackSlot, RadioButton> s_create = static (c, p, slot) => new RadioButton(c, slot)
            {
                Style = p.Style,
                AutoSize = p.AutoSize,
                Text = p.Text,
                Checked = p.Checked,
                Enabled = p.Enabled,
            };

        internal ElementNodeCore<RadioButton, Props> Core => _node;

        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size applies (indicator + text + padding of the style). Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="value">Channel of the group: the index of the checked radio. Connect the same channel to all radios of a
        /// group. A click writes this radio's Index into it (author "Qt"); if the patch and the user change it in the same frame,
        /// the user wins. Unconnected the radio keeps its own value: nothing is checked until it is clicked.</param>
        /// <param name="index">Number of this radio in its group; it is checked while Value equals it.</param>
        /// <param name="text">Label next to the indicator.</param>
        /// <param name="enabled">False greys the radio out; it then takes no clicks.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the widget. Unset fields come from the enclosing Group's style, else from the base style.</param>
        /// <param name="checked">True while Value equals Index.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("1, 0.4")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(null)] IChannel<int>? value,
            int index,
            [DefaultValue("RadioButton")] string text,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool clip,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            [Pin(Visibility = PinVisibility.Optional)] out bool @checked,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            // Clicks come from Qt clicked (EVENT_CLICK); QtNative never toggles the radio itself.
            if (_node.Feedback.TakeClicks() > 0)
            {
                // written first and read back below, so the user wins over a patch change of the same frame
                _value = index;
                if (value.IsValid())
                    value.EnsureValue(index, author: ChannelAuthors.QtChannelAuthor);
            }
            if (value.IsValid())
                _value = value.Value;
            @checked = _value == index;
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new Props(text ?? string.Empty, @checked, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose() => _node.Dispose();
    }
}
