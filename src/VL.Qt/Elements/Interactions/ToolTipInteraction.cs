using VL.Qt.Wire;

namespace VL.Qt.Elements
{
    /// <summary>
    /// ToolTip handler (QtQuick.Controls ToolTip at the item): shows <see cref="Text"/> above the element while the pointer
    /// hovers it, after <see cref="Delay"/>; reports its visibility as EVENT_VALUE (bool).
    /// </summary>
    internal sealed class ToolTipInteraction : Interaction
    {
        /// <summary>QtNative's default of <see cref="Delay"/> in seconds.</summary>
        public const float DefaultDelay = 0.5f;

        public ToolTipInteraction(Interaction? previous, FeedbackSlot feedback, string text, float delay, float timeout, bool visible)
            : base(Protocol.ElementType.ToolTipHandler, previous, feedback)
        {
            Text = text;
            Delay = delay;
            Timeout = timeout;
            Visible = visible;
        }

        /// <summary>Text of the tip (<see cref="Protocol.PropertyId.Text"/>).</summary>
        public string Text { get; }

        /// <summary>Seconds of hover until the tip shows (<see cref="Protocol.PropertyId.Delay"/>).</summary>
        public float Delay { get; }

        /// <summary>Seconds until the tip hides again, 0: while the hover lasts (<see cref="Protocol.PropertyId.Timeout"/>).</summary>
        public float Timeout { get; }

        /// <summary>Shows or hides the tip (<see cref="Protocol.PropertyId.Value"/>).</summary>
        public bool Visible { get; }
    }
}
