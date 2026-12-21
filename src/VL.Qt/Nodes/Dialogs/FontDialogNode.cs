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
    /// Asks for a font (family, size, weight, italic), with the dialog of the system where it has one. Open shows it with Font
    /// selected; the chosen font comes out when the user accepts, a cancel keeps the last one. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Dialogs FontDialog: native on macOS, else Qt's own dialog in the window.</remarks>
    [ProcessNode(Name = "FontDialog", Category = Categories.WidgetDialogs, Tags = "font picker, typeface, choose font, system dialog")]
    public sealed class FontDialogNode : IDisposable
    {
        internal readonly record struct Props(bool Open, string Title, Font Font);

        private static readonly Font s_defaultFont = new();

        private readonly ElementNodeCore<FontDialog, Props> _node;
        private readonly DialogState _state = new();
        private Font? _picked;

        public FontDialogNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<FontDialog, Props>(nodeContext, Create);

        internal FontDialogNode(NodeErrors messages)
            => _node = new ElementNodeCore<FontDialog, Props>(messages, Create);

        internal static readonly Func<CommonInputs, Props, FeedbackSlot, FontDialog> Create = static (c, p, slot) => new FontDialog(c, slot)
            {
                Open = p.Open,
                Title = p.Title,
                Font = p.Font,
            };

        internal ElementNodeCore<FontDialog, Props> Core => _node;

        /// <param name="open">Channel of the open state. A change to true opens the dialog, to false closes it; a close by the user is
        /// written into it (author "Qt"). A plain value or an IOBox on the pin is the start value and sets the state whenever it changes.</param>
        /// <param name="title">Title of the dialog window; empty: the platform's.</param>
        /// <param name="font">Font selected when the dialog opens (the Font node makes one); none: the default font of Text.</param>
        /// <param name="value">True while the dialog is open. Works without a channel too.</param>
        /// <param name="result">Accepted or Rejected when the dialog closed last; None again when it opens.</param>
        /// <param name="hasChanged">True for one frame when the user closed the dialog.</param>
        /// <param name="selectedFont">The font chosen last, its size in units like at Text; Font until the user accepted once.</param>
        /// <returns>The dialog as an element: connect it to Renderer [Qt] or a Group of the window it belongs to. It takes no room.</returns>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [DefaultValue(null)] IChannel<bool>? open,
            [DefaultValue("")] string title,
            Font? font,
            out bool value,
            out Font selectedFont,
            out DialogResult result,
            out bool hasChanged)
        {
            if (_node.Feedback.TakeDialogSelection() is Font picked)
                _picked = picked;
            value = _state.Update(open, null, null, _node.Feedback);
            result = _state.Result;
            hasChanged = _state.HasChanged;
            var start = font ?? s_defaultFont;
            selectedFont = _picked ?? start;
            return _node.Describe(SystemDialogInputs.Common, new Props(value, title ?? string.Empty, start), out _, out _);
        }

        public void Dispose() => _node.Dispose();
    }
}
