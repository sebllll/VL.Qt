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
    /// Shows a short text above the element while the pointer rests on it, kept inside the window. Connect Output to the
    /// Interaction pin of an element, or chain it with other interaction nodes. Does not take clicks from elements below. The tip
    /// shows after Delay and hides when the pointer leaves, after Timeout or when Visible is set to false; Visible also shows it
    /// from the patch.
    /// </summary>
    /// <remarks>QtQuick.Controls ToolTip, style Basic, attached to the element.</remarks>
    [ProcessNode(Name = "ToolTip", Category = Categories.WidgetPopup, Tags = "tooltip, hint, help text, hover, popup")]
    public sealed class ToolTipNode : IDisposable
    {
        internal readonly record struct Props(string Text, float Delay, float Timeout, bool Visible);

        private readonly InteractionNodeCore<Props> _node;
        private readonly ValueChannel<bool> _visible = new(false);

        public ToolTipNode(NodeContext nodeContext)
            => _node = new InteractionNodeCore<Props>(nodeContext, Create);

        internal ToolTipNode(NodeErrors messages)
            => _node = new InteractionNodeCore<Props>(messages, Create);

        private static readonly Func<Interaction?, Props, FeedbackSlot, Interaction> Create
            = static (previous, p, slot) => new ToolTipInteraction(previous, slot, p.Text, p.Delay, p.Timeout, p.Visible);

        internal InteractionNodeCore<Props> Core => _node;

        /// <summary>Adds a tool tip to the interaction chain.</summary>
        /// <param name="input">Interaction chain to extend (other interaction nodes); the order does not matter.</param>
        /// <param name="text">Text of the tip. Empty: no tip.</param>
        /// <param name="delay">Seconds the pointer rests on the element until the tip shows.</param>
        /// <param name="timeout">Seconds until the tip hides again. 0: it stays until the pointer leaves the element.</param>
        /// <param name="visible">Optional channel: true while the tip is shown (written by Qt, author "Qt"). Setting it to true shows the
        /// tip at once, false hides it.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='interaction']/returns"/>
        [return: Pin(Name = "Output")]
        public Interaction Update(
            Interaction? input,
            [DefaultValue("")] string text,
            [DefaultValue(ToolTipInteraction.DefaultDelay)] float delay,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(0f)] float timeout,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(null)] IChannel<bool>? visible)
        {
            // Pull: state of the last pump (1 frame latency); Qt's change wins over a patch change of the same frame.
            bool shown = _visible.Update(visible, _node.Feedback);
            return _node.Describe(input, new Props(text ?? string.Empty, Math.Max(delay, 0f), Math.Max(timeout, 0f), shown));
        }

        public void Dispose() => _node.Dispose();
    }
}
