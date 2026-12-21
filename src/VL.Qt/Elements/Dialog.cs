using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Dialog centered in the window, drawn over everything else in the window overlay (QtQuick.Controls Dialog, style Basic),
    /// wherever it sits in the tree. The children are its content, between the title and the button bar. A close by Qt comes as
    /// EVENT_VALUE (bool false), every button click and close as EVENT_DIALOG into <see cref="Element.Feedback"/>; SET VALUE is
    /// never echoed.
    /// </summary>
    internal sealed class Dialog : Container
    {
        public Dialog() : base(ElementType.Dialog) { }
        internal Dialog(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.Dialog, common, feedback) { }

        public bool Open { get; init; }

        /// <summary>Title in the header; empty: no header.</summary>
        public string Title { get; init; } = string.Empty;

        /// <summary>Buttons of the button bar (default Ok and Cancel); None: no button bar.</summary>
        public DialogButton StandardButtons { get; init; } = DialogButton.Ok | DialogButton.Cancel;

        /// <summary>On (default): the rest of the window is dimmed and takes no input while the dialog is open.</summary>
        public bool Modal { get; init; } = true;

        /// <summary>What closes it besides <see cref="Open"/> and its buttons (default Escape and a press outside, like Qt).</summary>
        public ClosePolicy ClosePolicy { get; init; } = ClosePolicy.Escape | ClosePolicy.ClickOutside;

        /// <summary>False greys the content and the buttons out; they then take no input.</summary>
        public bool Enabled { get; init; } = true;
    }
}
