using System;
using System.ComponentModel;
using VL.Core;
using VL.Core.Import;
using VL.Lib.Collections;
using VL.Lib.IO;
using VL.Lib.Reactive;
using VL.Model;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// Reports the keys pressed while the element has the keyboard focus. The element takes the focus when it is pressed
    /// (mouse, touch, pen) or on Focus, and loses it on a press outside or when another element takes it. Keys go to the
    /// focused element only, and a key the node reports goes no further. Esc is a key like any other. The keys of the
    /// renderer (Enable Keyboard Shortcuts) never arrive. Connect Output to the Interaction pin of an element, or chain it
    /// with other interaction nodes. Values arrive one frame later.
    /// </summary>
    /// <tags>keyboard, key, keys, focus, shortcut, arrow keys, hotkey, key down, key up</tags>
    [ProcessNode(Name = "Key", Category = Categories.Interaction)]
    public sealed class KeyNode : IDisposable
    {
        internal readonly record struct Props(bool FocusOnPress, bool TakeFocus);

        private readonly InteractionNodeCore<Props> _node;

        public KeyNode(NodeContext nodeContext)
            => _node = new InteractionNodeCore<Props>(nodeContext, Create);

        internal KeyNode(NodeErrors messages)
            => _node = new InteractionNodeCore<Props>(messages, Create);

        private static readonly Func<Interaction?, Props, FeedbackSlot, Interaction> Create
            = static (previous, p, slot) => new KeyInteraction(previous, slot, p.FocusOnPress, p.TakeFocus);

        internal InteractionNodeCore<Props> Core => _node;

        /// <summary>Adds a key handler to the interaction chain and makes the element focusable.</summary>
        /// <param name="input">Interaction chain to extend (other interaction nodes); the order does not matter.</param>
        /// <param name="onKeyDown">Optional channel: receives one value per key press, the key combined with the modifiers held
        /// (Shift, Control, Alt), e.g. Control, S (author "Qt"). Keys without a vvvv key are not reported.</param>
        /// <param name="isFocused">Optional channel: true while the element (or an item of its QML file) has the keyboard focus and
        /// its window or texture has the focus (written by Qt, author "Qt").</param>
        /// <param name="focus">Gives the element the keyboard focus when it changes from false to true.</param>
        /// <param name="onKeyUp">Optional channel: receives one value per key release, like On Key Down (author "Qt").</param>
        /// <param name="pressedKeys">Optional channel: the keys held down on the element, without modifier flags, in the order they
        /// were pressed; empty when the focus goes (written on change by Qt, author "Qt").</param>
        /// <param name="autoRepeat">On: a held key repeats On Key Down at the system's repeat rate. Off: one value per press.</param>
        /// <param name="focusOnPress">On: a press on the element gives it the keyboard focus. Off: only Focus does.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='interaction']/returns"/>
        [return: Pin(Name = "Output")]
        public Interaction Update(
            Interaction? input,
            [DefaultValue(null)] IChannel<Keys>? onKeyDown,
            [DefaultValue(null)] IChannel<bool>? isFocused,
            bool focus,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(null)] IChannel<Keys>? onKeyUp,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(null)] IChannel<Spread<Keys>>? pressedKeys,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(false)] bool autoRepeat,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool focusOnPress)
        {
            // TODO: Pull the key records and the focus from the feedback into the channels.
            return _node.Describe(input, new Props(focusOnPress, focus));
        }

        public void Dispose() => _node.Dispose();
    }
}
