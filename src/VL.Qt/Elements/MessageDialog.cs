using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>Message box with buttons (QtQuick.Dialogs MessageDialog); the clicked button comes in EVENT_DIALOG, no selection.</summary>
    internal sealed class MessageDialog : SystemDialog
    {
        public MessageDialog() : base(ElementType.MessageDialog) { }
        internal MessageDialog(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.MessageDialog, common, feedback) { }

        /// <summary>The message.</summary>
        public string Text { get; init; } = string.Empty;

        /// <summary>Text below the message; empty: none.</summary>
        public string InformativeText { get; init; } = string.Empty;

        /// <summary>Text behind a details button; empty: no such button.</summary>
        public string DetailedText { get; init; } = string.Empty;

        /// <summary>Buttons of the message box (default Ok).</summary>
        public DialogButton StandardButtons { get; init; } = DialogButton.Ok;
    }
}
