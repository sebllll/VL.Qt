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
    /// Asks for a color, with the dialog of the system where it has one. Open shows it with Color selected; the chosen color comes out
    /// when the user accepts, a cancel keeps the last one. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Dialogs ColorDialog: native on macOS, else Qt's own dialog in the window. That one is not modal: the window stays
    /// usable while it is open. Its eye dropper picks a color from the windows of the app only, not from the desktop or other apps.</remarks>
    [ProcessNode(Name = "ColorDialog", Category = Categories.WidgetDialogs, Tags = "color picker, choose color, rgba, system dialog")]
    public sealed class ColorDialogNode : IDisposable
    {
        internal readonly record struct Props(bool Open, string Title, Color4 Color, bool ShowAlpha);

        private readonly ElementNodeCore<ColorDialog, Props> _node;
        private readonly DialogState _state = new();
        private Color4? _picked;

        public ColorDialogNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<ColorDialog, Props>(nodeContext, Create);

        internal ColorDialogNode(NodeErrors messages)
            => _node = new ElementNodeCore<ColorDialog, Props>(messages, Create);

        internal static readonly Func<CommonInputs, Props, FeedbackSlot, ColorDialog> Create = static (c, p, slot) => new ColorDialog(c, slot)
            {
                Open = p.Open,
                Title = p.Title,
                Color = p.Color,
                ShowAlpha = p.ShowAlpha,
            };

        internal ElementNodeCore<ColorDialog, Props> Core => _node;

        /// <param name="open">Channel of the open state. A change to true opens the dialog, to false closes it; a close by the user is
        /// written into it (author "Qt"). A plain value or an IOBox on the pin is the start value and sets the state whenever it changes.</param>
        /// <param name="title">Title of the dialog window; empty: the platform's.</param>
        /// <param name="color">Color selected when the dialog opens.</param>
        /// <param name="showAlpha">On: alpha can be chosen too. Off: the chosen color is opaque.</param>
        /// <param name="value">True while the dialog is open. Works without a channel too.</param>
        /// <param name="result">Accepted or Rejected when the dialog closed last; None again when it opens.</param>
        /// <param name="hasChanged">True for one frame when the user closed the dialog.</param>
        /// <param name="selectedColor">The color chosen last; Color until the user accepted once.</param>
        /// <returns>The dialog as an element: connect it to Renderer [Qt] or a Group of the window it belongs to. It takes no room.</returns>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [DefaultValue(null)] IChannel<bool>? open,
            [DefaultValue("")] string title,
            [DefaultValue("1, 1, 1, 1")] Color4 color,
            bool showAlpha,
            out bool value,
            out Color4 selectedColor,
            out DialogResult result,
            out bool hasChanged)
        {
            if (_node.Feedback.TakeDialogSelection() is Color4 picked)
                _picked = picked;
            value = _state.Update(open, null, null, _node.Feedback);
            result = _state.Result;
            hasChanged = _state.HasChanged;
            selectedColor = _picked ?? color;
            return _node.Describe(SystemDialogInputs.Common, new Props(value, title ?? string.Empty, color, showAlpha), out _, out _);
        }

        public void Dispose() => _node.Dispose();
    }
}
