using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Core.Import;
using VL.Lib.Collections;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Model;
using VL.Qt.Elements;
using VL.Qt.Styles;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// Screen of an app: the content, with an optional header above and footer below it, each as wide as the page. The children
    /// lie free in the content area like in a Group. Use it as a page of a SwipeView or StackView, or on its own. Connect to Renderer [Qt] or
    /// a Group.
    /// Takes all children as one Spread input (for ForEach regions) instead of a pin group.
    /// </summary>
    /// <remarks>QtQuick.Controls Page, style Basic.</remarks>
    [ProcessNode(Name = "Page (Spectral)", Category = Categories.Layout, Tags = "screen, page, header, footer, container, layout")]
    [Smell(SymbolSmell.Experimental)]
    public sealed class PageSpectralNode : IDisposable
    {
        private readonly ElementNodeCore<Page, PageNode.Props> _node;
        private readonly ChildrenInput _children;
        private readonly ElementInput _header;
        private readonly ElementInput _footer;

        public PageSpectralNode(NodeContext nodeContext)
        {
            _node = new ElementNodeCore<Page, PageNode.Props>(nodeContext, PageNode.Create);
            _children = new ChildrenInput(_node.Messages);
            _header = new ElementInput(_node.Messages, "Header");
            _footer = new ElementInput(_node.Messages, "Footer");
        }

        internal PageSpectralNode(NodeErrors messages)
        {
            _node = new ElementNodeCore<Page, PageNode.Props>(messages, PageNode.Create);
            _children = new ChildrenInput(_node.Messages);
            _header = new ElementInput(_node.Messages, "Header");
            _footer = new ElementInput(_node.Messages, "Footer");
        }

        /// <param name="input">Spread (or any sequence) of children, e.g. from a ForEach region: the content of the page, in order; self-made widgets
        /// (IStylable) are built with the style resolved here. Unconnected inputs are skipped.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the page takes the size of its content, header and footer. Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="title">Title of the page, for a header that shows it; empty: none.</param>
        /// <param name="header">Element above the content, as wide as the page (a ToolBar-like Row, a Text); unconnected: none.</param>
        /// <param name="footer">Element below the content, as wide as the page; unconnected: none.</param>
        /// <param name="padding">Space between the edge and the content in units. Unset: the padding of the style.</param>
        /// <param name="enabled">False greys the content out; it then takes no input.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the widget; the children inherit it too. Unset fields come from the enclosing Group's style, else from
        /// the base style.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            IEnumerable<IElement?> input,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(false)] bool autoSize,
            [DefaultValue("4, 3")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("")] string title,
            IElement? header,
            IElement? footer,
            [Pin(Visibility = PinVisibility.Optional)] Optional<float> padding,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool clip,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new PageNode.Props(_children.Update(input), title ?? string.Empty, _header.Update(header), _footer.Update(footer), padding, enabled, autoSize, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose()
        {
            _header.Dispose();
            _footer.Dispose();
            _children.Dispose();
            _node.Dispose();
        }
    }
}
