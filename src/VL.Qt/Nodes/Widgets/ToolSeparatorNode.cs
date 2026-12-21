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
    /// Line between groups of widgets in a Row (Vertical, the default) or a Column (Horizontal). Display only, it takes no input.
    /// Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls ToolSeparator, style Basic.</remarks>
    [ProcessNode(Name = "ToolSeparator", Category = Categories.WidgetSeparator, Tags = "separator, divider, line, toolbar")]
    public sealed class ToolSeparatorNode : IDisposable
    {
        internal readonly record struct Props(SeparatorOrientation Orientation, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<ToolSeparator, Props> _node;

        public ToolSeparatorNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<ToolSeparator, Props>(nodeContext, s_create);

        internal ToolSeparatorNode(NodeErrors messages)
            => _node = new ElementNodeCore<ToolSeparator, Props>(messages, s_create);

        private static readonly Func<CommonInputs, Props, FeedbackSlot, ToolSeparator> s_create = static (c, p, slot) => new ToolSeparator(c, slot)
            {
                Style = p.Style,
                AutoSize = p.AutoSize,
                Orientation = p.Orientation,
            };

        internal ElementNodeCore<ToolSeparator, Props> Core => _node;

        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size of the style applies. Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="orientation">Vertical: a line between widgets of a Row. Horizontal: between widgets of a Column.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the line. Unset fields come from the enclosing Group's style, else from the base style.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("0.1, 0.4")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(typeof(SeparatorOrientation), nameof(SeparatorOrientation.Vertical))] SeparatorOrientation orientation,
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
                new Props(orientation, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose() => _node.Dispose();
    }
}
