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
using VL.Qt.Images;
using VL.Qt.Styles;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// Row with a text and an optional icon that reports each click as Bang and into the On Click channel. A click is a release over the
    /// row. Works alone in a Column and as the content of an item view's row. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls ItemDelegate, style VLQt.</remarks>
    [ProcessNode(Name = "ItemDelegate", Category = Categories.WidgetDelegates, Tags = "row, list, item, click")]
    [Smell(SymbolSmell.Experimental)]
    public sealed class ItemDelegateNode : IDisposable
    {
        internal readonly record struct Props(string Text, QtImage? Icon, bool Highlighted, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<ItemDelegate, Props> _node;

        public ItemDelegateNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<ItemDelegate, Props>(nodeContext, s_create);

        internal ItemDelegateNode(NodeErrors messages)
            => _node = new ElementNodeCore<ItemDelegate, Props>(messages, s_create);

        private static readonly Func<CommonInputs, Props, FeedbackSlot, ItemDelegate> s_create = static (c, p, slot) => new ItemDelegate(c, slot)
            {
                Style = p.Style,
                AutoSize = p.AutoSize,
                Text = p.Text,
                Icon = p.Icon,
                Highlighted = p.Highlighted,
                Enabled = p.Enabled,
            };

        internal ElementNodeCore<ItemDelegate, Props> Core => _node;

        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size applies (icon + text + indicator + padding of the style). Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="onClick">Channel that receives one value per click (author "Qt"). The clicks come from the delegate itself, no
        /// Interaction node is needed.</param>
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
        /// <param name="bang">True for one frame when the delegate was clicked since the last frame.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("1, 0.4")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(null)] IChannel<Unit>? onClick,
            [DefaultValue("ItemDelegate")] string text,
            [Pin(Visibility = PinVisibility.Optional)] QtImage? icon,
            [Pin(Visibility = PinVisibility.Optional)] bool highlighted,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool clip,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            out bool bang,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            // Clicks come from Qt clicked (EVENT_CLICK for every bound delegate).
            bang = ClickChannel.Update(onClick, _node.Feedback) > 0;
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new Props(text ?? string.Empty, icon, highlighted, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose() => _node.Dispose();
    }
}
