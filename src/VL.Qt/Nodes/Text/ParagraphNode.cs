using System;
using System.ComponentModel;
using VL.Core;
using VL.Core.Import;
using VL.Model;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// Starts a new paragraph in a rich text: the spans added after it are one block with this style and role (for example a
    /// heading). Chain it between Span nodes through Input, in reading order. A paragraph before any text styles the first block
    /// instead of adding an empty one.
    /// Animating the style of a paragraph, for example a variable font axis, is cheap: only that value is sent.
    /// </summary>
    [ProcessNode(Name = "Paragraph", Category = Categories.Text)]
    public sealed class ParagraphNode : IDisposable
    {
        private RichText? _input;
        private TextStyle? _style;
        private TextRole _role;
        private RichText? _output;

        public ParagraphNode(NodeContext nodeContext)
        {
        }

        /// <param name="input">The rich text so far; the paragraph starts at its end. Empty = the chain starts here.</param>
        /// <param name="style">The look of this paragraph, made with TextStyle. Spans in it can override it with their own style.</param>
        /// <param name="role">What this paragraph is: H1 .. H6, Quote, ListItem and Code also give the block its heading level, margins,
        /// list or code format, and take the look of the role from the TextStyleSheet of Text. None = a plain paragraph.</param>
        /// <returns>The rich text with the paragraph added. The same rich text as in the last frame while no pin changed.</returns>
        [return: Pin(Name = "Output")]
        public RichText Update(
            RichText? input,
            [Pin(Visibility = PinVisibility.Optional)] TextStyle? style,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(TextRole), nameof(TextRole.None))] TextRole role)
        {
            if (_output is null || !Equals(input, _input) || !ReferenceEquals(style, _style) || role != _role)
            {
                _output = (input ?? RichText.Empty).AddParagraph(style, role);
                _input = input;
                _style = style;
                _role = role;
            }
            return _output;
        }

        public void Dispose()
        {
        }
    }
}
