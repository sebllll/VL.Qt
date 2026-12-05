using Stride.Core.Mathematics;
using VL.Core;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// View that scrolls its content (QtQuick.Controls ScrollView, style Basic). The children lie free in it like in a Group; the
    /// scrollable area is their bounding box. A scroll by the user comes as EVENT_VALUE (vec2, logical pixels, converted to units by
    /// the feedback) into <see cref="Element.Feedback"/>; SET VALUE is never echoed.
    /// </summary>
    internal sealed class ScrollView : Container
    {
        public ScrollView() : base(ElementType.ScrollView) { }
        internal ScrollView(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.ScrollView, common, feedback) { }

        /// <summary>Offset of the content in units (0, 0 = top left); QtNative keeps it inside the content.</summary>
        public Vector2 ScrollPosition { get; init; }

        public ScrollBarPolicy HorizontalScrollBar { get; init; } = ScrollBarPolicy.AsNeeded;

        public ScrollBarPolicy VerticalScrollBar { get; init; } = ScrollBarPolicy.AsNeeded;

        public ScrollBarKind ScrollBarKind { get; init; } = ScrollBarKind.Bar;

        /// <summary>Space between the edge and the content in units; unset = the style's.</summary>
        public Optional<float> Padding { get; init; }

        /// <summary>False greys the view out; it then takes no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
