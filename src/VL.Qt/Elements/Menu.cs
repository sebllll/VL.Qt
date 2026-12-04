using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Menu (QtQuick.Controls Menu, style Basic). On its own it is a popup at the place of its element in the tree, like
    /// <see cref="Popup"/>: it takes no space in a Row, Column or Group frame. As a child of a Menu it is a submenu, as a child of a
    /// <see cref="MenuBar"/> one of its menus; <see cref="Title"/> is then its entry. The children are its items
    /// (<see cref="MenuItem"/>, <see cref="MenuSeparator"/>, submenus). An open or close by Qt (a MenuBar entry, a submenu on hover,
    /// a triggered item, Escape, a press outside) comes as EVENT_VALUE (bool) into <see cref="Element.Feedback"/>; SET VALUE is never
    /// echoed.
    /// </summary>
    internal sealed class Menu : Container
    {
        public Menu() : base(ElementType.Menu) { }
        internal Menu(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.Menu, common, feedback) { }

        public bool Open { get; init; }

        /// <summary>Entry of the menu in a MenuBar or, as a submenu, in its parent Menu.</summary>
        public string Title { get; init; } = string.Empty;

        /// <summary>What closes it besides <see cref="Open"/> (default Escape and a press outside, like Qt).</summary>
        public ClosePolicy ClosePolicy { get; init; } = ClosePolicy.Escape | ClosePolicy.ClickOutside;

        /// <summary>False greys the items out; they then take no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
