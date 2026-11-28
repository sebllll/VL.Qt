namespace VL.Qt.Elements
{
    /// <summary>
    /// One OpenType feature of a font with its value, e.g. Tag "smcp" (small capitals) and Value 1. Immutable. A feature the
    /// font does not have is ignored.
    /// </summary>
    /// <param name="Tag">Four-letter feature tag ("liga", "smcp", "tnum", "ss01", ...); another length or character outside
    /// the printable ASCII range is skipped.</param>
    /// <param name="Value">0 = off, 1 = on, higher values pick an alternate (features such as "salt"); below 0 counts as 0.</param>
    internal readonly record struct FontFeature(string Tag, int Value = 1)
    {
        /// <summary>Returns true if <see cref="Tag"/> is a valid OpenType tag; <paramref name="packed"/> = the tag as sent.</summary>
        public bool TryGetTag(out uint packed) => FontTag.TryPack(Tag, out packed);

        /// <summary>The value as sent: <see cref="Value"/>, below 0 as 0.</summary>
        public uint WireValue => Value < 0 ? 0u : (uint)Value;
    }
}
