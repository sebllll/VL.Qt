using System.Collections.Generic;
using VL.Core;
using VL.Lib.Collections;
using VL.Qt.Wire;
using F = VL.Qt.Wire.Protocol.TextStyleField;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Writes the style table of one element as SET_TEXT_STYLES (Text: slot 0 = Style pin; widget: slot = state; the writer
    /// knows only the element id and the slot): per slot a field-level diff of the current style against
    /// the one last sent for that slot, so a changed axis value sends the one field VariableAxes. A field set before and unset
    /// now goes out as UNSET. The command is begun with the first entry and closed by <see cref="End"/>; with nothing changed
    /// no command is written. Allocation-free.
    /// <para>
    /// Usage: <c>var w = new TextStyleWriter(sink, id); w.Slot(0, cur, last, mapping, rescale); ...; w.End();</c>
    /// <c>last</c> = what QtNative holds for the slot (null = nothing: every set field is sent). Lengths (Font Size, Letter
    /// Spacing) are compared as sent, converted with the mapping, and written again when <c>rescale</c> is set;
    /// <see cref="SlotInDip"/> sends them as given (widget styles, whose lengths are DIP).
    /// </para>
    /// </summary>
    internal ref struct TextStyleWriter
    {
        private readonly ICommandSink _sink;
        private readonly uint _id;
        private readonly ushort _flags;
        private int _entries;

        /// <param name="sink">Target of the command.</param>
        /// <param name="id">The element.</param>
        /// <param name="clear">Sets <see cref="Protocol.TextStyleSet.Clear"/>: QtNative empties every slot first, so every slot
        /// the element uses must then be written with <c>last</c> = null.</param>
        public TextStyleWriter(ICommandSink sink, uint id, bool clear = false)
        {
            _sink = sink;
            _id = id;
            _flags = clear ? Protocol.TextStyleSet.Clear : (ushort)0;
            _entries = 0;
        }

        /// <summary>Entries written so far; the command is open while this is above 0 and <see cref="End"/> was not called.</summary>
        public readonly int Entries => _entries;

        /// <summary>
        /// Writes the entries of <paramref name="slot"/> in which <paramref name="current"/> differs from
        /// <paramref name="lastSent"/> (null = nothing set). Returns true if an entry was written.
        /// </summary>
        public bool Slot(ushort slot, TextStyle? current, TextStyle? lastSent, in SpaceMapping mapping, bool rescale)
            => Write(slot, current, lastSent, mapping.UnitScale, rescale);

        /// <summary>Like <see cref="Slot"/> for a style whose lengths are DIP already: no unit conversion.</summary>
        public bool SlotInDip(ushort slot, TextStyle? current, TextStyle? lastSent) => Write(slot, current, lastSent, 1f, false);

        private bool Write(ushort slot, TextStyle? current, TextStyle? lastSent, float unitScale, bool rescale)
        {
            if (ReferenceEquals(current, lastSent) && !rescale)
                return false;
            var cur = current ?? TextStyle.Empty;
            var last = lastSent ?? TextStyle.Empty;
            var before = _entries;

            if (Compare(cur.FontFamily, last.FontFamily, out var family, out var unset) && Value(slot, F.FontFamily, unset))
                _sink.TextStyleString(slot, F.FontFamily, family ?? string.Empty);
            if (Length(cur.FontSize, last.FontSize, unitScale, rescale, true, out var size, out unset) && Value(slot, F.FontSize, unset))
                _sink.TextStyleF32(slot, F.FontSize, size);
            if (Compare(cur.Weight, last.Weight, out var weight, out unset) && Value(slot, F.Weight, unset))
                _sink.TextStyleI32(slot, F.Weight, weight);
            if (Compare(cur.Italic, last.Italic, out var italic, out unset) && Value(slot, F.Italic, unset))
                _sink.TextStyleBool(slot, F.Italic, italic);
            if (Compare(cur.Color, last.Color, out var color, out unset) && Value(slot, F.Color, unset))
                _sink.TextStyleColor(slot, F.Color, color.R, color.G, color.B, color.A);
            if (Compare(cur.LineHeight, last.LineHeight, out var lineHeight, out unset) && Value(slot, F.LineHeight, unset))
                _sink.TextStyleF32(slot, F.LineHeight, lineHeight);
            if (Length(cur.LetterSpacing, last.LetterSpacing, unitScale, rescale, false, out var spacing, out unset) && Value(slot, F.LetterSpacing, unset))
                _sink.TextStyleF32(slot, F.LetterSpacing, spacing);
            if (Compare(cur.Underline, last.Underline, out var underline, out unset) && Value(slot, F.Underline, unset))
                _sink.TextStyleBool(slot, F.Underline, underline);
            if (Compare(cur.Strikeout, last.Strikeout, out var strikeout, out unset) && Value(slot, F.Strikeout, unset))
                _sink.TextStyleBool(slot, F.Strikeout, strikeout);
            if (Tags(cur.VariableAxes, last.VariableAxes, out var axes, out unset) && Value(slot, F.VariableAxes, unset))
                _sink.TextStyleAxes(slot, F.VariableAxes, axes.AsSpan());
            if (Tags(cur.Features, last.Features, out var features, out unset) && Value(slot, F.Features, unset))
                _sink.TextStyleFeatures(slot, F.Features, features.AsSpan());

            return _entries != before;
        }

        /// <summary>Closes the command if one was begun.</summary>
        public void End()
        {
            if (_entries > 0)
                _sink.EndTextStyles();
            _entries = 0;
        }

        /// <summary>
        /// Begins the command with the first entry and counts the entry. Writes the UNSET entry of an unset field and returns
        /// false; returns true when the caller writes the value entry.
        /// </summary>
        private bool Value(ushort slot, ushort field, bool unset)
        {
            if (_entries == 0)
                _sink.BeginTextStyles(_id, _flags);
            _entries++;
            if (unset)
                _sink.TextStyleUnset(slot, field);
            return !unset;
        }

        /// <summary>True if the field has to be written: set and changed (value), or set before and unset now (unset).</summary>
        private static bool Compare<T>(in Optional<T> cur, in Optional<T> last, out T value, out bool unset)
        {
            value = cur.HasValue ? cur.Value : default!;
            unset = !cur.HasValue && last.HasValue;
            return unset || (cur.HasValue && (!last.HasValue || !EqualityComparer<T>.Default.Equals(cur.Value, last.Value)));
        }

        /// <summary>Like <see cref="Compare"/> for a length in units: compared and returned as sent (font pixels or logical pixels).</summary>
        private static bool Length(in Optional<float> cur, in Optional<float> last, float unitScale, bool rescale, bool fontPixels,
            out float value, out bool unset)
        {
            value = 0;
            unset = !cur.HasValue && last.HasValue;
            if (unset)
                return true;
            if (!cur.HasValue)
                return false;
            value = ToSent(cur.Value, unitScale, fontPixels);
            if (rescale || !last.HasValue)
                return true;
            return value != ToSent(last.Value, unitScale, fontPixels);
        }

        // Same as SpaceMapping.ToFontPixels / ToQt for unitScale = mapping.UnitScale.
        private static float ToSent(float length, float unitScale, bool fontPixels)
            => fontPixels ? SpaceMapping.FontPixels(length * unitScale) : length * unitScale;

        /// <summary>Like <see cref="Compare"/> for a spread, by content; a set null spread counts as empty.</summary>
        private static bool Tags<T>(in Optional<Spread<T>> cur, in Optional<Spread<T>> last, out Spread<T> value, out bool unset)
        {
            value = cur.HasValue && cur.Value is not null ? cur.Value : Spread<T>.Empty;
            unset = !cur.HasValue && last.HasValue;
            return unset || (cur.HasValue && (!last.HasValue || !SpreadEquality.SameContent(value, last.Value ?? Spread<T>.Empty)));
        }
    }
}
