using System.Collections.Immutable;
using VL.Core;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Screen of an app with an optional header and footer (QtQuick.Controls Page, style Basic). The children lie free in the
    /// content area like in a Group. <see cref="Header"/> and <see cref="Footer"/> come after the children in <see cref="ChildItems"/>;
    /// their indices go to QtNative as HEADER and FOOTER.
    /// </summary>
    internal sealed class Page : Container
    {
        private ImmutableArray<Element> _childItems;

        public Page() : base(ElementType.Page) { }
        internal Page(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.Page, common, feedback) { }

        /// <summary>Text of the page (Qt's title; shown by a header that reads it); empty: none.</summary>
        public string Title { get; init; } = string.Empty;

        /// <summary>Element above the content, as wide as the page; null: none.</summary>
        public Element? Header { get; init; }

        /// <summary>Element below the content, as wide as the page; null: none.</summary>
        public Element? Footer { get; init; }

        /// <summary>Space between the edge and the content in units; unset = the style's.</summary>
        public Optional<float> Padding { get; init; }

        /// <summary>False greys the page out; it then takes no input.</summary>
        public bool Enabled { get; init; } = true;

        /// <summary>Index of <see cref="Header"/> in <see cref="ChildItems"/>, -1 without a header.</summary>
        public int HeaderIndex => Header is null ? -1 : Children.Length;

        /// <summary>Index of <see cref="Footer"/> in <see cref="ChildItems"/>, -1 without a footer.</summary>
        public int FooterIndex => Footer is null ? -1 : Children.Length + (Header is null ? 0 : 1);

        /// <summary>The children, then the header, then the footer; built once.</summary>
        internal override ImmutableArray<Element> ChildItems
        {
            get
            {
                if (_childItems.IsDefault)
                    _childItems = Header is null && Footer is null ? Children : Build();
                return _childItems;
            }
        }

        private ImmutableArray<Element> Build()
        {
            var builder = ImmutableArray.CreateBuilder<Element>(Children.Length + 2);
            builder.AddRange(Children);
            if (Header is not null)
                builder.Add(Header);
            if (Footer is not null)
                builder.Add(Footer);
            return builder.ToImmutable();
        }
    }
}
