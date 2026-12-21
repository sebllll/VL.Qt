using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Radio button (QtQuick.Controls RadioButton, style Basic, not auto-exclusive). The RadioButton node. The group lives
    /// in the patch (one channel for all radios): a click comes as EVENT_CLICK into <see cref="Element.Feedback"/>, the
    /// node decides <see cref="Checked"/> and sends it as VALUE (bool).
    /// </summary>
    internal sealed class RadioButton : Element
    {
        public RadioButton() : base(ElementType.RadioButton) { }
        internal RadioButton(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.RadioButton, common, feedback) { }

        /// <summary>On (default): Size is ignored and the implicit size applies (indicator + text). Off: Size counts.</summary>
        public bool AutoSize { get; init; } = true;

        public string Text { get; init; } = string.Empty;

        /// <summary>Checked state, decided by the node (index of the radio equals the channel's value).</summary>
        public bool Checked { get; init; }

        /// <summary>False greys the radio out; it then sends no clicks.</summary>
        public bool Enabled { get; init; } = true;
    }
}
