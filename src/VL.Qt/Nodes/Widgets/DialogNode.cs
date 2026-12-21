using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Core.Import;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Model;
using VL.Qt.Elements;
using VL.Qt.Styles;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// Dialog in the middle of the window with a title, the content and a bar of standard buttons, drawn over everything else
    /// wherever it is connected in the scene. Open shows and hides it. Ok, Save, Yes, Retry and Ignore close it as Accepted; Cancel,
    /// Close, No, Abort, Escape and a click outside (Close Policy) close it as Rejected; Apply, Reset, Discard and Help leave it open.
    /// A close goes into Open (author "Qt") and to Value; Result and Clicked Button report it. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls Dialog, style Basic, shown in the window overlay.</remarks>
    [ProcessNode(Name = "Dialog", Category = Categories.WidgetPopup, Tags = "modal, message box, confirm, alert, ok cancel, popup, overlay")]
    public sealed class DialogNode : IDisposable
    {
        internal readonly record struct Props(ImmutableArray<Element> Children, bool Open, string Title, DialogButton StandardButtons, bool Modal,
            ClosePolicy ClosePolicy, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<Dialog, Props> _node;
        private readonly ChildrenInput _children;
        private readonly DialogState _state = new();

        public DialogNode(NodeContext nodeContext)
        {
            _node = new ElementNodeCore<Dialog, Props>(nodeContext, Create);
            _children = new ChildrenInput(_node.Messages);
        }

        internal DialogNode(NodeErrors messages)
        {
            _node = new ElementNodeCore<Dialog, Props>(messages, Create);
            _children = new ChildrenInput(_node.Messages);
        }

        internal static readonly Func<CommonInputs, Props, FeedbackSlot, Dialog> Create = static (c, p, slot) => new Dialog(c, slot)
            {
                Style = p.Style,
                Children = p.Children,
                AutoSize = p.AutoSize,
                Open = p.Open,
                Title = p.Title,
                StandardButtons = p.StandardButtons,
                Modal = p.Modal,
                ClosePolicy = p.ClosePolicy,
                Enabled = p.Enabled,
            };

        internal ElementNodeCore<Dialog, Props> Core => _node;
        internal ChildrenInput Children => _children;

        /// <param name="children">The content of the dialog between title and buttons, in order; self-made widgets (IStylable) are built
        /// with the style resolved here. Unconnected inputs are skipped.</param>
        /// <param name="size">Size of the dialog in units while Auto Size is off, title and buttons included.</param>
        /// <param name="autoSize">On: Size is ignored and the dialog takes the size of its content, title and buttons. Off: Size counts.</param>
        /// <param name="open">Channel of the open state. Changes from the patch show and hide the dialog; a close by a button, Escape or
        /// a click outside is written into it (author "Qt"). A plain value or an IOBox on the pin is the start value and sets the state
        /// whenever it changes. If the patch and the user change it in the same frame, the user wins.</param>
        /// <param name="title">Title at the top of the dialog; empty: no title bar.</param>
        /// <param name="standardButtons">Buttons at the bottom of the dialog; None: no button bar.</param>
        /// <param name="modal">On: the rest of the window is dimmed and takes no input while the dialog is open. Off: it stays usable.</param>
        /// <param name="closePolicy">What closes the dialog besides Open and its buttons: Escape, a click outside, both or None. Both
        /// close it as Rejected.</param>
        /// <param name="enabled">False greys the content and the buttons out; they then take no input.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <param name="style">Look of the widget; the children and the buttons inherit it too. Unset fields come from the enclosing
        /// Group's style, else from the base style.</param>
        /// <param name="onResult">Optional channel: receives Accepted or Rejected each time the dialog closes, and None when it opens
        /// (author "Qt").</param>
        /// <param name="onClickedButton">Optional channel: receives the button of each click, also the same button twice, and None for a
        /// close by Escape or a click outside (author "Qt").</param>
        /// <param name="value">True while the dialog is open. Works without a channel too.</param>
        /// <param name="result">How the dialog was closed last; None again when it opens.</param>
        /// <param name="clickedButton">Button clicked last; None after Escape or a click outside, and again when the dialog opens.</param>
        /// <param name="hasChanged">True for one frame when the user clicked a button or closed the dialog since the last frame.</param>
        /// <param name="measuredSize">Size of the dialog in units (last frame).</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Name = "Input", PinGroupKind = PinGroupKind.Collection, PinGroupDefaultCount = 2)] Spread<IElement?> children,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("4, 3")] Vector2 size,
            [DefaultValue(null)] IChannel<bool>? open,
            [DefaultValue("")] string title,
            [DefaultValue(typeof(DialogButton), "Ok, Cancel")] DialogButton standardButtons,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool modal,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(ClosePolicy), "Escape, ClickOutside")] ClosePolicy closePolicy,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            [Pin(Name = "Result", Visibility = PinVisibility.Optional), DefaultValue(null)] IChannel<DialogResult>? onResult,
            [Pin(Name = "Clicked Button", Visibility = PinVisibility.Optional), DefaultValue(null)] IChannel<DialogButton>? onClickedButton,
            out bool value,
            out DialogResult result,
            out DialogButton clickedButton,
            out bool hasChanged,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize)
        {
            value = _state.Update(open, onResult, onClickedButton, _node.Feedback);
            result = _state.Result;
            clickedButton = _state.ClickedButton;
            hasChanged = _state.HasChanged;
            // A dialog lies in the middle of the window overlay: Transform, Anchor, Clip, Debug and Effect of a tree element do not apply.
            return _node.Describe(
                new CommonInputs(size, Matrix.Identity, RectangleAnchor.TopLeft, opacity, false, false, interaction, null),
                new Props(_children.Update(children), value, title ?? string.Empty, standardButtons, modal, closePolicy, enabled, autoSize, style),
                out measuredSize, out _);
        }

        public void Dispose()
        {
            _children.Dispose();
            _node.Dispose();
        }
    }
}
