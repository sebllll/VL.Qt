using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Button that activates after it was held for <see cref="Delay"/> (QtQuick.Controls DelayButton, style Basic, not
    /// checkable). The DelayButton node. The activation comes as EVENT_CLICK, the progress 0..1 as EVENT_VALUE (f32) into
    /// <see cref="Element.Feedback"/>. Lengths in units.
    /// </summary>
    internal sealed class DelayButton : Element
    {
        public DelayButton() : base(ElementType.DelayButton) { }
        internal DelayButton(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.DelayButton, common, feedback) { }

        /// <summary>On (default): Size is ignored and the implicit size applies (text + padding of the style). Off: Size counts.</summary>
        public bool AutoSize { get; init; } = true;

        public string Text { get; init; } = string.Empty;

        /// <summary>Hold time in seconds until activation; Qt's default is 0.3.</summary>
        public float Delay { get; init; } = 0.3f;

        /// <summary>False greys the button out; it then does not activate.</summary>
        public bool Enabled { get; init; } = true;
    }
}
