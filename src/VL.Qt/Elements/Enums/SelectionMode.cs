namespace VL.Qt.Elements
{
    /// <summary>What taps and keys select in a list.</summary>
    public enum SelectionMode
    {
        /// <summary>Taps and keys select nothing; a selection set by the patch is still shown.</summary>
        None = 0,
        /// <summary>One row: a tap or a move with the arrow keys selects the current row.</summary>
        Single = 1,
        /// <summary>A tap or Space adds a row to the selection or takes it out; the arrow keys select nothing.</summary>
        Multi = 2,
        /// <summary>A tap selects one row, Ctrl+tap adds or takes out a row, Shift+tap or Shift+arrow keys select the rows from
        /// the last tapped one.</summary>
        Extended = 3,
    }
}
