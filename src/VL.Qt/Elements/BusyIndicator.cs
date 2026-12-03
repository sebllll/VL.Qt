using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Spinning activity indicator (QtQuick.Controls BusyIndicator, style Basic). Display only: it sends no events.
    /// </summary>
    internal sealed class BusyIndicator : Element
    {
        public BusyIndicator() : base(ElementType.BusyIndicator) { }
        internal BusyIndicator(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.BusyIndicator, common, feedback) { }

        /// <summary>On (default): Size is ignored and the implicit size applies. Off: Size counts.</summary>
        public bool AutoSize { get; init; } = true;

        /// <summary>On (default): shown and animated. Off: hidden (it keeps its place in a layout).</summary>
        public bool Running { get; init; } = true;

        /// <summary>False greys the indicator out.</summary>
        public bool Enabled { get; init; } = true;
    }
}