using VL.Qt.Wire;

namespace VL.Qt.Elements
{
    /// <summary>Kind of a run of a <see cref="RichText"/>; the values of protocol.h vlqt_rich_text_run.</summary>
    internal enum RichTextRunKind : ushort
    {
        Span = Protocol.RichTextRun.Span,
        Paragraph = Protocol.RichTextRun.Paragraph,
        LineBreak = Protocol.RichTextRun.LineBreak,
    }
}
