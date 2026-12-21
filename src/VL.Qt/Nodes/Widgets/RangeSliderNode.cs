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
    /// Slider with two handles for a range: X = From, Y = To. Dragging either handle, the arrow keys and the mouse wheel
    /// change the range at once; dragging the part between the handles moves the whole range. It goes into Channel
    /// (author "Qt") and to Value; Has Changed reports a change by the user.
    /// Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls RangeSlider, style Basic.</remarks>
    [ProcessNode(Name = "RangeSlider", Category = Categories.WidgetInputs, Tags = "range, minmax, from to")]
    public sealed class RangeSliderNode : IDisposable
    {
        internal readonly record struct Props(Vector2 Value, float Minimum, float Maximum, float Step, SliderOrientation Orientation, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<RangeSlider, Props> _node;
        private readonly ValueChannel<Vector2> _value = new(new Vector2(0f, 1f));

        public RangeSliderNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<RangeSlider, Props>(nodeContext, s_create);

        internal RangeSliderNode(NodeErrors messages)
            => _node = new ElementNodeCore<RangeSlider, Props>(messages, s_create);

        private static readonly Func<CommonInputs, Props, FeedbackSlot, RangeSlider> s_create = static (c, p, slot) => new RangeSlider(c, slot)
            {
                Style = p.Style,
                AutoSize = p.AutoSize,
                Value = p.Value,
                Minimum = p.Minimum,
                Maximum = p.Maximum,
                Step = p.Step,
                Orientation = p.Orientation,
                Enabled = p.Enabled,
            };

        internal ElementNodeCore<RangeSlider, Props> Core => _node;

        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size of the style applies. Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="channel">Channel of the range, X = From, Y = To. Changes from the patch are shown; changes by the
        /// user are written into it (author "Qt"). A plain value or an IOBox on the pin is the start value and sets the
        /// range whenever it changes. If the patch and the user change it in the same frame, the user wins.</param>
        /// <param name="min">Lower bound of both handles; default 0.</param>
        /// <param name="max">Upper bound of both handles; default 1.</param>
        /// <param name="step">Step size; 0 = continuous. With a step both handles snap to the grid, also while dragging.</param>
        /// <param name="orientation">Horizontal or vertical (vertical: Min at the bottom).</param>
        /// <param name="enabled">False greys the slider out; it then takes no input.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the widget. Unset fields come from the enclosing Group's style, else from the base style.</param>
        /// <param name="value">The range shown: both ends clamped to Min…Max, and From not above To (the channel keeps the
        /// patch's value). Works without a channel too.</param>
        /// <param name="hasChanged">True for one frame when the user changed the range since the last frame.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("2, 0.28")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(null)] IChannel<Vector2>? channel,
            Optional<float> min,
            Optional<float> max,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(0f)] float step,
            [DefaultValue(typeof(SliderOrientation), nameof(SliderOrientation.Horizontal))] SliderOrientation orientation,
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
            var range = _value.Update(channel, _node.Feedback);
            float minimum = min.HasValue ? min.Value : 0f;
            float maximum = max.HasValue ? max.Value : 1f;
            value = Clamp(range, minimum, maximum);
            hasChanged = _value.Bang;
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new Props(value, minimum, maximum, step, orientation, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        /// <summary>
        /// Returns the range as Qt shows it: both ends in the bounds (in any order), To first, then From not above To,
        /// like Qt's <c>setValues</c>.
        /// </summary>
        internal static Vector2 Clamp(Vector2 range, float minimum, float maximum)
        {
            float lo = Math.Min(minimum, maximum);
            float hi = Math.Max(minimum, maximum);
            float to = Math.Clamp(range.Y, lo, hi);
            float from = Math.Clamp(range.X, lo, to);
            return new Vector2(from, to);
        }

        public void Dispose() => _node.Dispose();
    }
}
