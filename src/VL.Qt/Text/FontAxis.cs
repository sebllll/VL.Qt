namespace VL.Qt.Elements
{
    /// <summary>
    /// One axis of a variable font with its value, e.g. Tag "wght" and Value 650. Immutable. An axis the font does not have
    /// is ignored.
    /// </summary>
    /// <param name="Tag">Four-letter axis tag ("wght", "wdth", "slnt", "opsz", or a custom one in capitals); another length or
    /// character outside the printable ASCII range is skipped.</param>
    /// <param name="Value">Value on the axis, in the axis' own scale (wght 100..900, wdth in percent, ...).</param>
    internal readonly record struct FontAxis(string Tag, float Value)
    {
        /// <summary>Returns true if <see cref="Tag"/> is a valid OpenType tag; <paramref name="packed"/> = the tag as sent.</summary>
        public bool TryGetTag(out uint packed) => FontTag.TryPack(Tag, out packed);
    }
}
