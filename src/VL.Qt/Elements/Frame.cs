using VL.Core;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Panel with a border around its content (QtQuick.Controls Frame, style Basic). The children lie free in it like in a Group,
    /// moved in by <see cref="Padding"/>.
    /// </summary>
    internal sealed class Frame : Container
    {
        public Frame() : base(ElementType.Frame) { }
        internal Frame(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.Frame, common, feedback) { }

        /// <summary>Space between the edge and the content in units; unset = the style's.</summary>
        public Optional<float> Padding { get; init; }

        /// <summary>False greys the content out; it then takes no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
