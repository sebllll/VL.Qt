using VL.Lib.Collections;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>The titles above the columns of a table (QtQuick.Controls HorizontalHeaderView).</summary>
    internal sealed class HorizontalHeaderView : HeaderView
    {
        public HorizontalHeaderView() : base(ElementType.HorizontalHeaderView) { }
        internal HorizontalHeaderView(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.HorizontalHeaderView, common, feedback) { }
    }
}
