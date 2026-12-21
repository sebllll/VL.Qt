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
    /// Button that has to be held down for Delay seconds before it activates, against accidental clicks. Each activation is
    /// reported as Bang and into the On Activated channel; the button does not stay down. Progress shows how far the hold is.
    /// Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls DelayButton, style Basic.</remarks>
    [ProcessNode(Name = "DelayButton", Category = Categories.WidgetButtons)]
    public sealed class DelayButtonNode : IDisposable
    {
        internal readonly record struct Props(string Text, float Delay, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<DelayButton, Props> _node;
        private float _progress;

        public DelayButtonNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<DelayButton, Props>(nodeContext, s_create);

        internal DelayButtonNode(NodeErrors messages)
            => _node = new ElementNodeCore<DelayButton, Props>(messages, s_create);

        private static readonly Func<CommonInputs, Props, FeedbackSlot, DelayButton> s_create = static (c, p, slot) => new DelayButton(c, slot)
            {
                Style = p.Style,
                AutoSize = p.AutoSize,
                Text = p.Text,
                Delay = p.Delay,
                Enabled = p.Enabled,
            };

        internal ElementNodeCore<DelayButton, Props> Core => _node;

        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size applies (text + padding of the style). Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="onActivated">Channel that receives one value per activation (author "Qt"). The activations come from the
        /// button itself, no Interaction node is needed.</param>
        /// <param name="text">Label of the button.</param>
        /// <param name="delay">Time in seconds the button has to be held down until it activates.</param>
        /// <param name="enabled">False greys the button out; it then does not activate.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the widget. Unset fields come from the enclosing Group's style, else from the base style.</param>
        /// <param name="bang">True for one frame when the button activated since the last frame.</param>
        /// <param name="progress">How far the hold is, from 0 (released) to 1 (activated); last frame.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("1, 0.4")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(null)] IChannel<Unit>? onActivated,
            [DefaultValue("DelayButton")] string text,
            [DefaultValue(0.3f)] float delay,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool clip,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            out bool bang,
            [Pin(Visibility = PinVisibility.Optional)] out float progress,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            // Activations come as EVENT_CLICK, the progress as EVENT_VALUE (f32); only the last progress of a frame counts.
            bang = ClickChannel.Update(onActivated, _node.Feedback) > 0;
            if (_node.Feedback.TakeValue<float>(out var p))
                _progress = p;
            progress = _progress;
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new Props(text ?? string.Empty, MathF.Max(delay, 0f), enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose() => _node.Dispose();
    }
}
