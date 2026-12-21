namespace VL.Qt.Elements
{
    /// <summary>How dragging turns a dial.</summary>
    public enum DialInputMode
    {
        /// <summary>The handle follows the pointer around the dial.</summary>
        Circular = 0,
        /// <summary>Dragging right turns up, left turns down.</summary>
        Horizontal = 1,
        /// <summary>Dragging up turns up, down turns down.</summary>
        Vertical = 2,
    }
}
