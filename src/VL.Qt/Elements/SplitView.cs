using VL.Lib.Collections;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Panes side by side with handles between them that the user drags (QtQuick.Controls SplitView, style Basic). Each child is a
    /// pane. A handle drag comes as EVENT_VALUE (f32 array, the size of every pane in logical pixels, converted to units by the
    /// feedback) into <see cref="Element.Feedback"/>; SET SIZES is never echoed.
    /// </summary>
    internal sealed class SplitView : Container
    {
        public SplitView() : base(ElementType.SplitView) { }
        internal SplitView(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.SplitView, common, feedback) { }

        public SplitOrientation Orientation { get; init; } = SplitOrientation.Horizontal;

        /// <summary>Size of each pane along <see cref="Orientation"/> in units, in child order; a missing entry or one &lt;= 0 leaves
        /// that pane to Qt, empty leaves all to Qt.</summary>
        public Spread<float> Sizes { get; init; } = Spread<float>.Empty;

        /// <summary>False greys the view out; it then takes no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
