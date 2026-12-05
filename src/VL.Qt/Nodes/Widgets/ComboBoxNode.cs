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
    /// Drop-down list to choose one of Items. The index of the chosen entry goes into Channel (author "Qt") and to Value;
    /// Has Changed reports a choice by the user. -1 = nothing chosen. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls ComboBox, style Basic, not editable.</remarks>
    [ProcessNode(Name = "ComboBox", Category = Categories.WidgetInputs, Tags = "dropdown, enum, choice, list")]
    public sealed class ComboBoxNode : IDisposable
    {
        internal readonly record struct Props(Spread<string> Items, int Index, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<ComboBox, Props> _node;
        private readonly ValueChannel<int> _value = new(-1);
        private Spread<string> _items = Spread<string>.Empty;

        public ComboBoxNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<ComboBox, Props>(nodeContext, s_create);

        internal ComboBoxNode(NodeErrors messages)
            => _node = new ElementNodeCore<ComboBox, Props>(messages, s_create);

        private static readonly Func<CommonInputs, Props, FeedbackSlot, ComboBox> s_create = static (c, p, slot) => new ComboBox(c, slot)
            {
                Style = p.Style,
                AutoSize = p.AutoSize,
                Items = p.Items,
                Index = p.Index,
                Enabled = p.Enabled,
            };

        internal ElementNodeCore<ComboBox, Props> Core => _node;

        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size of the style applies (wide enough for the longest entry). Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="items">The entries of the list.</param>
        /// <param name="channel">Channel of the index of the chosen entry, -1 = nothing. Changes from the patch are shown;
        /// a choice by the user is written into it (author "Qt"). A plain value or an IOBox on the pin is the start value
        /// and sets the index whenever it changes. If the patch and the user change it in the same frame, the user wins.</param>
        /// <param name="enabled">False greys the box out; it then takes no input.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the widget. Unset fields come from the enclosing Group's style, else from the base style.</param>
        /// <param name="value">The index shown: the channel's index, or -1 if it is outside the entries (the channel keeps the
        /// patch's value). Works without a channel too.</param>
        /// <param name="selectedItem">The entry at Value; empty for -1.</param>
        /// <param name="hasChanged">True for one frame when the user chose an entry since the last frame.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("2, 0.4")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            Spread<string>? items,
            [DefaultValue(null)] IChannel<int>? channel,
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
            value = index >= 0 && index < _items.Count ? index : -1;
            selectedItem = WidgetItems.At(_items, value);
            hasChanged = _value.Bang;
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new Props(_items, value, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose() => _node.Dispose();
    }
}
