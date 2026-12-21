using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>Dialog that picks a folder (QtQuick.Dialogs FolderDialog); the selection is a list of one local path.</summary>
    internal sealed class FolderDialog : SystemDialog
    {
        public FolderDialog() : base(ElementType.FolderDialog) { }
        internal FolderDialog(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.FolderDialog, common, feedback) { }

        /// <summary>Local path of the start folder; empty: the platform's.</summary>
        public string CurrentFolder { get; init; } = string.Empty;
    }
}
