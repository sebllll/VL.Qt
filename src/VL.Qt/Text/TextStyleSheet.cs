namespace VL.Qt.Elements
{
    /// <summary>
    /// One optional <see cref="TextStyle"/> per <see cref="TextRole"/>: the look of bold, italic, headings, code, links, quotes and
    /// list items in an Html text. Immutable; a role left null keeps the default look of that role. Lengths are units of the scene.
    /// </summary>
    public sealed record TextStyleSheet
    {
        /// <summary>A sheet with no role set: every role keeps its default look.</summary>
        public static readonly TextStyleSheet Empty = new();

        public TextStyle? Strong { get; init; }
        public TextStyle? Emphasis { get; init; }
        public TextStyle? H1 { get; init; }
        public TextStyle? H2 { get; init; }
        public TextStyle? H3 { get; init; }
        public TextStyle? H4 { get; init; }
        public TextStyle? H5 { get; init; }
        public TextStyle? H6 { get; init; }
        public TextStyle? Code { get; init; }
        public TextStyle? Link { get; init; }
        public TextStyle? Quote { get; init; }
        public TextStyle? ListItem { get; init; }

        /// <summary>The style of <paramref name="role"/>, null if not set; <see cref="TextRole.None"/> has none.</summary>
        internal TextStyle? this[TextRole role] => role switch
        {
            TextRole.Strong => Strong,
            TextRole.Emphasis => Emphasis,
            TextRole.H1 => H1,
            TextRole.H2 => H2,
            TextRole.H3 => H3,
            TextRole.H4 => H4,
            TextRole.H5 => H5,
            TextRole.H6 => H6,
            TextRole.Code => Code,
            TextRole.Link => Link,
            TextRole.Quote => Quote,
            TextRole.ListItem => ListItem,
            _ => null,
        };
    }
}
