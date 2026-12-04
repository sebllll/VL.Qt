using System;
using System.ComponentModel;
using System.Reactive;
using Stride.Core.Mathematics;
using VL.Core;
using VL.Core.Import;
using VL.Lib.Mathematics;
using VL.Lib.Reactive;
using VL.Model;
using VL.Qt.Elements;
using VL.Qt.Images;
using VL.Qt.Styles;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// Row with a text and an optional icon that the user swipes sideways to show an action behind it. Left Action and Right Action are
    /// the labels of the two actions (empty = that side cannot be swiped); a completed swipe is reported as a bang and into the On Left
    /// Action or On Right Action channel, and Position follows the swipe. Close sets a swiped row back. Works alone in a Column and as the
    /// content of an item view's row. Connect to Renderer [Qt] or a Group.
    /// </summary>
    /// <remarks>QtQuick.Controls SwipeDelegate, style VLQt.</remarks>
    [ProcessNode(Name = "SwipeDelegate", Category = Categories.WidgetDelegates, Tags = "row, list, item, swipe, action, delete")]
    [Smell(SymbolSmell.Experimental)]
    public sealed class SwipeDelegateNode : IDisposable
    {
        internal readonly record struct Props(string Text, QtImage? Icon, bool Highlighted, bool Enabled, bool AutoSize, string LeftAction, string RightAction,
            SwipeBehavior Behavior, int Close, Style? Style);

        private readonly ElementNodeCore<SwipeDelegate, Props> _node;
        private bool _closeWas;
        private int _closeCount;
        private float _position;

        public SwipeDelegateNode(NodeContext nodeContext)
            => _node = new ElementNodeCore<SwipeDelegate, Props>(nodeContext, s_create);

        internal SwipeDelegateNode(NodeErrors messages)
            => _node = new ElementNodeCore<SwipeDelegate, Props>(messages, s_create);

        private static readonly Func<CommonInputs, Props, FeedbackSlot, SwipeDelegate> s_create = static (c, p, slot) => new SwipeDelegate(c, slot)
            {
                Style = p.Style,
                AutoSize = p.AutoSize,
                Text = p.Text,
                Icon = p.Icon,
                Highlighted = p.Highlighted,
                Enabled = p.Enabled,
                LeftAction = p.LeftAction,
                RightAction = p.RightAction,
                Behavior = p.Behavior,
                Close = p.Close,
            };

        internal ElementNodeCore<SwipeDelegate, Props> Core => _node;

        /// <include file="../CommonPins.xml" path="docs/set[@name='autosize']/param[@name='size']"/>
        /// <param name="autoSize">On: Size is ignored and the implicit size applies (icon + text + padding of the style). Off: Size counts.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='transform']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='anchor']"/>
        /// <param name="onLeftAction">Channel that receives one value per swipe to the left action (author "Qt"). The swipes come from the
        /// delegate itself, no Interaction node is needed.</param>
        /// <param name="onRightAction">Channel that receives one value per swipe to the right action (author "Qt").</param>
        /// <param name="text">Label of the row.</param>
        /// <param name="icon">Image left of the text (LoadImage, LoadImage (Async), ToQtImage). Nothing = no icon. It is drawn as a square
        /// about 1.5 times the text size, fitted into it.</param>
        /// <param name="highlighted">Draws the delegate as the current row: its frame and text take the Checked state of the style. The
        /// state of an item view's current row goes here.</param>
        /// <param name="enabled">False greys the delegate out; it then takes no input.</param>
        /// <param name="leftAction">Label of the action behind the row on its left; the user swipes the row to the right to show it. Empty =
        /// no action, the row cannot be swiped to the right.</param>
        /// <param name="rightAction">Label of the action behind the row on its right; the user swipes the row to the left to show it. Empty =
        /// no action, the row cannot be swiped to the left.</param>
        /// <param name="swipeBehavior">What the row does when a swipe is completed: stay open and show the action until Close or until the
        /// user swipes back, or close by itself right after the action was reported.</param>
        /// <param name="close">A true after a false closes the row: it slides back and Position returns to 0.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='opacity']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='clip']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='debug']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='widget']/param[@name='interaction']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='effect']"/>
        /// <param name="style">Look of the widget. Unset fields come from the enclosing Group's style, else from the base style.</param>
        /// <param name="leftBang">True for one frame when a swipe to the left action was completed since the last frame.</param>
        /// <param name="rightBang">True for one frame when a swipe to the right action was completed since the last frame.</param>
        /// <param name="position">How far the row is swiped, from -1 (the right action fully shown) to 1 (the left action fully shown); last
        /// frame.</param>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='measuredSize']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/param[@name='sceneBounds']"/>
        /// <include file="../CommonPins.xml" path="docs/set[@name='element']/returns"/>
        [return: Pin(Name = "Output")]
        public IElement Update(
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool autoSize,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue("1, 0.4")] Vector2 size,
            Matrix transform,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(RectangleAnchor), nameof(RectangleAnchor.TopLeft))] RectangleAnchor anchor,
            [DefaultValue(null)] IChannel<Unit>? onLeftAction,
            [DefaultValue(null)] IChannel<Unit>? onRightAction,
            [DefaultValue("SwipeDelegate")] string text,
            [Pin(Visibility = PinVisibility.Optional)] QtImage? icon,
            [Pin(Visibility = PinVisibility.Optional)] bool highlighted,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(true)] bool enabled,
            [DefaultValue("Archive")] string leftAction,
            [DefaultValue("Delete")] string rightAction,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(typeof(SwipeBehavior), nameof(SwipeBehavior.StayOpen))] SwipeBehavior swipeBehavior,
            [Pin(Visibility = PinVisibility.Optional)] bool close,
            [Pin(Visibility = PinVisibility.Optional), DefaultValue(1f)] float opacity,
            [Pin(Visibility = PinVisibility.Optional)] bool clip,
            [Pin(Visibility = PinVisibility.Optional)] bool debug,
            [Pin(Visibility = PinVisibility.Optional)] Interaction? interaction,
            [Pin(Visibility = PinVisibility.Optional)] Effect? effect,
            [Pin(Visibility = PinVisibility.Optional)] Style? style,
            out bool leftBang,
            out bool rightBang,
            out float position,
            [Pin(Visibility = PinVisibility.Optional)] out Vector2 measuredSize,
            [Pin(Visibility = PinVisibility.Optional)] out RectangleF sceneBounds)
        {
            // Completed swipes come as EVENT_LEFT_ACTION / EVENT_RIGHT_ACTION, the position as EVENT_VALUE (f32): only the last of a frame counts.
            _node.Feedback.TakeSwipeActions(out int left, out int right);
            FeedbackChannels.WriteEvents(onLeftAction, left);
            FeedbackChannels.WriteEvents(onRightAction, right);
            leftBang = left > 0;
            rightBang = right > 0;
            if (_node.Feedback.TakeValue<float>(out var p))
                _position = p;
            position = _position;

            // Close is a pulse: each rise counts once; the counter goes to QtNative, which closes the row on a new value.
            if (close && !_closeWas)
                _closeCount++;
            _closeWas = close;

            return _node.Describe(
                new CommonInputs(size, transform, anchor, opacity, clip, debug, interaction, effect),
                new Props(text ?? string.Empty, icon, highlighted, enabled, autoSize, leftAction ?? string.Empty, rightAction ?? string.Empty,
                    swipeBehavior, _closeCount, style),
                out measuredSize, out sceneBounds);
        }

        public void Dispose() => _node.Dispose();
    }
}
