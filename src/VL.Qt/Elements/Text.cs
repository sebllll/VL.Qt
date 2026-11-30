using Stride.Core.Mathematics;
using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>Text, plain or Html, one style per element (Qt Text / rich text). Lengths in units.</summary>
    internal sealed class Text : Element
    {
        /// <summary>12 DIP: Qt's Windows default font (Segoe UI 9 pt at 96 dpi).</summary>
        public const float DefaultFontSize = 0.12f;

        public Text() : base(ElementType.Text) { }
        internal Text(in CommonInputs common, FeedbackSlot feedback, TextFormat format = TextFormat.PlainText, RichText? richText = null)
            : base(format == TextFormat.Html || richText is not null ? ElementType.RichText : ElementType.Text, common, feedback)
        {
            RichText = richText;
        }

        /// <summary>Plain text is a native Text element, Html and a connected Rich Text a native rich text element: the format is the
        /// element type, so a change between plain text and either of the others replaces the element.</summary>
        public TextFormat Format => Type == ElementType.RichText ? TextFormat.Html : TextFormat.PlainText;

        public string Content { get; init; } = string.Empty;
        /// <summary>Empty = Qt/system default family.</summary>
        public string FontFamily { get; init; } = string.Empty;
        /// <summary>Font pixel size in units.</summary>
        public float FontSize { get; init; } = DefaultFontSize;
        /// <summary>Font weight 1..1000 (CSS and Qt scale, 400 = Normal, 700 = Bold).</summary>
        public int Weight { get; init; } = 400;
        public bool Italic { get; init; }
        public Color4 Color { get; init; } = Color4.Black;
        public TextHorizontalAlignment HAlign { get; init; } = TextHorizontalAlignment.Left;
        public VerticalAlignment VAlign { get; init; } = VerticalAlignment.Top;
        public TextWrap Wrap { get; init; } = TextWrap.NoWrap;
        public TextElide Elide { get; init; } = TextElide.None;
        /// <summary>Proportional line height (1 = font line height).</summary>
        public float LineHeight { get; init; } = 1;
        /// <summary>Extra space between letters in units.</summary>
        public float LetterSpacing { get; init; }
        public TextAutofit Autofit { get; init; } = TextAutofit.Fixed;
        /// <summary>The Style pin: its set fields win over the pins above; sent as slot 0 of the style table. Null = none.</summary>
        public TextStyle? TextStyle { get; init; }
        /// <summary>The Text Style Sheet pin: one style per role, sent as the role slots of the style table of a rich text element
        /// (Format Html only). Null = none.</summary>
        public TextStyleSheet? TextStyleSheet { get; init; }
        /// <summary>The Rich Text pin: the text as runs. When set it wins over <see cref="Content"/> and the HTML format (the element
        /// is a rich text element; Content is not sent). Null = none.</summary>
        public RichText? RichText { get; }
        public TextRenderType RenderType { get; init; } = TextRenderType.DistanceField;
    }
}
