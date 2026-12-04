using VL.Lib.Collections;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>The titles beside the rows of a table (QtQuick.Controls VerticalHeaderView).</summary>
    internal sealed class VerticalHeaderView : HeaderView
    {
        public VerticalHeaderView() : base(ElementType.VerticalHeaderView) { }
        internal VerticalHeaderView(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.VerticalHeaderView, common, feedback) { }
    }
}
