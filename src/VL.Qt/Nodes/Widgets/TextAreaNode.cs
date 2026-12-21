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
    /// Multi-line text input; Enter starts a new line. The text counts on focus loss, and only if it changed. It goes into
    /// Channel (author "Qt") and to Value; Has Changed reports a change by the user. A null string counts as empty. A text
    /// larger than the area scrolls. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls TextArea in a ScrollView, style Basic.</remarks>
    [ProcessNode(Name = "TextArea", Category = Categories.WidgetInputs, Tags = "text, multiline, textedit, editor")]
    public sealed class TextAreaNode : IDisposable
    {
        internal readonly record struct Props(string Value, string Placeholder, bool Wrap, bool Editable, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<TextArea, Props> _node;
        private readonly ValueChannel<string> _value = new(string.Empty);

        public TextAreaNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<TextArea, Props>(nodeContext, s_create);

        internal TextAreaNode(NodeErrors messages)
            => _node = new ElementNodeCore<TextArea, Props>(messages, s_create);

        private static readonly Func<CommonInputs, Props, FeedbackSlot, TextArea> s_create = static (c, p, slot) => new TextArea(c, slot)
            {
                Style = p.Style,
                AutoSize = p.AutoSize,
                Value = p.Value,
                Placeholder = p.Placeholder,
                Wrap = p.Wrap,
                Editable = p.Editable,
                Enabled = p.Enabled,
            };

        internal ElementNodeCore<TextArea, Props> Core => _node;

        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the area grows with its text. Off (default): Size counts and a larger text scrolls.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='channel']"/>
        /// <param name="placeholder">Text shown while the area is empty.</param>
        /// <param name="wrap">On: lines wrap at the width of the area (at word boundaries where possible). Off: one line per
        /// paragraph, scrolling sideways.</param>
        /// <param name="editable">False makes the area read-only (the text can still be selected).</param>
        /// <param name="enabled">False greys the area out; it then takes no input.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the widget. Unset fields come from the enclosing Group's style, else from the base style.</param>
        /// <param name="value">The text shown (never null). Works without a channel too.</param>
        /// <param name="hasChanged">True for one frame when the user changed the text since the last frame.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(false)] bool autoSize,
            [DefaultValue("3, 1.5")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(null)] IChannel<string>? channel,
            [DefaultValue("")] string? placeholder,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool wrap,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool editable,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool clip,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            out string value,
            out bool hasChanged,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            value = _value.Update(channel, _node.Feedback) ?? string.Empty;
            hasChanged = _value.Bang;
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new Props(value, placeholder ?? string.Empty, wrap, editable, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose() => _node.Dispose();
    }
}
