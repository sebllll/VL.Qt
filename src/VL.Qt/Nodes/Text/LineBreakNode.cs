using System;
using VL.Core;
using VL.Core.Import;
using VL.Model;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// Adds a line break to a rich text: the next span continues on a new line of the same paragraph. Chain it between Span nodes
    /// through Input, in reading order. Use Paragraph for a new block with its own style or role.
    /// </summary>
    [ProcessNode(Name = "LineBreak", Category = Categories.Text)]
    public sealed class LineBreakNode : IDisposable
    {
        private RichText? _input;
        private RichText? _output;

        public LineBreakNode(NodeContext nodeContext)
        {
        }

        /// <param name="input">The rich text so far; the line break is added at its end. Empty = the chain starts here.</param>
        /// <returns>The rich text with the line break added. The same rich text as in the last frame while Input did not change.</returns>
        [return: Pin(Name = "Output")]
        public RichText Update(RichText? input)
        {
            if (_output is null || !Equals(input, _input))
            {
                _output = (input ?? RichText.Empty).AddLineBreak();
                _input = input;
            }
            return _output;
        }

        public void Dispose()
        {
        }
    }
}
