using System;

namespace VL.Qt.Elements
{
    /// <summary>What closes a popup or a dialog besides its Open pin. None: only Open closes it.</summary>
    [Flags]
    public enum ClosePolicy
    {
        None = 0,
        /// <summary>The Escape key closes it.</summary>
        Escape = 1,
        /// <summary>A press outside of it closes it.</summary>
        ClickOutside = 2,
    }
}
