namespace VL.Qt.Elements
{
    /// <summary>How the text of a Text node is read.</summary>
    public enum TextFormat
    {
        /// <summary>The text is shown as it is, markup characters included.</summary>
        PlainText = 0,
        /// <summary>The text is HTML: bold, italic, underline, headings, lists, links, colors and sizes (the HTML 4 and CSS subset of Qt).</summary>
        Html = 1,
    }
}
