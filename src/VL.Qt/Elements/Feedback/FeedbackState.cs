using System.Collections.Generic;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Qt.Wire;

namespace VL.Qt.Elements
{
    /// <summary>
    /// State of one feedback slot (one element instance of a spread output). Main thread only.
    /// Every section has one writer: the <see cref="Reconciliation.FeedbackRouter"/> writes what Qt reports (setters are internal), the node
    /// only resets what it took through <see cref="ElementFeedback"/> (<c>Take*</c>, <c>ResetQml</c>); the messages have their own
    /// owners (see there).
    /// </summary>
    internal sealed class FeedbackState
    {
        // --- Item state (router; only the primary occurrence of an element writes it) ---

        public Vector2 MeasuredSize { get; internal set; }
        public RectangleF SceneBounds { get; internal set; }

        /// <summary>Video: playback position in seconds (0 until loaded).</summary>
        public float MediaPosition { get; internal set; }

        /// <summary>Video: media duration in seconds (0 until loaded).</summary>
        public float MediaDuration { get; internal set; }

        // --- Pointer (router; hover and press combine the bits of all feedback ids of the slot) ---

        public bool IsHovered { get; internal set; }
        public bool IsPressed { get; internal set; }

        /// <summary>Number of feedback ids bound to this slot whose Qt object is hovered; <see cref="IsHovered"/> is true while it is above 0.</summary>
        internal int HoverCount { get; set; }

        /// <summary>Number of feedback ids bound to this slot whose Qt object is pressed; <see cref="IsPressed"/> is true while it is above 0.</summary>
        internal int PressCount { get; set; }

        public Vector2 PointerPosition { get; internal set; }

        /// <summary>Point handler: a point (mouse button, finger, pen) is down on the item.</summary>
        public bool IsActive { get; internal set; }

        // --- Handler events (router writes, the node takes the pending ones) ---

        /// <summary>Clicks not yet taken by <see cref="ElementFeedback.TakeClicks"/>.</summary>
        public int PendingClicks { get; internal set; }

        /// <summary>Link handler: the address of the link under the mouse, empty when none.</summary>
        public string HoveredLink { get; internal set; } = string.Empty;

        /// <summary>Link handler: addresses of the clicks not yet taken by <see cref="ElementFeedback.TakeLinkClicks"/>, in order; null if none.</summary>
        internal List<string>? PendingLinkClicks { get; set; }

        /// <summary>Tap handler: tap count of the last tap (2 = double click), 0 before the first tap.</summary>
        public int TapCount { get; internal set; }

        /// <summary>Tap handler: long presses not yet taken by <see cref="ElementFeedback.TakeLongPresses"/>.</summary>
        public int PendingLongPresses { get; internal set; }

        /// <summary>Wheel handler: notches not yet taken by <see cref="ElementFeedback.TakeWheel"/>.</summary>
        public Vector2 PendingWheel { get; internal set; }

        /// <summary>
        /// Drag handler: translation of the running (or last) drag in units; kept after the release until the next
        /// drag.
        /// </summary>
        public Vector2 DragDelta { get; internal set; }

        /// <summary>Drag handler: number of EVENT_DRAG received, so a value equal to the last one (new drag) is still seen as new.</summary>
        public int DragUpdates { get; internal set; }

        /// <summary>Touch Points handler: points currently pressed in the item, sorted by id, in units. Empty when none.</summary>
        public Spread<TouchPoint> TouchPoints { get; internal set; } = Spread<TouchPoint>.Empty;

        /// <summary>Touch Points handler: number of EVENT_TOUCH_POINTS received (changes with every event).</summary>
        public int TouchUpdates { get; internal set; }

        /// <summary>Pinch handler: scale factor of the running (or last) gesture, 1 before the first one.</summary>
        public float PinchScale { get; internal set; } = 1f;

        /// <summary>Pinch handler: rotation of the running (or last) gesture in cycles, clockwise positive.</summary>
        public float PinchRotation { get; internal set; }

        /// <summary>Pinch handler: translation of the running (or last) gesture in units, parent space.</summary>
        public Vector2 PinchTranslation { get; internal set; }

        /// <summary>Pinch handler: pivot of scale and rotation (the fingers' centroid when the gesture began) in units, parent space.</summary>
        public Vector2 PinchPivot { get; internal set; }

        /// <summary>Pinch handler: number of EVENT_PINCH received, so an equal value (new gesture) is still seen as new.</summary>
        public int PinchUpdates { get; internal set; }

        /// <summary>Key handler: the item (or an item inside it) has the keyboard focus; true while <see cref="FocusCount"/> is above 0.</summary>
        public bool IsFocused { get; internal set; }

        /// <summary>Number of feedback ids bound to this slot whose Key handler has the focus; <see cref="IsFocused"/> is true while it is above 0.</summary>
        internal int FocusCount { get; set; }

        /// <summary>Key handler: key records not yet taken by <see cref="ElementFeedback.TakeKeys"/>, in order of arrival; null if none ever came.</summary>
        internal List<KeyRecord>? PendingKeys { get; set; }

        /// <summary>Dialog: button clicks and closes not yet taken by <see cref="ElementFeedback.TakeDialogRecords"/>, in order of
        /// arrival; null if none ever came.</summary>
        internal List<DialogRecord>? PendingDialogRecords { get; set; }

        /// <summary>System dialog: what the user picked last (EVENT_DIALOG_SELECTION) and not yet taken by
        /// <see cref="ElementFeedback.TakeDialogSelection"/>: Spread&lt;string&gt; of paths, Color4 or Font; null if none is pending.</summary>
        internal object? PendingDialogSelection { get; set; }

        /// <summary>ListView: (slot, row) records not yet taken by <see cref="ElementFeedback.TakeSlotRecords"/>, in order of
        /// arrival; null if none ever came.</summary>
        internal List<(int Slot, int Row)>? PendingSlotRecords { get; set; }

        /// <summary>TableView: (slot, column) records not yet taken by <see cref="ElementFeedback.TakeSlotColumnRecords"/>, in order of
        /// arrival; null if none ever came.</summary>
        internal List<(int Slot, int Column)>? PendingSlotColumnRecords { get; set; }

        /// <summary>TableView: the column of the last user change (EVENT_VIEW_CURRENT_COLUMN) not yet taken by
        /// <see cref="ElementFeedback.TakeCurrentColumn"/>; -1 if none is pending.</summary>
        internal int PendingCurrentColumn { get; set; } = -1;

        /// <summary>Item view: the selection after the last user change (EVENT_VIEW_SELECTION, ascending rows) not yet taken by
        /// <see cref="ElementFeedback.TakeSelection"/>; null if none is pending.</summary>
        internal int[]? PendingSelection { get; set; }

        /// <summary>Item view: the row of the last activation (EVENT_VIEW_ACTIVATED) not yet taken by
        /// <see cref="ElementFeedback.TakeActivated"/>; -1 if none is pending.</summary>
        internal int PendingActivated { get; set; } = -1;

        /// <summary>TreeView: the expanded items after the last user change (EVENT_VIEW_EXPANDED, ascending indices) not yet taken by
        /// <see cref="ElementFeedback.TakeExpanded"/>; null if none is pending.</summary>
        internal int[]? PendingExpanded { get; set; }

        /// <summary>SwipeDelegate: completed swipes to the left action (EVENT_LEFT_ACTION) not yet taken by
        /// <see cref="ElementFeedback.TakeSwipeActions"/>.</summary>
        internal int PendingLeftActions { get; set; }

        /// <summary>SwipeDelegate: completed swipes to the right action (EVENT_RIGHT_ACTION) not yet taken by
        /// <see cref="ElementFeedback.TakeSwipeActions"/>.</summary>
        internal int PendingRightActions { get; set; }

        // --- Value input (router writes, the node takes it) ---

        /// <summary>
        /// The last user change (EVENT_VALUE) not yet taken by <see cref="ElementFeedback.TakeValue{T}"/>.
        /// Several changes between two takes keep the last one.
        /// </summary>
        internal bool HasPendingValue { get; set; }

        /// <summary>Value type of <see cref="PendingValue"/> (<see cref="Protocol.ValueType"/>).</summary>
        internal ushort PendingValueType { get; set; }

        /// <summary>
        /// Pending user value for <see cref="Protocol.ValueType.I32"/>, <see cref="Protocol.ValueType.F32"/> and <see
        /// cref="Protocol.ValueType.Bool"/> (the bits of the value); the bits of x for <see cref="Protocol.ValueType.Vec2"/>.
        /// </summary>
        internal int PendingValue { get; set; }

        /// <summary>The bits of y of a pending <see cref="Protocol.ValueType.Vec2"/> (RangeSlider).</summary>
        internal int PendingValueY { get; set; }

        /// <summary>Pending user value for <see cref="Protocol.ValueType.String"/>.</summary>
        internal string? PendingString { get; set; }

        /// <summary>Pending user value for <see cref="Protocol.ValueType.F32Array"/> (SplitView sizes, logical pixels).</summary>
        internal float[]? PendingFloats { get; set; }

        /// <summary>Logical pixels per unit of the window the pending value came from; divides a value that is a length.</summary>
        internal float PendingUnitScale { get; set; } = 1f;

        // --- QML (router writes, the node takes the signals and resets) ---

        /// <summary>
        /// QmlElement: last value of each root property that QML changed, by name; null until the first change. Cleared by <see
        /// cref="ElementFeedback.ResetQml"/>.
        /// </summary>
        internal Dictionary<string, object>? QmlProperties { get; set; }

        /// <summary>
        /// QmlElement: number of changes written into <see cref="QmlProperties"/> (also by a reset), so a node sees that there is
        /// something new.
        /// </summary>
        internal int QmlPropertyUpdates { get; set; }

        /// <summary>QmlElement: signals not yet taken by <see cref="ElementFeedback.TakeQmlSignals"/>, in order of arrival.</summary>
        internal List<QmlSignal>? PendingQmlSignals { get; set; }

        // --- Messages (shown at the element node; Warning and BuildError keep one message per source, Error and ApplyError have one writer each) ---

        /// <summary>
        /// Warnings of every writer (effect fold warning, Video and interaction duplicate), joined with a space in the order
        /// they were set; null if none.
        /// </summary>
        public string? Warning => Joined(MessageKind.Warning);

        /// <summary>Error reported by Qt for the element (e.g. file not found), null if none. Written by the router only.</summary>
        public string? Error { get; internal set; }

        /// <summary>
        /// Error of the last failed apply that addressed this element (e.g. a value Qt rejected), null if none.
        /// Set and cleared by the scene after an apply; kept across the resync, unlike <see cref="Error"/>.
        /// </summary>
        public string? ApplyError { get; internal set; }

        /// <summary>
        /// Containers: errors of the last failed <see cref="Styles.IStylable.Build"/> of the children (one per child, joined
        /// with a space), null if none. Set and cleared by the reconciler through <see cref="SetMessage"/>.
        /// </summary>
        public string? BuildError => Joined(MessageKind.BuildError);

        /// <summary>
        /// Sets (or, with null, removes) the message of <paramref name="source"/> and <paramref name="kind"/>. Every source
        /// keeps its own message, so writers neither overwrite nor clear each other's; a source is any stable object (the
        /// mirror or a constant of the writer). The list is allocated with the first message.
        /// </summary>
        public void SetMessage(object source, MessageKind kind, string? text)
        {
            if (_messages is { } messages)
            {
                for (int i = 0; i < messages.Count; i++)
                {
                    if (!ReferenceEquals(messages[i].Source, source) || messages[i].Kind != kind)
                        continue;
                    if (text is null)
                        messages.RemoveAt(i);
                    else
                        messages[i] = new Message(source, kind, text);
                    return;
                }
            }
            if (text is not null)
                (_messages ??= new List<Message>()).Add(new Message(source, kind, text));
        }

        private string? Joined(MessageKind kind)
        {
            if (_messages is not { } messages)
                return null;
            string? joined = null;
            for (int i = 0; i < messages.Count; i++)
            {
                if (messages[i].Kind == kind)
                    joined = joined is null ? messages[i].Text : $"{joined} {messages[i].Text}";
            }
            return joined;
        }

        private readonly record struct Message(object Source, MessageKind Kind, string Text);

        private List<Message>? _messages;
    }
}
