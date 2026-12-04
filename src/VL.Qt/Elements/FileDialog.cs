using VL.Lib.Collections;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>Dialog that picks files to open or a file to save (QtQuick.Dialogs FileDialog); the selection is a list of local paths.</summary>
    internal sealed class FileDialog : SystemDialog
    {
        public FileDialog() : base(ElementType.FileDialog) { }
        internal FileDialog(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.FileDialog, common, feedback) { }

        public FileDialogMode FileMode { get; init; } = FileDialogMode.Open;

        /// <summary>Name filters like "Images (*.png *.jpg)"; empty: all files (never null).</summary>
        public Spread<string> NameFilters { get; init; } = Spread<string>.Empty;

        /// <summary>Local path of the start folder; empty: the platform's.</summary>
        public string CurrentFolder { get; init; } = string.Empty;

        /// <summary>Local path or file name selected at the start (save: the suggested name); empty: none.</summary>
        public string SelectedFile { get; init; } = string.Empty;
    }
}
