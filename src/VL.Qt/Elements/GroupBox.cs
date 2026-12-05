using VL.Core;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Frame with a title above its content (QtQuick.Controls GroupBox, style Basic). The children lie free in it like in a Group,
    /// moved in by <see cref="Padding"/>.
    /// </summary>
    internal sealed class GroupBox : Container
    {
        public GroupBox() : base(ElementType.GroupBox) { }
        internal GroupBox(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.GroupBox, common, feedback) { }

        /// <summary>Text above the frame; empty: no title.</summary>
        public string Title { get; init; } = string.Empty;

        /// <summary>Space between the edge and the content in units; unset = the style's.</summary>
        public Optional<float> Padding { get; init; }

        /// <summary>False greys the content out; it then takes no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
