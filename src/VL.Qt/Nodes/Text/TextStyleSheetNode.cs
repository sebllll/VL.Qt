using System;
using VL.Core;
using VL.Core.Import;
using VL.Model;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// The look of the parts of an Html text, per role: bold, italic, the six heading levels, code, links, quotes and list items.
    /// Connect it to the Text Style Sheet pin of Text (Format Html; the roles have no effect on plain text). Every pin takes a
    /// TextStyle; a role you do not connect keeps its default look. A connected role style wins over the Style pin of Text and
    /// is overridden by a style written inside the HTML itself.
    /// Changing a role's color or size lays the text out again, so animate those for short texts only; animating variable font
    /// axes does not.
    /// </summary>
    [ProcessNode(Name = "TextStyleSheet", Category = Categories.Text)]
    public sealed class TextStyleSheetNode : IDisposable
    {
        private TextStyleSheet? _sheet;

        public TextStyleSheetNode(NodeContext nodeContext)
        {
        }

        /// <param name="strong">Look of bold text (b and strong).</param>
        /// <param name="emphasis">Look of italic text (i and em).</param>
        /// <param name="h1">Look of level 1 headings.</param>
        /// <param name="h2">Look of level 2 headings.</param>
        /// <param name="h3">Look of level 3 headings.</param>
        /// <param name="h4">Look of level 4 headings.</param>
        /// <param name="h5">Look of level 5 headings.</param>
        /// <param name="h6">Look of level 6 headings.</param>
        /// <param name="code">Look of code (code, pre and tt).</param>
        /// <param name="link">Look of links (a with an href).</param>
        /// <param name="quote">Look of block quotes (blockquote).</param>
        /// <param name="listItem">Look of list items (li).</param>
        /// <returns>The sheet. The same sheet as in the last frame while no pin changed.</returns>
        [return: Pin(Name = "Output")]
        public TextStyleSheet Update(
            [Pin(Visibility = PinVisibility.Optional)] TextStyle? strong,
            [Pin(Visibility = PinVisibility.Optional)] TextStyle? emphasis,
            [Pin(Name = "H1", Visibility = PinVisibility.Optional)] TextStyle? h1,
            [Pin(Name = "H2", Visibility = PinVisibility.Optional)] TextStyle? h2,
            [Pin(Name = "H3", Visibility = PinVisibility.Optional)] TextStyle? h3,
            [Pin(Name = "H4", Visibility = PinVisibility.Optional)] TextStyle? h4,
            [Pin(Name = "H5", Visibility = PinVisibility.Optional)] TextStyle? h5,
            [Pin(Name = "H6", Visibility = PinVisibility.Optional)] TextStyle? h6,
            [Pin(Visibility = PinVisibility.Optional)] TextStyle? code,
            [Pin(Visibility = PinVisibility.Optional)] TextStyle? link,
            [Pin(Visibility = PinVisibility.Optional)] TextStyle? quote,
            [Pin(Visibility = PinVisibility.Optional)] TextStyle? listItem)
        {
            var s = _sheet;
            if (s is null
                || !ReferenceEquals(s.Strong, strong) || !ReferenceEquals(s.Emphasis, emphasis)
                || !ReferenceEquals(s.H1, h1) || !ReferenceEquals(s.H2, h2) || !ReferenceEquals(s.H3, h3)
                || !ReferenceEquals(s.H4, h4) || !ReferenceEquals(s.H5, h5) || !ReferenceEquals(s.H6, h6)
                || !ReferenceEquals(s.Code, code) || !ReferenceEquals(s.Link, link)
                || !ReferenceEquals(s.Quote, quote) || !ReferenceEquals(s.ListItem, listItem))
            {
                _sheet = s = new TextStyleSheet
                {
                    Strong = strong, Emphasis = emphasis,
                    H1 = h1, H2 = h2, H3 = h3, H4 = h4, H5 = h5, H6 = h6,
                    Code = code, Link = link, Quote = quote, ListItem = listItem,
                };
            }
            return s;
        }

        public void Dispose()
        {
        }
    }
}
