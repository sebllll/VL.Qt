namespace VL.Qt.Elements
{
    /// <summary>
    /// The role of a part of a rich text: the HTML tags whose look a text style sheet sets (Strong for &lt;b&gt; and
    /// &lt;strong&gt;, Emphasis for &lt;i&gt; and &lt;em&gt;, H1 .. H6 for the headings, Code for &lt;code&gt;, &lt;pre&gt; and
    /// &lt;tt&gt;, Link for &lt;a href&gt;, Quote for &lt;blockquote&gt;, ListItem for &lt;li&gt;). None is plain text.
    /// </summary>
    /// <remarks>
    /// The value is the slot of the role's style in the style table of a Rich Text element (SET_TEXT_STYLES, slot 0 = the Style
    /// pin, so None has no slot of its own); protocol.h vlqt_text_role, kept equal by a unit test. Never renumber.
    /// </remarks>
    public enum TextRole
    {
        None = 0,
        Strong = 1,
        Emphasis = 2,
        H1 = 3,
        H2 = 4,
        H3 = 5,
        H4 = 6,
        H5 = 7,
        H6 = 8,
        Code = 9,
        Link = 10,
        Quote = 11,
        ListItem = 12,
    }
}
