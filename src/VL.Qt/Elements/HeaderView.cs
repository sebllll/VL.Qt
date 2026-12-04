using VL.Lib.Collections;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// What HorizontalHeaderView and VerticalHeaderView share: the titles of the columns or rows of a table. The header follows the
    /// <see cref="TableView"/> with the same <see cref="LinkKey"/> (syncView): it scrolls and takes its column widths from it.
    /// </summary>
    internal abstract class HeaderView : Element
    {
        protected HeaderView(ElementType type) : base(type) { }
        protected HeaderView(ElementType type, in CommonInputs common, FeedbackSlot feedback) : base(type, common, feedback) { }

        /// <summary>Key of the table this header follows (VIEW_LINK), 0 = none.</summary>
        public int LinkKey { get; init; }

        /// <summary>Number of sections: the columns or rows of the table.</summary>
        public int Count { get; init; }

        /// <summary>The title of each section; a section without an entry has an empty one.</summary>
        public Spread<string> Titles { get; init; } = Spread<string>.Empty;
    }
}
