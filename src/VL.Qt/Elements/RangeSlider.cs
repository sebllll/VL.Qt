using Stride.Core.Mathematics;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Slider with two handles for a range (QtQuick.Controls RangeSlider, style Basic). User changes of either handle come
    /// from Qt's <c>moved</c> as EVENT_VALUE (vec2: From, To) into <see cref="Element.Feedback"/>; SET VALUE (vec2) is never
    /// echoed. Defaults match QtNative (0…1, continuous, range 0…1).
    /// </summary>
    internal sealed class RangeSlider : Element
    {
        public RangeSlider() : base(ElementType.RangeSlider) { }
        internal RangeSlider(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.RangeSlider, common, feedback) { }

        /// <summary>On (default): Size is ignored and the implicit size applies. Off: Size counts.</summary>
        public bool AutoSize { get; init; } = true;

        /// <summary>X = From, Y = To. Kept clamped to Minimum…Maximum with From &lt;= To, as Qt does without an event.</summary>
        public Vector2 Value { get; init; } = new Vector2(0, 1);

        public float Minimum { get; init; }

        public float Maximum { get; init; } = 1;

        /// <summary>Step size; 0 = continuous.</summary>
        public float Step { get; init; }

        public SliderOrientation Orientation { get; init; } = SliderOrientation.Horizontal;

        /// <summary>False greys the slider out; it then takes no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
