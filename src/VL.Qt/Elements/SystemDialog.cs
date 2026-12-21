using VL.Qt.Nodes;

namespace VL.Qt.Elements
{
    /// <summary>
    /// A system dialog (QtQuick.Dialogs): the platform's own dialog where it has one, else Qt's in the window overlay. Its item in
    /// the tree has no size and only ties the dialog to its window; it has no children. A close by the user comes as EVENT_VALUE
    /// (bool false), the close itself as EVENT_DIALOG and what the user picked as EVENT_DIALOG_SELECTION into
    /// <see cref="Element.Feedback"/>; SET VALUE is never echoed.
    /// </summary>
    internal abstract class SystemDialog : Element
    {
        protected SystemDialog(ElementType type) : base(type) { }
        protected SystemDialog(ElementType type, in CommonInputs common, FeedbackSlot feedback) : base(type, common, feedback) { }

        public bool Open { get; init; }

        /// <summary>Title of the dialog window; empty: the platform's.</summary>
        public string Title { get; init; } = string.Empty;
    }
}
