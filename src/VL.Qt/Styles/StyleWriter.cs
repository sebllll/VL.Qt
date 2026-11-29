using System.Collections.Generic;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Qt.Elements;
using VL.Qt.Wire;

namespace VL.Qt.Styles
{
    /// <summary>
    /// Sends a resolved style: the frame, indicator and track parts as SET_STYLE, the text part as SET_TEXT_STYLES
    /// (<see cref="WriteText"/>). SET_STYLE decision: diff against the style last sent to the element; only
    /// changed (field, state) entries go out. A full send with <see cref="Protocol.StyleSet.Clear"/> happens when nothing
    /// was sent yet (create, resync) or when an entry that was set is unset now (the protocol has no "remove entry").
    /// Unset states are not sent (QtNative falls back to Normal). Allocation-free.
    /// <para>
    /// QtNative falls back from (field, state) to (field, Normal), so per field a reduced form is sent: Normal as set;
    /// another state only if it is set and differs from the Normal value. Diff and the unset rule work on this reduced
    /// form (old vs. new): "Hovered differed, now equals Normal or is unset" counts as a removed entry (full send with
    /// Clear). A style with the same value in all states therefore sends one entry per field.
    /// </para>
    /// </summary>
    internal static class StyleWriter
    {
        /// <summary>
        /// Writes <paramref name="resolved"/> for element <paramref name="id"/>; <paramref name="lastSent"/> = what QtNative
        /// holds (null = nothing). Writes nothing when both are equal. Returns true if a command was written.
        /// </summary>
        public static bool Write(ICommandSink sink, uint id, Style resolved, Style? lastSent)
        {
            if (ReferenceEquals(resolved, lastSent))
                return false;
            var style = WriteStyle(sink, id, resolved, lastSent);
            return WriteText(sink, id, resolved.Text, lastSent?.Text) || style;
        }

        /// <summary>
        /// Writes the text part as SET_TEXT_STYLES, slot = <see cref="StyleState"/>. Decision: the Normal fallback per field
        /// happens here (<see cref="TextStates.Resolve"/>), so every slot carries the complete text style of its state and
        /// QtNative does no fallback between slots. Font size and letter spacing are DIP and go out unconverted
        /// (<see cref="TextStyleWriter.SlotInDip"/>), unlike the Text element. <paramref name="lastSent"/> null = QtNative holds
        /// nothing for the element: the command clears the table first. Allocates only for a state whose fields change.
        /// </summary>
        internal static bool WriteText(ICommandSink sink, uint id, in StateValues<TextStyle> cur, StateValues<TextStyle>? lastSent)
        {
            var writer = new TextStyleWriter(sink, id, clear: lastSent is null);
            var written = false;
            for (var s = StyleState.Normal; s <= StyleState.Checked; s++)
            {
                TextStyle? last = null;
                if (lastSent is { } l)
                {
                    // Same Normal and same own value: the resolved state is unchanged (a TextStyle is immutable).
                    if (SameRef(cur.Normal, l.Normal) && SameRef(cur[s], l[s]))
                        continue;
                    last = TextStates.Resolve(l, s);
                }
                written |= writer.SlotInDip((ushort)s, TextStates.Resolve(cur, s), last);
            }
            writer.End();
            return written;
        }

        private static bool SameRef(in Optional<TextStyle> a, in Optional<TextStyle> b)
            => a.HasValue == b.HasValue && (!a.HasValue || ReferenceEquals(a.Value, b.Value));

        private static bool WriteStyle(ICommandSink sink, uint id, Style resolved, Style? lastSent)
        {
            var changed = false;
            var removed = false;
            if (lastSent is null)
                changed = true;
            else
                Visit(null, resolved, lastSent, false, ref changed, ref removed);

            if (!changed && !removed)
                return false;

            var full = lastSent is null || removed;
            sink.BeginStyle(id, full ? Protocol.StyleSet.Clear : (ushort)0);
            var c = false;
            var r = false;
            Visit(sink, resolved, lastSent, full, ref c, ref r);
            sink.EndStyle();
            return true;
        }

        private static void Visit(ICommandSink? sink, Style cur, Style? last, bool full, ref bool changed, ref bool removed)
        {
            var pass = new Pass(sink, full);
            FrameStyle.Visit(ref pass, cur.Frame, last?.Frame);
            IndicatorStyle.Visit(ref pass, cur.Indicator, last?.Indicator);
            TrackStyle.Visit(ref pass, cur.Track, last?.Track);
            changed = pass.Changed;
            removed = pass.Removed;
        }

        /// <summary>State of one diff pass over a style: where to write, whether to write everything, what was found.</summary>
        internal ref struct Pass
        {
            private readonly ICommandSink? _sink;
            private readonly bool _full;

            public Pass(ICommandSink? sink, bool full)
            {
                _sink = sink;
                _full = full;
                Changed = false;
                Removed = false;
            }

            /// <summary>True if an entry differs from the last sent style.</summary>
            public bool Changed { get; private set; }

            /// <summary>True if an entry that was set is unset now.</summary>
            public bool Removed { get; private set; }

            public void Color(ushort field, in StateValues<Color4> cur, in StateValues<Color4> last)
            {
                for (byte s = 0; s <= Protocol.StyleState.Checked; s++)
                    if (Entry(cur, last, (StyleState)s, out var v))
                        _sink?.StyleColor(field, s, v.R, v.G, v.B, v.A);
            }

            public void Float(ushort field, in StateValues<float> cur, in StateValues<float> last)
            {
                for (byte s = 0; s <= Protocol.StyleState.Checked; s++)
                    if (Entry(cur, last, (StyleState)s, out var v))
                        _sink?.StyleF32(field, s, v);
            }

            /// <summary>Compares one state of the reduced forms; true if the new entry has to be written (value = the entry).</summary>
            private bool Entry<T>(in StateValues<T> cur, in StateValues<T> last, StyleState state, out T value)
            {
                var c = Reduced(cur, state);
                var l = Reduced(last, state);
                value = c.HasValue ? c.Value : default!;
                if (l.HasValue && !c.HasValue)
                    Removed = true;
                if (!c.HasValue)
                    return false;
                var differs = !l.HasValue || !EqualityComparer<T>.Default.Equals(l.Value, c.Value);
                if (differs)
                    Changed = true;
                return _full || differs;
            }
        }

        /// <summary>Reduced form of one state: Normal as set; others only if set and different from Normal.</summary>
        private static Optional<T> Reduced<T>(in StateValues<T> v, StyleState state)
        {
            var s = v[state];
            if (!s.HasValue)
                return default;
            if (state != StyleState.Normal && v.Normal.HasValue && EqualityComparer<T>.Default.Equals(v.Normal.Value, s.Value))
                return default;
            return s;
        }
    }
}
