using System;
using System.ComponentModel;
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
    /// Asks for a folder, with the dialog of the system where it has one. Open shows it; the chosen folder comes out when the user
    /// accepts, a cancel keeps the last one. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Dialogs FolderDialog: native on Windows and macOS, else Qt's own dialog in the window.</remarks>
    [ProcessNode(Name = "FolderDialog", Category = Categories.WidgetDialogs, Tags = "directory, browse, folder picker, path, system dialog")]
    public sealed class FolderDialogNode : IDisposable
    {
        internal readonly record struct Props(bool Open, string Title, string CurrentFolder);

        private readonly ElementNodeCore<FolderDialog, Props> _node;
        private readonly DialogState _state = new();
        private Path _path = new(string.Empty);

        public FolderDialogNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<FolderDialog, Props>(nodeContext, Create);

        internal FolderDialogNode(NodeErrors messages)
            => _node = new ElementNodeCore<FolderDialog, Props>(messages, Create);

        internal static readonly Func<CommonInputs, Props, FeedbackSlot, FolderDialog> Create = static (c, p, slot) => new FolderDialog(c, slot)
            {
                Open = p.Open,
                Title = p.Title,
                CurrentFolder = p.CurrentFolder,
            };

        internal ElementNodeCore<FolderDialog, Props> Core => _node;

        /// <param name="open">Channel of the open state. A change to true opens the dialog, to false closes it; a close by the user is
        /// written into it (author "Qt"). A plain value or an IOBox on the pin is the start value and sets the state whenever it changes.</param>
        /// <param name="title">Title of the dialog window; empty: the platform's.</param>
        /// <param name="currentFolder">Folder shown when the dialog opens; empty: the system's choice.</param>
        /// <param name="value">True while the dialog is open. Works without a channel too.</param>
        /// <param name="result">Accepted or Rejected when the dialog closed last; None again when it opens.</param>
        /// <param name="hasChanged">True for one frame when the user closed the dialog.</param>
        /// <param name="path">The folder chosen last; empty until the user accepted once.</param>
        /// <returns>The dialog as an element: connect it to Renderer [Qt] or a Group of the window it belongs to. It takes no room.</returns>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [DefaultValue(null)] IChannel<bool>? open,
            [DefaultValue("")] string title,
            Path? currentFolder,
            out bool value,
            out Path path,
            out DialogResult result,
            out bool hasChanged)
        {
            if (_node.Feedback.TakeDialogSelection() is Spread<string> { Count: > 0 } picked)
                _path = new Path(picked[0]);
            value = _state.Update(open, null, null, _node.Feedback);
            result = _state.Result;
            hasChanged = _state.HasChanged;
            path = _path;
            return _node.Describe(SystemDialogInputs.Common,
                new Props(value, title ?? string.Empty, currentFolder?.Value ?? string.Empty),
                out _, out _);
        }

        public void Dispose() => _node.Dispose();
    }
}
