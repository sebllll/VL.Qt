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
    /// A tab of a TabBar: connect it to an input of TabBar. The TabBar reports which tab is current; the tab itself reports
    /// nothing.
    /// </summary>
    /// <remarks>QtQuick.Controls TabButton, style Basic.</remarks>
    [ProcessNode(Name = "TabButton", Category = Categories.WidgetNavigation, Tags = "tab")]
    public sealed class TabButtonNode : IDisposable
    {
        internal readonly record struct Props(string Text, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<TabButton, Props> _node;

        public TabButtonNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<TabButton, Props>(nodeContext, s_create);

        internal TabButtonNode(NodeErrors messages)
            => _node = new ElementNodeCore<TabButton, Props>(messages, s_create);

        private static readonly Func<CommonInputs, Props, FeedbackSlot, TabButton> s_create = static (c, p, slot) => new TabButton(c, slot)
            {
                Style = p.Style,
                AutoSize = p.AutoSize,
                Text = p.Text,
                Enabled = p.Enabled,
            };

        internal ElementNodeCore<TabButton, Props> Core => _node;

        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size applies (text + padding of the style). Off: Size counts.
        /// In a TabBar with Auto Size off the tabs share its width.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="text">Label of the tab.</param>
        /// <param name="enabled">False greys the tab out; it then cannot be chosen.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the tab. Unset fields come from the TabBar's style, else from the enclosing Group's, else from the
        /// base style.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("1, 0.4")] Vector2 size,
            [Pin(Visibility = PinVisibility.Optional)] Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue("Tab")] string text,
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
                new Props(text ?? string.Empty, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose() => _node.Dispose();
    }
}
