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
    /// Row of dots, one per page, the current one highlighted. With Interactive on, a click on a dot chooses that page:
    /// its index goes into Channel (author "Qt") and to Value, and Has Changed reports it. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls PageIndicator, style Basic.</remarks>
    [ProcessNode(Name = "PageIndicator", Category = Categories.WidgetIndicators, Tags = "pages, dots, pager, slideshow")]
    public sealed class PageIndicatorNode : IDisposable
    {
        internal readonly record struct Props(int Count, int Index, bool Interactive, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<PageIndicator, Props> _node;
        private readonly ValueChannel<int> _value = new(0);

        public PageIndicatorNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<PageIndicator, Props>(nodeContext, s_create);

        internal PageIndicatorNode(NodeErrors messages)
            => _node = new ElementNodeCore<PageIndicator, Props>(messages, s_create);

        private static readonly Func<CommonInputs, Props, FeedbackSlot, PageIndicator> s_create = static (c, p, slot) => new PageIndicator(c, slot)
            {
                Style = p.Style,
                AutoSize = p.AutoSize,
                Count = p.Count,
                Index = p.Index,
                Interactive = p.Interactive,
                Enabled = p.Enabled,
            };

        internal ElementNodeCore<PageIndicator, Props> Core => _node;

        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size of the style applies. Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="count">Number of dots (pages).</param>
        /// <param name="channel">Channel of the index of the current page. Changes from the patch are shown; a click by the
        /// user (with Interactive on) is written into it (author "Qt"). A plain value or an IOBox on the pin is the start
        /// value and sets the index whenever it changes. If the patch and the user change it in the same frame, the user wins.</param>
        /// <param name="interactive">On: a click on a dot chooses that page. Off: display only.</param>
        /// <param name="enabled">False greys the dots out; they then take no input.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the widget. Unset fields come from the enclosing Group's style, else from the base style.</param>
        /// <param name="value">The index shown: the channel's index clamped to the dots (the channel keeps the patch's
        /// value); -1 only without dots. Works without a channel too.</param>
        /// <param name="hasChanged">True for one frame when the user clicked another dot since the last frame.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("1, 0.28")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(3)] int count,
            [DefaultValue(null)] IChannel<int>? channel,
            [DefaultValue(false)] bool interactive,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool clip,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            out int value,
            out bool hasChanged,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            int dots = Math.Max(0, count);
            int index = _value.Update(channel, _node.Feedback);
            // Qt's PageIndicator always highlights one dot, so the index is clamped like a Tumbler index.
            value = dots == 0 ? -1 : Math.Clamp(index, 0, dots - 1);
            hasChanged = _value.Bang;
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new Props(dots, value, interactive, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose() => _node.Dispose();
    }
}