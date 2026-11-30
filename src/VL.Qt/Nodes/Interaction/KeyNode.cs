using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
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
        private readonly List<KeyRecord> _records = new();
        private readonly List<Keys> _downs = new();
        private readonly List<Keys> _ups = new();
        // Held keys without modifier flags, in press order.
        private readonly List<Keys> _pressed = new();
        private IChannel<bool>? _isFocused;
        private bool _lastIsFocused;
        private IChannel<Spread<Keys>>? _pressedChannel;
        private bool _pressedChanged;
        private bool _lastFocus;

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
            // Focus is a request: true for the frame of a rising edge, then false again.
            var output = _node.Describe(input, new Props(focusOnPress, focus && !_lastFocus));
            _lastFocus = focus;

            // Pull: state of the last pump (1 frame latency). The records are taken every frame, also without a channel, so
            // they do not pile up.
            var feedback = _node.Feedback;
            _records.Clear();
            feedback.TakeKeys(_records);
            _downs.Clear();
            _ups.Clear();
            foreach (var record in _records)
                Apply(record, autoRepeat);

            bool focused = feedback.IsFocused();
            if (!focused && _pressed.Count > 0)
            {
                _pressed.Clear(); // no key stays held when the focus goes
                _pressedChanged = true;
            }

            FeedbackChannels.WriteEvents(onKeyDown, CollectionsMarshal.AsSpan(_downs));
            FeedbackChannels.WriteEvents(onKeyUp, CollectionsMarshal.AsSpan(_ups));
            WritePressed(pressedKeys);
            FeedbackChannels.WriteState(isFocused, ref _isFocused, ref _lastIsFocused, focused);

            return output;
        }

        private void Apply(in KeyRecord record, bool autoRepeat)
        {
            var code = record.Key & Keys.KeyCode;
            if (record.Release)
            {
                // A repeated release belongs to a key that is still held.
                if (record.AutoRepeat)
                    return;
                _ups.Add(record.Key);
                if (_pressed.Remove(code))
                    _pressedChanged = true;
                return;
            }
            if (record.AutoRepeat && !autoRepeat)
                return;
            _downs.Add(record.Key);
            if (!_pressed.Contains(code))
            {
                _pressed.Add(code);
                _pressedChanged = true;
            }
        }

        /// <summary>Writes the held keys on change, and when the channel is another one than last time.</summary>
        private void WritePressed(IChannel<Spread<Keys>>? channel)
        {
            if (!channel.IsValid())
            {
                _pressedChannel = null;
                return;
            }
            if (ReferenceEquals(channel, _pressedChannel) && !_pressedChanged)
                return;
            _pressedChannel = channel;
            _pressedChanged = false;
            channel.SetValueAndAuthor(_pressed.ToSpread(), ChannelAuthors.QtChannelAuthor);
        }

        public void Dispose() => _node.Dispose();
    }
}
