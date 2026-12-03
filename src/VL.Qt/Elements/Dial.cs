using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Rotary knob (QtQuick.Controls Dial, style Basic). User changes come from Qt's <c>moved</c> as EVENT_VALUE (f32)
    /// into <see cref="Element.Feedback"/>; SET VALUE is never echoed. Defaults match QtNative (0…1, continuous).
    /// </summary>
    internal sealed class Dial : Element
    {
        public Dial() : base(ElementType.Dial) { }
        internal Dial(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.Dial, common, feedback) { }

        /// <summary>On (default): Size is ignored and the implicit size applies. Off: Size counts.</summary>
        public bool AutoSize { get; init; } = true;

        /// <summary>Current value. Qt clamps it to Minimum…Maximum without an event, so it is kept clamped here too.</summary>
        public float Value { get; init; }

        public float Minimum { get; init; }

        public float Maximum { get; init; } = 1;

        /// <summary>Step size; 0 = continuous.</summary>
        public float Step { get; init; }

        /// <summary>Turning past Maximum continues at Minimum and the other way round.</summary>
        public bool Wrap { get; init; }

        public DialInputMode InputMode { get; init; } = DialInputMode.Circular;

        /// <summary>False greys the dial out; it then takes no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
