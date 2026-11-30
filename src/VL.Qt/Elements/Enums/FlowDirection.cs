namespace VL.Qt.Elements
{
    /// <summary>The order in which a <see cref="Grid"/> or <see cref="Flow"/> places its children. Values are Qt's Grid.Flow and Flow.Flow.</summary>
    public enum FlowDirection
    {
        /// <summary>Fills a row (line) from left to right, then the next one below.</summary>
        LeftToRight = 0,
        /// <summary>Fills a column from top to bottom, then the next one to the right.</summary>
        TopToBottom = 1,
    }
}
