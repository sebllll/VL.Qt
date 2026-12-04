using VL.Core;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Plain panel in the background color of the style (QtQuick.Controls Pane, style Basic). The children lie free in it like in a
    /// Group, moved in by <see cref="Padding"/>.
    /// </summary>
    internal sealed class Pane : Container
    {
        public Pane() : base(ElementType.Pane) { }
        internal Pane(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.Pane, common, feedback) { }

        /// <summary>Space between the edge and the content in units; unset = the style's.</summary>
        public Optional<float> Padding { get; init; }

        /// <summary>False greys the content out; it then takes no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
