using System;
using VL.Lib.Collections;

namespace VL.Qt.Nodes
{
    /// <summary>Items pin of ComboBox and Tumbler: a stable spread and the text of the selected entry.</summary>
    internal static class WidgetItems
    {
        /// <summary>
        /// Returns <paramref name="last"/> while <paramref name="items"/> has the same entries, so a spread built anew
        /// every frame neither changes the node's description nor allocates; null is empty.
        /// </summary>
        public static Spread<string> Stable(Spread<string> last, Spread<string>? items)
        {
            items ??= Spread<string>.Empty;
            return ReferenceEquals(items, last) || items.AsSpan().SequenceEqual(last.AsSpan()) ? last : items;
        }

        /// <summary>Returns the entry at <paramref name="index"/>, empty for -1 (null entries too).</summary>
        public static string At(Spread<string> items, int index) => index >= 0 && index < items.Count ? items[index] ?? string.Empty : string.Empty;
    }
}
