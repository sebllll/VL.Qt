using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Bar that shows a value between <see cref="From"/> and <see cref="To"/> (QtQuick.Controls ProgressBar, style Basic).
    /// Display only: it sends no events. Defaults match QtNative (0…1, determinate).
    /// </summary>
    internal sealed class ProgressBar : Element
    {
        public ProgressBar() : base(ElementType.ProgressBar) { }
        internal ProgressBar(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.ProgressBar, common, feedback) { }

        /// <summary>On (default): Size is ignored and the implicit size applies. Off: Size counts.</summary>
        public bool AutoSize { get; init; } = true;

        /// <summary>The value shown; QtNative clamps it to From…To.</summary>
        public float Value { get; init; }

        /// <summary>Value of the empty bar (wire: MINIMUM).</summary>
        public float From { get; init; }

        /// <summary>Value of the full bar (wire: MAXIMUM).</summary>
        public float To { get; init; } = 1f;

        /// <summary>On: a busy animation instead of the value, for work of unknown length.</summary>
        public bool Indeterminate { get; init; }

        /// <summary>False greys the bar out.</summary>
        public bool Enabled { get; init; } = true;
    }
}