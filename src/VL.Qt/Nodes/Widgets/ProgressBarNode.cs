using System;
using System.ComponentModel;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Core.Import;
using VL.Lib.Mathematics;
using VL.Model;
using VL.Qt.Elements;
using VL.Qt.Styles;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// Bar that shows how far a task has come: Value between From and To. Display only, it takes no input. Indeterminate
    /// shows a busy animation instead, for work of unknown length. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls ProgressBar, style Basic.</remarks>
    [ProcessNode(Name = "ProgressBar", Category = Categories.WidgetIndicators, Tags = "progress, loading, percent, bar")]
    public sealed class ProgressBarNode : IDisposable
    {
        internal readonly record struct Props(float Value, float From, float To, bool Indeterminate, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<ProgressBar, Props> _node;

        public ProgressBarNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<ProgressBar, Props>(nodeContext, s_create);

        internal ProgressBarNode(NodeErrors messages)
            => _node = new ElementNodeCore<ProgressBar, Props>(messages, s_create);

        private static readonly Func<CommonInputs, Props, FeedbackSlot, ProgressBar> s_create = static (c, p, slot) => new ProgressBar(c, slot)
            {
                Style = p.Style,
                AutoSize = p.AutoSize,
                Value = p.Value,
                From = p.From,
                To = p.To,
                Indeterminate = p.Indeterminate,
                Enabled = p.Enabled,
            };

        internal ElementNodeCore<ProgressBar, Props> Core => _node;

        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size of the style applies. Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="value">The value shown; the bar clamps it to From…To.</param>
        /// <param name="from">Value of the empty bar.</param>
        /// <param name="to">Value of the full bar.</param>
        /// <param name="indeterminate">On: a busy animation instead of the value, for work of unknown length.</param>
        /// <param name="enabled">False greys the bar out.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the widget. Unset fields come from the enclosing Group's style, else from the base style.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("2, 0.12")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            float value,
            [DefaultValue(0f)] float from,
            [DefaultValue(1f)] float to,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(false)] bool indeterminate,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool clip,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new Props(value, from, to, indeterminate, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose() => _node.Dispose();
    }
}