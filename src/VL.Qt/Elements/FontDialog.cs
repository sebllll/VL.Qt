using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>Dialog that picks a font (QtQuick.Dialogs FontDialog); the selection is a font, its size in units.</summary>
    internal sealed class FontDialog : SystemDialog
    {
        private static readonly Font s_defaultFont = new();

        public FontDialog() : base(ElementType.FontDialog) { }
        internal FontDialog(in CommonInputs common, FeedbackSlot feedback) : base(ElementType.FontDialog, common, feedback) { }

        /// <summary>Font selected when the dialog opens (default: the app's default family, size and weight of Text).</summary>
        public Font Font { get; init; } = s_defaultFont;
    }
}
