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
    /// Shows a message with buttons, with the message box of the system where it has one. Open shows it; Result and Clicked Button
    /// tell how the user closed it. Ok, Save, Yes, Retry and Ignore close it as Accepted, Cancel, Close, No and Abort as Rejected.
    /// Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Dialogs MessageDialog: native on Windows and macOS, else Qt's own dialog in the window.</remarks>
    [ProcessNode(Name = "MessageDialog", Category = Categories.WidgetDialogs, Tags = "message box, alert, confirm, ok cancel, yes no, system dialog")]
    public sealed class MessageDialogNode : IDisposable
    {
        internal readonly record struct Props(bool Open, string Title, string Text, string InformativeText, string DetailedText,
            DialogButton StandardButtons);

        private readonly ElementNodeCore<MessageDialog, Props> _node;
        private readonly DialogState _state = new();

        public MessageDialogNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<MessageDialog, Props>(nodeContext, Create);

        internal MessageDialogNode(NodeErrors messages)
            => _node = new ElementNodeCore<MessageDialog, Props>(messages, Create);

        internal static readonly Func<CommonInputs, Props, FeedbackSlot, MessageDialog> Create = static (c, p, slot) => new MessageDialog(c, slot)
            {
                Open = p.Open,
                Title = p.Title,
                Text = p.Text,
                InformativeText = p.InformativeText,
                DetailedText = p.DetailedText,
                StandardButtons = p.StandardButtons,
            };

        internal ElementNodeCore<MessageDialog, Props> Core => _node;

        /// <param name="open">Channel of the open state. A change to true opens the dialog, to false closes it; a close by the user is
        /// written into it (author "Qt"). A plain value or an IOBox on the pin is the start value and sets the state whenever it changes.</param>
        /// <param name="title">Title of the dialog window; empty: the platform's.</param>
        /// <param name="text">The message.</param>
        /// <param name="informativeText">Further text below the message; empty: none.</param>
        /// <param name="detailedText">Text the user can show with a details button; empty: no such button.</param>
        /// <param name="standardButtons">Buttons of the message box.</param>
        /// <param name="onResult">Optional channel: receives Accepted or Rejected each time the dialog closes, and None when it opens
        /// (author "Qt").</param>
        /// <param name="onClickedButton">Optional channel: receives the button of each close, also the same button twice (author "Qt").</param>
        /// <param name="value">True while the dialog is open. Works without a channel too.</param>
        /// <param name="result">Accepted or Rejected when the dialog closed last; None again when it opens.</param>
        /// <param name="hasChanged">True for one frame when the user closed the dialog.</param>
        /// <param name="clickedButton">Button clicked last; None when the dialog was closed otherwise, and again when it opens.</param>
        /// <returns>The dialog as an element: connect it to Renderer [Qt] or a Group of the window it belongs to. It takes no room.</returns>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [DefaultValue(null)] IChannel<bool>? open,
            [DefaultValue("")] string title,
            [DefaultValue("")] string text,
            [DefaultValue("")] string informativeText,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("")] string detailedText,
            [DefaultValue(typeof(DialogButton), nameof(DialogButton.Ok))] DialogButton standardButtons,
            [Pin(Name = "Result", Visibility = PinVisibility.Optional), DefaultValue(null)] IChannel<DialogResult>? onResult,
            [Pin(Name = "Clicked Button", Visibility = PinVisibility.Optional), DefaultValue(null)] IChannel<DialogButton>? onClickedButton,
            out bool value,
            out DialogResult result,
            out DialogButton clickedButton,
            out bool hasChanged)
        {
            value = _state.Update(open, onResult, onClickedButton, _node.Feedback);
            result = _state.Result;
            clickedButton = _state.ClickedButton;
            hasChanged = _state.HasChanged;
            return _node.Describe(SystemDialogInputs.Common,
                new Props(value, title ?? string.Empty, text ?? string.Empty, informativeText ?? string.Empty, detailedText ?? string.Empty,
                    standardButtons),
                out _, out _);
        }

        public void Dispose() => _node.Dispose();
    }
}
