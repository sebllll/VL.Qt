using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>A tab of a <see cref="TabBar"/> (QtQuick.Controls TabButton, style Basic). It reports nothing itself: the TabBar reports
    /// the current tab.</summary>
    internal sealed class TabButton : Element
    {
        public TabButton() : base(ElementType.TabButton) { }
        internal TabButton(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.TabButton, common, feedback) { }

        /// <summary>On (default): Size is ignored and the implicit size applies (text + padding of the style). Off: Size counts.</summary>
        public bool AutoSize { get; init; } = true;

        public string Text { get; init; } = string.Empty;

        /// <summary>False greys the tab out; it then cannot be chosen.</summary>
        public bool Enabled { get; init; } = true;
    }
}
