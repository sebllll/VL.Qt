using System;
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
    /// Spinning wheel to choose one of Items by dragging or with the mouse wheel; the entry in the middle is the chosen one.
    /// Its index goes into Channel (author "Qt") and to Value; Has Changed reports a move by the user. Connect to
    /// Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls Tumbler, style Basic.</remarks>
    [ProcessNode(Name = "Tumbler", Category = Categories.WidgetInputs, Tags = "wheel, picker, choice, list")]
    public sealed class TumblerNode : IDisposable
    {
        internal readonly record struct Props(Spread<string> Items, int Index, int VisibleItemCount, bool Wrap, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<Tumbler, Props> _node;
        private readonly ValueChannel<int> _value = new(0);
        private Spread<string> _items = Spread<string>.Empty;

        public TumblerNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<Tumbler, Props>(nodeContext, s_create);

        internal TumblerNode(NodeErrors messages)
            => _node = new ElementNodeCore<Tumbler, Props>(messages, s_create);

        private static readonly Func<CommonInputs, Props, FeedbackSlot, Tumbler> s_create = static (c, p, slot) => new Tumbler(c, slot)
            {
                Style = p.Style,
                AutoSize = p.AutoSize,
                Items = p.Items,
                Index = p.Index,
                VisibleItemCount = p.VisibleItemCount,
                Wrap = p.Wrap,
                Enabled = p.Enabled,
            };

        internal ElementNodeCore<Tumbler, Props> Core => _node;

        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size of the style applies. Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="items">The entries of the wheel.</param>
        /// <param name="channel">Channel of the index of the entry in the middle. Changes from the patch are shown; a move
        /// by the user is written into it (author "Qt"). A plain value or an IOBox on the pin is the start value and sets
        /// the index whenever it changes. If the patch and the user change it in the same frame, the user wins.</param>
        /// <param name="visibleItemCount">Entries visible at once; at least 1. An odd count keeps the chosen entry in the middle.</param>
        /// <param name="wrap">On: the wheel turns past the last entry to the first. Off: it stops at both ends.</param>
        /// <param name="enabled">False greys the wheel out; it then takes no input.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the widget. Unset fields come from the enclosing Group's style, else from the base style.</param>
        /// <param name="value">The index shown: the channel's index clamped to the entries (the channel keeps the patch's
        /// value); -1 only without entries. Works without a channel too.</param>
        /// <param name="selectedItem">The entry at Value; empty without entries.</param>
        /// <param name="hasChanged">True for one frame when the user moved the wheel to another entry since the last frame.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("0.6, 1.4")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            Spread<string>? items,
            [DefaultValue(null)] IChannel<int>? channel,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(5)] int visibleItemCount,
            [DefaultValue(true)] bool wrap,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool clip,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            out int value,
            [Pin(Visibility = PinVisibility.Optional)] out string selectedItem,
            out bool hasChanged,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            _items = WidgetItems.Stable(_items, items);
            int index = _value.Update(channel, _node.Feedback);
            // Qt's Tumbler always has an entry in the middle, so the index is clamped like a Slider value.
            value = _items.Count == 0 ? -1 : Math.Clamp(index, 0, _items.Count - 1);
            selectedItem = WidgetItems.At(_items, value);
            hasChanged = _value.Bang;
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new Props(_items, value, Math.Max(1, visibleItemCount), wrap, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose() => _node.Dispose();
    }
}
