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
    /// Panel that slides in from an edge of the window over everything else, wherever it is connected in the scene. Open
    /// slides it in and out; the user opens it by dragging from the edge and closes it by dragging, Escape or a press on the
    /// dimmed rest of the window: the new state goes into Open (author "Qt") and to Value, and Has Changed reports it.
    /// Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls Drawer, style Basic, shown in the window overlay.</remarks>
    [ProcessNode(Name = "Drawer", Category = Categories.WidgetNavigation, Tags = "side panel, menu, sheet, popup, overlay, navigation")]
    public sealed class DrawerNode : IDisposable
    {
        internal readonly record struct Props(ImmutableArray<Element> Children, bool Open, DrawerEdge Edge, bool Interactive, bool Modal, bool Enabled, bool AutoSize, Style? Style);

        private readonly ElementNodeCore<Drawer, Props> _node;
        private readonly ChildrenInput _children;
        private readonly ValueChannel<bool> _value = new(false);

        public DrawerNode(NodeContext nodeContext)
        {
            _node = new ElementNodeCore<Drawer, Props>(nodeContext, Create);
            _children = new ChildrenInput(_node.Messages);
        }

        internal DrawerNode(NodeErrors messages)
        {
            _node = new ElementNodeCore<Drawer, Props>(messages, Create);
            _children = new ChildrenInput(_node.Messages);
        }

        internal static readonly Func<CommonInputs, Props, FeedbackSlot, Drawer> Create = static (c, p, slot) => new Drawer(c, slot)
            {
                Style = p.Style,
                Children = p.Children,
                AutoSize = p.AutoSize,
                Open = p.Open,
                Edge = p.Edge,
                Interactive = p.Interactive,
                Modal = p.Modal,
                Enabled = p.Enabled,
            };

        internal ElementNodeCore<Drawer, Props> Core => _node;
        internal ChildrenInput Children => _children;

        /// <param name="children">The content of the drawer, in order; self-made widgets (IStylable) are built with the style resolved
        /// here. Unconnected inputs are skipped.</param>
        /// <param name="size">Size of the drawer in units while Auto Size is off: the width counts for Left and Right, the height for Top and
        /// Bottom; the other side is the window's.</param>
        /// <param name="autoSize">On: Size is ignored and the drawer takes the size of its content across the edge. Off: Size counts.</param>
        /// <param name="open">Channel of the open state. Changes from the patch slide the drawer in or out; an open or close by the user is
        /// written into it (author "Qt"). A plain value or an IOBox on the pin is the start value and sets the state whenever it changes.
        /// If the patch and the user change it in the same frame, the user wins.</param>
        /// <param name="edge">Edge of the window the drawer slides in from.</param>
        /// <param name="interactive">On: the user opens and closes the drawer by dragging, Escape or a press outside. Off: only Open does.</param>
        /// <param name="modal">On: the rest of the window is dimmed and takes no input while the drawer is open. Off: it stays usable.</param>
        /// <param name="enabled">False greys the content out; it then takes no input.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <param name="style">Look of the widget; the children inherit it too. Unset fields come from the enclosing Group's style, else from
        /// the base style.</param>
        /// <param name="value">True while the drawer is open or opening. Works without a channel too.</param>
        /// <param name="hasChanged">True for one frame when the user opened or closed the drawer since the last frame.</param>
        /// <param name="measuredSize">Size of the drawer in units (last frame).</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Name = "Input", PinGroupKind = PinGroupKind.Collection, PinGroupDefaultCount = 2)] Spread<IElement?> children,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("3, 3")] Vector2 size,
            [DefaultValue(null)] IChannel<bool>? open,
            [DefaultValue(typeof(DrawerEdge), nameof(DrawerEdge.Left))] DrawerEdge edge,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool interactive,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool modal,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            out bool value,
            out bool hasChanged,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize)
        {
            value = _value.Update(open, _node.Feedback);
            hasChanged = _value.Bang;
            // A drawer lies in the window overlay: Transform, Anchor, Clip, Debug and Effect of a tree element do not apply.
            return _node.Describe(
                new CommonInputs(size, Matrix.Identity, RectangleAnchor.TopLeft, opacity, false, false, interaction, null),
                new Props(_children.Update(children), value, edge, interactive, modal, enabled, autoSize, style),
                out measuredSize, out _);
        }

        public void Dispose()
        {
            _children.Dispose();
            _node.Dispose();
        }
    }
}
