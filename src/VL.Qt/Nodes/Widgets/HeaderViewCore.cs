using System;
using System.ComponentModel;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Core.Import;
using VL.Core.PublicAPI;
using VL.Model;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Qt.Elements;
using VL.Qt.Wire;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// What HorizontalHeaderView and VerticalHeaderView share: the link to the table, the titles, the sections.
    /// </summary>
    internal sealed class HeaderViewCore<TElement> : IDisposable where TElement : HeaderView
    {
        internal readonly record struct Props(int LinkKey, int Count, Spread<string> Titles);

        private readonly ElementNodeCore<TElement, Props> _node;
        private readonly NodeMessage _hint;

        public HeaderViewCore(NodeErrors messages, Func<CommonInputs, Props, FeedbackSlot, TElement> create)
        {
            _node = new ElementNodeCore<TElement, Props>(messages, create);
            _hint = new NodeMessage(messages, "Table");
        }

        public ElementNodeCore<TElement, Props> Node => _node;

        /// <summary>
        /// The header of <paramref name="table"/>: its link key, and the sections it has (<paramref name="vertical"/>: its rows). A
        /// table pin that carries anything else than the output of a TableView gives no link and a warning at the node.
        /// </summary>
        public TElement Describe(IElement? table, bool vertical, Spread<string>? titles, in CommonInputs common, out Vector2 measuredSize, out RectangleF sceneBounds)
        {
            var element = ElementConversion.Shown(ElementConversion.ToElement(table));
            int linkKey = 0, count = 0;
            if (element is TableView view)
            {
                linkKey = view.LinkKey;
                count = vertical ? view.RowCount : view.ColumnCount;
                _hint.Set(null);
            }
            else
            {
                _hint.Set(table is null ? "Connect the output of a TableView to Table: the header follows it."
                    : "Table has to be the output of a TableView (not wrapped in a Group or another element).");
            }
            titles ??= Spread<string>.Empty;
            if (titles.Count > Protocol.ListValueMaxCount)
                titles = titles.AsSpan().Slice(0, Protocol.ListValueMaxCount).ToArray().ToSpread();
            return _node.Describe(common, new Props(linkKey, count, titles), out measuredSize, out sceneBounds);
        }

        public void Dispose()
        {
            _hint.Dispose();
            _node.Dispose();
        }
    }
}
