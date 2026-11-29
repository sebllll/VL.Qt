using System;

namespace VL.Qt.Elements
{
    /// <summary>
    /// One run of a <see cref="RichText"/>: a span (text with style, role and link), a paragraph (a new block with style and role)
    /// or a line break. Text and link are never null.
    /// </summary>
    internal readonly struct RichTextRun
    {
        public RichTextRun(RichTextRunKind kind, string text, TextStyle? style, TextRole role, string link)
        {
            Kind = kind;
            Text = text;
            Style = style;
            Role = role;
            Link = link;
        }

        public RichTextRunKind Kind { get; }
        public string Text { get; }
        public TextStyle? Style { get; }
        public TextRole Role { get; }
        public string Link { get; }

        /// <summary>Returns true if both runs are equal, the style by identity.</summary>
        public bool Same(in RichTextRun other)
            => Kind == other.Kind && Role == other.Role && ReferenceEquals(Style, other.Style)
                && string.Equals(Text, other.Text, StringComparison.Ordinal) && string.Equals(Link, other.Link, StringComparison.Ordinal);
    }
}
