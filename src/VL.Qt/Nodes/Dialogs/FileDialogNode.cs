using System;
using System.ComponentModel;
using System.Linq;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Core.Import;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Model;
using VL.Qt.Elements;
using Path = VL.Lib.IO.Path;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// Asks for files to open or a file to save, with the dialog of the system where it has one. Open shows it; the chosen path comes
    /// out when the user accepts, a cancel keeps the last one. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Dialogs FileDialog: native on Windows and macOS, else Qt's own dialog in the window.</remarks>
    [ProcessNode(Name = "FileDialog", Category = Categories.WidgetDialogs, Tags = "open file, save file, browse, file picker, path, system dialog")]
    public sealed class FileDialogNode : IDisposable
    {
        internal readonly record struct Props(bool Open, string Title, FileDialogMode FileMode, Spread<string> NameFilters, string CurrentFolder,
            string SelectedFile);

        private static readonly Path s_noPath = new(string.Empty);

        private readonly ElementNodeCore<FileDialog, Props> _node;
        private readonly DialogState _state = new();
        private Spread<Path> _paths = Spread<Path>.Empty;

        public FileDialogNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<FileDialog, Props>(nodeContext, Create);

        internal FileDialogNode(NodeErrors messages)
            => _node = new ElementNodeCore<FileDialog, Props>(messages, Create);

        internal static readonly Func<CommonInputs, Props, FeedbackSlot, FileDialog> Create = static (c, p, slot) => new FileDialog(c, slot)
            {
                Open = p.Open,
                Title = p.Title,
                FileMode = p.FileMode,
                NameFilters = p.NameFilters,
                CurrentFolder = p.CurrentFolder,
                SelectedFile = p.SelectedFile,
            };

        internal ElementNodeCore<FileDialog, Props> Core => _node;

        /// <param name="open">Channel of the open state. A change to true opens the dialog, to false closes it; a close by the user is
        /// written into it (author "Qt"). A plain value or an IOBox on the pin is the start value and sets the state whenever it changes.</param>
        /// <param name="title">Title of the dialog window; empty: the platform's.</param>
        /// <param name="fileMode">Open: one existing file. Open Multiple: one or more existing files. Save: a file name, which may not exist yet.</param>
        /// <param name="nameFilters">File types to choose from, like "Images (*.png *.jpg)"; the first is selected. Empty: all files.</param>
        /// <param name="currentFolder">Folder shown when the dialog opens; empty: the system's choice.</param>
        /// <param name="selectedFile">File selected when the dialog opens; with Save the suggested file name.</param>
        /// <param name="value">True while the dialog is open. Works without a channel too.</param>
        /// <param name="result">Accepted or Rejected when the dialog closed last; None again when it opens.</param>
        /// <param name="hasChanged">True for one frame when the user closed the dialog.</param>
        /// <param name="path">The file chosen last (with Open Multiple the first one); empty until the user accepted once.</param>
        /// <param name="paths">All files chosen last (Open Multiple).</param>
        /// <returns>The dialog as an element: connect it to Renderer [Qt] or a Group of the window it belongs to. It takes no room.</returns>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [DefaultValue(null)] IChannel<bool>? open,
            [DefaultValue("")] string title,
            [DefaultValue(typeof(FileDialogMode), nameof(FileDialogMode.Open))] FileDialogMode fileMode,
            Spread<string>? nameFilters,
            Path? currentFolder,
            [Pin(Visibility = PinVisibility.Optional)] Path? selectedFile,
            out bool value,
            out Path path,
            [Pin(Visibility = PinVisibility.Optional)] out Spread<Path> paths,
            out DialogResult result,
            out bool hasChanged)
        {
            if (_node.Feedback.TakeDialogSelection() is Spread<string> picked)
                _paths = picked.Select(static p => new Path(p)).ToSpread();
            value = _state.Update(open, null, null, _node.Feedback);
            result = _state.Result;
            hasChanged = _state.HasChanged;
            paths = _paths;
            path = _paths.Count > 0 ? _paths[0] : s_noPath;
            return _node.Describe(SystemDialogInputs.Common,
                new Props(value, title ?? string.Empty, fileMode, nameFilters ?? Spread<string>.Empty, currentFolder?.Value ?? string.Empty,
                    selectedFile?.Value ?? string.Empty),
                out _, out _);
        }

        public void Dispose() => _node.Dispose();
    }
}
