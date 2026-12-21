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
    /// Check box without text: a box with a check mark. A click or Space flips the value. The value goes into Channel
    /// (author "Qt") and to Value; Has Changed reports a change by the user. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls CheckBox, style Basic.</remarks>
    [ProcessNode(Name = "CheckBox", Category = Categories.WidgetButtons)]
    public sealed class CheckBoxNode : IDisposable
    {
        internal readonly record struct Props(bool Value, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<CheckBox, Props> _node;
        private readonly ValueChannel<bool> _value = new(false);

        public CheckBoxNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<CheckBox, Props>(nodeContext, s_create);

        internal CheckBoxNode(NodeErrors messages)
            => _node = new ElementNodeCore<CheckBox, Props>(messages, s_create);

        private static readonly Func<CommonInputs, Props, FeedbackSlot, CheckBox> s_create = static (c, p, slot) => new CheckBox(c, slot)
            {
                Style = p.Style,
                AutoSize = p.AutoSize,
                Value = p.Value,
                Enabled = p.Enabled,
            };

        internal ElementNodeCore<CheckBox, Props> Core => _node;

        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size of the style applies (about 0.4 x 0.4). Off: Size counts and
        /// the widget is centered in it.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='channel']"/>
        /// <param name="enabled">False greys the widget out; it then takes no input.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the widget. Unset fields come from the enclosing Group's style, else from the base style.</param>
        /// <param name="value">The state shown. Works without a channel too.</param>
        /// <param name="hasChanged">True for one frame when the user changed the state since the last frame.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("0.68, 0.4")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(null)] IChannel<bool>? channel,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool clip,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            out bool value,
            out bool hasChanged,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            value = _value.Update(channel, _node.Feedback);
            hasChanged = _value.Bang;
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new Props(value, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose() => _node.Dispose();
    }
}
