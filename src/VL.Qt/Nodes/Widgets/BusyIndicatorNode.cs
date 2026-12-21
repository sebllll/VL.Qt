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
    /// Spinning indicator that shows that something is going on. Display only, it takes no input. Connect to Renderer [Qt]
    /// or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls BusyIndicator, style Basic.</remarks>
    [ProcessNode(Name = "BusyIndicator", Category = Categories.WidgetIndicators, Tags = "spinner, loading, wait, activity")]
    public sealed class BusyIndicatorNode : IDisposable
    {
        internal readonly record struct Props(bool Running, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<BusyIndicator, Props> _node;

        public BusyIndicatorNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<BusyIndicator, Props>(nodeContext, s_create);

        internal BusyIndicatorNode(NodeErrors messages)
            => _node = new ElementNodeCore<BusyIndicator, Props>(messages, s_create);

        private static readonly Func<CommonInputs, Props, FeedbackSlot, BusyIndicator> s_create = static (c, p, slot) => new BusyIndicator(c, slot)
            {
                Style = p.Style,
                AutoSize = p.AutoSize,
                Running = p.Running,
                Enabled = p.Enabled,
            };

        internal ElementNodeCore<BusyIndicator, Props> Core => _node;

        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size of the style applies. Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="running">On: shown and spinning. Off: hidden; it keeps its place in a layout.</param>
        /// <param name="enabled">False greys the indicator out.</param>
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
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("0.64, 0.64")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(true)] bool running,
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
                new Props(running, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose() => _node.Dispose();
    }
}