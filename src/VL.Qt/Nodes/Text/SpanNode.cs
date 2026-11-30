using System;
using System.ComponentModel;
using VL.Core;
using VL.Core.Import;
using VL.Model;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// Adds a piece of text with its own look to a rich text. Chain Span, Paragraph and Line Break nodes through Input (the text
    /// so far) in reading order, then connect the last one to the Rich Text pin of Text. Without Input the chain starts here.
    /// Set a link and the span gets the Link role (and the look of the Link entry of the TextStyleSheet) unless you set a Role.
    /// Animating the style of one span, for example a variable font axis, is cheap: only that value is sent. Changing the text
    /// of a span rebuilds the text of the element, so animate text for short texts only.
    /// </summary>
    [ProcessNode(Name = "Span", Category = Categories.Text)]
    public sealed class SpanNode : IDisposable
    {
        private RichText? _input;
        private string _text = string.Empty;
        private TextStyle? _style;
        private TextRole _role;
        private string _link = string.Empty;
        private RichText? _output;

        public SpanNode(NodeContext nodeContext)
        {
        }

        /// <param name="input">The rich text so far; this span is added at its end. Empty = the chain starts here.</param>
        /// <param name="text">The text of the span. A new line in it becomes a line break inside the paragraph.</param>
        /// <param name="style">The look of this span, made with TextStyle. Its set values win over the role and over the Style pin of Text;
        /// what it leaves unset keeps the look of the role or of Text.</param>
        /// <param name="role">The part of a text this span is, for example Strong or Code; it takes the look of that role from the
        /// TextStyleSheet of Text. None = plain text.</param>
        /// <param name="link">A link address. A span with a link is a link: its role is Link unless Role is set.</param>
        /// <returns>The rich text with this span added. The same rich text as in the last frame while no pin changed.</returns>
        [return: Pin(Name = "Output")]
        public RichText Update(
            RichText? input,
            [DefaultValue("Text")] string text,
            [Pin(Visibility = PinVisibility.Optional)] TextStyle? style,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(TextRole), nameof(TextRole.None))] TextRole role,
            [Pin(Visibility = PinVisibility.Optional)] string link)
        {
            text ??= string.Empty;
            link ??= string.Empty;
            // A link makes the span a link; an explicit role wins.
            if (role == TextRole.None && link.Length > 0)
                role = TextRole.Link;

            if (_output is null || !Equals(input, _input) || !string.Equals(text, _text, StringComparison.Ordinal)
                || !ReferenceEquals(style, _style) || role != _role || !string.Equals(link, _link, StringComparison.Ordinal))
            {
                _output = (input ?? RichText.Empty).AddSpan(text, style, role, link);
                _input = input;
                _text = text;
                _style = style;
                _role = role;
                _link = link;
            }
            return _output;
        }

        public void Dispose()
        {
        }
    }
}
