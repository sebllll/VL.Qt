namespace VL.Qt.Elements
{
    /// <summary>OpenType tags (axes, features) as the protocol sends them: four characters packed big-endian into a u32.</summary>
    internal static class FontTag
    {
        /// <summary>
        /// Returns true if <paramref name="tag"/> has four characters in 0x20..0x7E; <paramref name="packed"/> =
        /// 'w' &lt;&lt; 24 | 'g' &lt;&lt; 16 | 'h' &lt;&lt; 8 | 't' (Qt's QFont::Tag value).
        /// </summary>
        public static bool TryPack(string? tag, out uint packed)
        {
            packed = 0;
            if (tag is null || tag.Length != 4)
                return false;
            foreach (var c in tag)
            {
                if (c < 0x20 || c > 0x7E)
                    return false;
                packed = (packed << 8) | c;
            }
            return true;
        }
    }
}
