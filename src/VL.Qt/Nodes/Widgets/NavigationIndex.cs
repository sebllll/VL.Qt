using System;

namespace VL.Qt.Nodes
{
    /// <summary>Current index of TabBar, SwipeView and StackView: Qt keeps one tab or page current as long as there is one.</summary>
    internal static class NavigationIndex
    {
        /// <summary>Returns <paramref name="index"/> clamped to 0…count-1, or -1 when <paramref name="count"/> is 0.</summary>
        public static int Clamp(int index, int count) => count <= 0 ? -1 : Math.Clamp(index, 0, count - 1);
    }
}
