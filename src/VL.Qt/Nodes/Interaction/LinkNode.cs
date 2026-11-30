using System;
using System.ComponentModel;
using VL.Core;
using VL.Core.Import;
using VL.Lib.Reactive;
using VL.Model;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// Reports the link under the mouse and the links that are clicked in a rich text: a Text with Format Html (the a tags) or
    /// with a Rich Text chain (the Link of a Span). Connect Output to the Interaction pin of that Text, or chain it with other
    /// interaction nodes. VL.Qt does not open anything: the patch decides what a click does with the address. A click is a press
    /// and release on the same link. Only the mouse hovers; clicks also work with touch and pen. On a plain Text there are no
    /// links: the node does nothing and shows a warning. Values arrive one frame later.
    /// </summary>
    /// <tags>link, anchor, href, url, hyperlink, rich text, html, hover, click</tags>
    [ProcessNode(Name = "Link", Category = Categories.Interaction)]
    public sealed class LinkNode : IDisposable
    {
        internal readonly record struct Props;

        private readonly InteractionNodeCore<Props> _node;
        private IChannel<string>? _hoveredLink;
        private string _lastHoveredLink = string.Empty;

        public LinkNode(NodeContext nodeContext)
            => _node = new InteractionNodeCore<Props>(nodeContext, Create);

        internal LinkNode(NodeErrors messages)
            => _node = new InteractionNodeCore<Props>(messages, Create);

        private static readonly Func<Interaction?, Props, FeedbackSlot, Interaction> Create
            = static (previous, p, slot) => new LinkInteraction(previous, slot);

        internal InteractionNodeCore<Props> Core => _node;

        /// <summary>Adds a link handler to the interaction chain.</summary>
        /// <param name="input">Interaction chain to extend (other interaction nodes); the order does not matter.</param>
        /// <param name="hoveredLink">Optional channel: the address of the link under the mouse, empty while there is none (written on
        /// change by Qt, author "Qt").</param>
        /// <param name="onLinkClick">Optional channel: receives the address of the link for every click on a link (author "Qt").</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='interaction']/returns"/>
        [return: Pin(Name = "Output")]
        public Interaction Update(
            Interaction? input,
            [DefaultValue(null)] IChannel<string>? hoveredLink,
            [DefaultValue(null)] IChannel<string>? onLinkClick)
        {
            var output = _node.Describe(input, default(Props));

            // Pull: state of the last pump (1 frame latency). Clicks are taken every frame, also without a channel, so they
            // do not pile up; the hovered link is written only on change.
            var feedback = _node.Feedback;
            FeedbackChannels.WriteString(hoveredLink, ref _hoveredLink, ref _lastHoveredLink, feedback.HoveredLink());
            FeedbackChannels.WriteEvents(onLinkClick, feedback.TakeLinkClicks());

            return output;
        }

        public void Dispose() => _node.Dispose();
    }
}
