using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Panel that slides in from an edge of the window over everything else (QtQuick.Controls Drawer, style Basic), wherever
    /// it sits in the tree. The children are its content. An open or close by the user (edge drag, Escape, a press outside)
    /// comes as EVENT_VALUE (bool open) into <see cref="Element.Feedback"/>; SET VALUE is never echoed.
    /// <see cref="Element.Size"/> gives the width (Left, Right) or the height (Top, Bottom) while Auto Size is off.
    /// </summary>
    internal sealed class Drawer : Container
    {
        public Drawer() : base(ElementType.Drawer) { }
        internal Drawer(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.Drawer, common, feedback) { }

        public bool Open { get; init; }

        public DrawerEdge Edge { get; init; } = DrawerEdge.Left;

        /// <summary>On (Qt's default): the user opens it by dragging from the edge and closes it by dragging, Escape or a press outside.</summary>
        public bool Interactive { get; init; } = true;

        /// <summary>On (Qt's default): the rest of the window is dimmed and takes no input while the drawer is open.</summary>
        public bool Modal { get; init; } = true;

        /// <summary>False greys the content out; it then takes no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
