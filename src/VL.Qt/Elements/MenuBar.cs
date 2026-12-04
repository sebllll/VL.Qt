using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Bar of menus (QtQuick.Controls MenuBar, style Basic) that sits in the layout like any widget. The children are its
    /// <see cref="Menu"/>s: the title of each is an entry of the bar, and the menu opens below it. No events of its own.
    /// </summary>
    internal sealed class MenuBar : Container
    {
        public MenuBar() : base(ElementType.MenuBar) { }
        internal MenuBar(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.MenuBar, common, feedback) { }

        /// <summary>False greys the bar out; it then opens no menu.</summary>
        public bool Enabled { get; init; } = true;
    }
}
