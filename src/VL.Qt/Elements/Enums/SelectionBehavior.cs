using System;

namespace VL.Qt.Elements
{
    /// <summary>What a tap on a cell of a table selects; the flags combine (Row | Column selects a cross). None selects the cell.</summary>
    [Flags]
    public enum SelectionBehavior
    {
        None = 0,
        /// <summary>The cell itself.</summary>
        Cell = 1,
        /// <summary>All cells of its row.</summary>
        Row = 2,
        /// <summary>All cells of its column.</summary>
        Column = 4,
    }
}
