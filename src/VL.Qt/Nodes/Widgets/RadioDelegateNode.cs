using System;
using System.ComponentModel;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Core.Import;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Model;
using VL.Qt.Elements;
using VL.Qt.Images;
using VL.Qt.Styles;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// Row with a text, an optional icon and a radio button on the right: one choice out of several. All radios of a group share one Value
    /// channel and each has its own Index; the radio whose Index equals the channel's value is checked, and a click writes its Index into the
    /// channel (author "Qt"). The group is the channel, not the parent. Works alone in a Column and as the content of an item view's row.
    /// Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls RadioDelegate, style VLQt.</remarks>
    [ProcessNode(Name = "RadioDelegate", Category = Categories.WidgetDelegates, Tags = "row, list, item, radio, choice")]
    [Smell(SymbolSmell.Experimental)]
    public sealed class RadioDelegateNode : IDisposable
    {
        internal readonly record struct Props(string Text, QtImage? Icon, bool Checked, bool Highlighted, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<RadioDelegate, Props> _node;
        // Value of the group while the Value pin is unconnected: nothing is checked until the first click.
        private int _value = -1;

        public RadioDelegateNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<RadioDelegate, Props>(nodeContext, s_create);

        internal RadioDelegateNode(NodeErrors messages)
            => _node = new ElementNodeCore<RadioDelegate, Props>(messages, s_create);

        private static readonly Func<CommonInputs, Props, FeedbackSlot, RadioDelegate> s_create = static (c, p, slot) => new RadioDelegate(c, slot)
            {
                Style = p.Style,
                AutoSize = p.AutoSize,
                Text = p.Text,
                Icon = p.Icon,
                Highlighted = p.Highlighted,
                Enabled = p.Enabled,
                Checked = p.Checked,
            };

        internal ElementNodeCore<RadioDelegate, Props> Core => _node;

        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size applies (icon + text + indicator + padding of the style). Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="value">Channel of the group: the index of the checked radio. Connect the same channel to all radios of a
        /// group. A click writes this radio's Index into it (author "Qt"); if the patch and the user change it in the same frame,
        /// the user wins. Unconnected the radio keeps its own value: nothing is checked until it is clicked.</param>
        /// <param name="index">Number of this radio in its group; it is checked while Value equals it.</param>
        /// <param name="text">Label of the row.</param>
        /// <param name="icon">Image left of the text (LoadImage, LoadImage (Async), ToQtImage). Nothing = no icon. It is drawn as a square
        /// about 1.5 times the text size, fitted into it.</param>
        /// <param name="highlighted">Draws the delegate as the current row: its frame and text take the Checked state of the style. The
        /// state of an item view's current row goes here.</param>
        /// <param name="enabled">False greys the delegate out; it then takes no input.</param>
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
            [DefaultValue("RadioDelegate")] string text,
            [Pin(Visibility = PinVisibility.Optional)] QtImage? icon,
            [Pin(Visibility = PinVisibility.Optional)] bool highlighted,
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
                new Props(text ?? string.Empty, icon, @checked, highlighted, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose() => _node.Dispose();
    }
}
