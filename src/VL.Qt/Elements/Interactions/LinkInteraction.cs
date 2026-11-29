using VL.Qt.Wire;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Link handler: the link under the mouse and the clicked link of a rich text element (Html and Rich Text chain). It has
    /// no properties. At any other element it is not created and the node shows a warning (<see cref="UnsupportedWarning"/>).
    /// </summary>
    internal sealed class LinkInteraction : Interaction
    {
        /// <summary>Warning at the Link node when its chain reaches an element without links, i.e. a plain Text.</summary>
        public const string UnsupportedWarning = "Link has no effect here: only a Text with Format Html or a Rich Text has links. Plain text has none.";

        /// <summary>Source of <see cref="UnsupportedWarning"/> in the message store of the slot.</summary>
        internal static readonly object UnsupportedSource = new();

        public LinkInteraction(Interaction? previous, FeedbackSlot feedback)
            : base(Protocol.ElementType.LinkHandler, previous, feedback)
        {
        }
    }
}
