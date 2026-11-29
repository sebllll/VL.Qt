using System;
using VL.Qt.Wire;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Writes a <see cref="RichText"/> to its RICH_TEXT element as a diff against the chain last sent: the run list
    /// (SET_RICH_TEXT) only when the runs differ on the wire, and the span styles as slots of SET_TEXT_STYLES
    /// (<see cref="RichText.SlotStyles"/>, from <see cref="Protocol.TextStyleFirstSpanSlot"/> on) with the field diff of
    /// <see cref="TextStyleWriter"/>. A style that only changes its values keeps its slot, so animating one span sends one field
    /// and no runs; an unchanged chain sends nothing and allocates nothing.
    /// <para>
    /// Usage, in one apply: <c>RichTextWriter.Runs(sink, id, last, cur);</c> before the style table, then, with the
    /// <see cref="TextStyleWriter"/> of the element (slot 0 and roles), <c>RichTextWriter.Slots(ref styles, last, cur, mapping, rescale);
    /// styles.End();</c>. <c>last</c> = the chain QtNative holds (null = none: a new element, or text sent instead).
    /// </para>
    /// </summary>
    internal static class RichTextWriter
    {
        /// <summary>
        /// Writes SET_RICH_TEXT with all runs of <paramref name="current"/> unless <paramref name="lastSent"/> has the same runs
        /// on the wire (kind, text, slot, role, link). Must not be called while a command of the sink is open. Returns true if
        /// written.
        /// </summary>
        public static bool Runs(ICommandSink sink, uint id, RichText? lastSent, RichText current)
        {
            if (lastSent is not null && SameWire(lastSent, current))
                return false;
            sink.SetRichText(id, current);
            return true;
        }

        /// <summary>
        /// Writes the slots of the span styles of <paramref name="current"/> (null = no chain) that differ from those of
        /// <paramref name="lastSent"/>; a slot that is no longer used is unset field by field, so QtNative and C# agree on it
        /// when it is used again. Lengths are converted with <paramref name="mapping"/>, all of them again with
        /// <paramref name="rescale"/>.
        /// </summary>
        public static void Slots(ref TextStyleWriter styles, RichText? lastSent, RichText? current, in SpaceMapping mapping, bool rescale)
        {
            if (ReferenceEquals(lastSent, current) && !rescale)
                return;
            var cur = current is null ? ReadOnlySpan<TextStyle>.Empty : current.SlotStyles;
            var last = lastSent is null ? ReadOnlySpan<TextStyle>.Empty : lastSent.SlotStyles;
            var count = Math.Max(cur.Length, last.Length);
            for (var i = 0; i < count; i++)
            {
                var slot = (ushort)(Protocol.TextStyleFirstSpanSlot + i);
                styles.Slot(slot, i < cur.Length ? cur[i] : null, i < last.Length ? last[i] : null, mapping, rescale);
            }
        }

        /// <summary>Returns true if both chains send the same SET_RICH_TEXT.</summary>
        internal static bool SameWire(RichText a, RichText b)
        {
            if (a.Equals(b))
                return true;
            if (a.Count != b.Count)
                return false;
            var ra = a.Runs;
            var rb = b.Runs;
            var sa = a.RunSlots;
            var sb = b.RunSlots;
            for (var i = 0; i < ra.Length; i++)
            {
                if (ra[i].Kind != rb[i].Kind || ra[i].Role != rb[i].Role || sa[i] != sb[i]
                    || !string.Equals(ra[i].Text, rb[i].Text, StringComparison.Ordinal)
                    || !string.Equals(ra[i].Link, rb[i].Link, StringComparison.Ordinal))
                    return false;
            }
            return true;
        }
    }
}
