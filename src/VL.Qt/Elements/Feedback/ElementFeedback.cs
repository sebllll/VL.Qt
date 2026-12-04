using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Stride.Core.Mathematics;
using VL.Lib.Collections;
using VL.Qt.Wire;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Stable per-node-instance receiver of runtime state (hover, press, measured size, ...), one
    /// <see cref="FeedbackState"/> per feedback slot. Plain data: filled from the events of Qt one frame after Qt produced
    /// them, read by the element node. No reference to Qt or native objects. Main thread only.
    /// </summary>
    internal sealed class ElementFeedback
    {
        private readonly List<FeedbackState> _states = new();

        /// <summary>Number of slots currently allocated.</summary>
        public int Count => _states.Count;

        /// <summary>Returns the state for <paramref name="index"/>, growing the slot list if needed.</summary>
        public FeedbackState this[int index]
        {
            get
            {
                if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
                while (_states.Count <= index) _states.Add(new FeedbackState());
                return _states[index];
            }
        }

        /// <summary>Returns the state if the slot exists, without allocating.</summary>
        public bool TryGet(int index, [NotNullWhen(true)] out FeedbackState? state)
        {
            if (index >= 0 && index < _states.Count) { state = _states[index]; return true; }
            state = null;
            return false;
        }

        /// <summary>Shrinks to <paramref name="count"/> slots (spread got shorter); never grows.</summary>
        public void TrimTo(int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (count < _states.Count) _states.RemoveRange(count, _states.Count - count);
        }

        // --- API for the element nodes. Values are written by the FeedbackRouter after each poll,
        // i.e. 1 frame latency. Reading a slot that never received an event returns the default. ---

        /// <summary>Pointer is over the item (Hover node and handler feedback).</summary>
        public bool IsHovered(int index = 0) => TryGet(index, out var s) && s.IsHovered;

        /// <summary>Item is pressed (Hover node and handler feedback).</summary>
        public bool IsPressed(int index = 0) => TryGet(index, out var s) && s.IsPressed;

        /// <summary>
        /// Number of clicks since the last call, and resets it (call it once per Update of the element node; clicks
        /// that arrive while nobody takes them stay pending). Elements: Button clicks only.
        /// </summary>
        public int TakeClicks(int index = 0)
        {
            if (!TryGet(index, out var s) || s.PendingClicks <= 0)
                return 0;
            int clicks = s.PendingClicks;
            s.PendingClicks = 0;
            return clicks;
        }

        /// <summary>
        /// Value input: takes the last user change (EVENT_VALUE) since the last call, and resets it. Returns
        /// false if there is none or its value type does not match <typeparamref name="T"/> (int = i32, float = f32,
        /// bool, string, Vector2 = vec2, Spread&lt;float&gt; = f32 array); a mismatching change is dropped. With
        /// <paramref name="lengths"/> a vec2 or f32 array is a length in logical pixels and comes back in units (ScrollView,
        /// SplitView). Call once per Update. No allocation except for an f32 array.
        /// </summary>
        public bool TakeValue<T>(out T value, int index = 0, bool lengths = false)
        {
            value = default!;
            if (!TryGet(index, out var s) || !s.HasPendingValue)
                return false;
            s.HasPendingValue = false;
            int bits = s.PendingValue;
            var str = s.PendingString;
            s.PendingString = null;
            var floats = s.PendingFloats;
            s.PendingFloats = null;
            float unit = lengths && s.PendingUnitScale > 0 ? s.PendingUnitScale : 1f;
            switch (s.PendingValueType)
            {
                case Protocol.ValueType.I32 when typeof(T) == typeof(int):
                    value = Unsafe.As<int, T>(ref bits);
                    return true;
                case Protocol.ValueType.F32 when typeof(T) == typeof(float):
                    float f = BitConverter.Int32BitsToSingle(bits);
                    value = Unsafe.As<float, T>(ref f);
                    return true;
                case Protocol.ValueType.Bool when typeof(T) == typeof(bool):
                    bool b = bits != 0;
                    value = Unsafe.As<bool, T>(ref b);
                    return true;
                case Protocol.ValueType.String when typeof(T) == typeof(string):
                    str ??= string.Empty;
                    value = Unsafe.As<string, T>(ref str);
                    return true;
                case Protocol.ValueType.Vec2 when typeof(T) == typeof(Vector2):
                    var v = new Vector2(BitConverter.Int32BitsToSingle(bits), BitConverter.Int32BitsToSingle(s.PendingValueY)) / unit;
                    value = Unsafe.As<Vector2, T>(ref v);
                    return true;
                case Protocol.ValueType.F32Array when typeof(T) == typeof(Spread<float>):
                    var builder = new SpreadBuilder<float>(floats?.Length ?? 0);
                    if (floats is not null)
                        foreach (var x in floats)
                            builder.Add(x / unit);
                    var spread = builder.ToSpread();
                    value = Unsafe.As<Spread<float>, T>(ref spread);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Most link clicks kept for a node that does not take them; further ones are dropped.</summary>
        internal const int MaxPendingLinkClicks = 4096;

        /// <summary>Most signals kept for a node that does not take them (QmlElement); further ones are dropped.</summary>
        internal const int MaxPendingQmlSignals = 4096;

        /// <summary>QmlElement: the last value of each root property that QML changed. The live table: copy it, do not keep it. Null if none yet.</summary>
        internal Dictionary<string, object>? QmlPropertyValues(int index = 0) => TryGet(index, out var s) ? s.QmlProperties : null;

        /// <summary>
        /// QmlElement: number of property changes (and resets) so far; differs from the last call when <see
        /// cref="QmlPropertyValues"/> has something new.
        /// </summary>
        internal int QmlPropertyUpdates(int index = 0) => TryGet(index, out var s) ? s.QmlPropertyUpdates : 0;

        /// <summary>Stores a property change reported by QML (EVENT_QML_PROPERTY): the last value per name counts.</summary>
        internal void SetQmlProperty(int index, string name, object value)
        {
            var s = this[index];
            (s.QmlProperties ??= new Dictionary<string, object>(StringComparer.Ordinal))[name] = value;
            unchecked { s.QmlPropertyUpdates++; }
        }

        /// <summary>Queues a signal of the QML root (EVENT_QML_SIGNAL); dropped beyond <see cref="MaxPendingQmlSignals"/> (nobody takes them).</summary>
        internal void AddQmlSignal(int index, QmlSignal signal)
        {
            var s = this[index];
            s.PendingQmlSignals ??= new List<QmlSignal>();
            if (s.PendingQmlSignals.Count < MaxPendingQmlSignals)
                s.PendingQmlSignals.Add(signal);
        }

        /// <summary>QmlElement: takes the signals that arrived since the last call, in order, and resets them. Call once per Update.</summary>
        internal Spread<QmlSignal> TakeQmlSignals(int index = 0)
        {
            if (!TryGet(index, out var s) || s.PendingQmlSignals is not { Count: > 0 } pending)
                return Spread<QmlSignal>.Empty;
            var taken = pending.ToSpread();
            pending.Clear();
            return taken;
        }

        /// <summary>QmlElement: forgets the property values and the pending signals (the node reloaded the file or loads another one).</summary>
        internal void ResetQml(int index = 0)
        {
            if (!TryGet(index, out var s))
                return;
            s.QmlProperties?.Clear();
            s.PendingQmlSignals?.Clear();
            unchecked { s.QmlPropertyUpdates++; }
        }

        /// <summary>Tap count of the last tap, 0 before the first tap (Click node).</summary>
        public int TapCount(int index = 0) => TryGet(index, out var s) ? s.TapCount : 0;

        /// <summary>Number of long presses since the last call, and resets it (Click node; call once per Update).</summary>
        public int TakeLongPresses(int index = 0)
        {
            if (!TryGet(index, out var s) || s.PendingLongPresses <= 0)
                return 0;
            int count = s.PendingLongPresses;
            s.PendingLongPresses = 0;
            return count;
        }

        /// <summary>The address of the link under the mouse, empty when none (Link node).</summary>
        public string HoveredLink(int index = 0) => TryGet(index, out var s) ? s.HoveredLink : string.Empty;

        /// <summary>
        /// The addresses of the link clicks since the last call, in order, and resets them (Link node; call once per Update). Null
        /// when there is none: allocates only when a click arrived.
        /// </summary>
        public string[]? TakeLinkClicks(int index = 0)
        {
            if (!TryGet(index, out var s) || s.PendingLinkClicks is not { Count: > 0 } clicks)
                return null;
            var taken = clicks.ToArray();
            clicks.Clear();
            return taken;
        }

        /// <summary>Most key records kept for a node that does not take them; further ones are dropped.</summary>
        internal const int MaxPendingKeys = 4096;

        /// <summary>Key handler: the item (or an item inside it) has the keyboard focus of a focused window or scene.</summary>
        public bool IsFocused(int index = 0) => TryGet(index, out var s) && s.IsFocused;

        /// <summary>Queues a key record (EVENT_KEY); dropped beyond <see cref="MaxPendingKeys"/> (nobody takes them).</summary>
        internal void AddKey(int index, KeyRecord record)
        {
            var s = this[index];
            s.PendingKeys ??= new List<KeyRecord>();
            if (s.PendingKeys.Count < MaxPendingKeys)
                s.PendingKeys.Add(record);
        }

        /// <summary>
        /// Key node: appends the key records that arrived since the last call to <paramref name="into"/>, in order, and resets them
        /// (call once per Update). Allocates nothing once the lists have their size.
        /// </summary>
        internal void TakeKeys(List<KeyRecord> into, int index = 0)
        {
            if (!TryGet(index, out var s) || s.PendingKeys is not { Count: > 0 } pending)
                return;
            into.AddRange(pending);
            pending.Clear();
        }

        /// <summary>Most dialog records kept for a node that does not take them; further ones are dropped.</summary>
        internal const int MaxPendingDialogRecords = 4096;

        /// <summary>Queues a button click or close of a Dialog (EVENT_DIALOG); dropped beyond <see cref="MaxPendingDialogRecords"/>.</summary>
        internal void AddDialogRecord(int index, DialogRecord record)
        {
            var s = this[index];
            s.PendingDialogRecords ??= new List<DialogRecord>();
            if (s.PendingDialogRecords.Count < MaxPendingDialogRecords)
                s.PendingDialogRecords.Add(record);
        }

        /// <summary>
        /// Dialog node: appends the records that arrived since the last call to <paramref name="into"/>, in order, and resets them
        /// (call once per Update). Allocates nothing once the lists have their size.
        /// </summary>
        internal void TakeDialogRecords(List<DialogRecord> into, int index = 0)
        {
            if (!TryGet(index, out var s) || s.PendingDialogRecords is not { Count: > 0 } pending)
                return;
            into.AddRange(pending);
            pending.Clear();
        }

        /// <summary>System dialog: keeps what the user picked (EVENT_DIALOG_SELECTION); a later one replaces it.</summary>
        internal void SetDialogSelection(int index, object selection) => this[index].PendingDialogSelection = selection;

        /// <summary>
        /// System dialog node: returns what the user picked since the last call and resets it, or null if nothing (call once per
        /// Update, before the dialog records).
        /// </summary>
        internal object? TakeDialogSelection(int index = 0)
        {
            if (!TryGet(index, out var s) || s.PendingDialogSelection is not { } selection)
                return null;
            s.PendingDialogSelection = null;
            return selection;
        }

        /// <summary>Queues that a delegate slot of a ListView shows another row (EVENT_VIEW_SLOT); QtNative sends at most one record
        /// per slot and poll, so the list stays as small as the number of slots.</summary>
        internal void AddSlotRecord(int index, int slot, int row)
        {
            var s = this[index];
            s.PendingSlotRecords ??= new List<(int Slot, int Row)>();
            s.PendingSlotRecords.Add((slot, row));
        }

        /// <summary>
        /// ListView node: appends the slot records that arrived since the last call to <paramref name="into"/>, in order, and
        /// resets them (call once per Update). Allocates nothing once the lists have their size.
        /// </summary>
        internal void TakeSlotRecords(List<(int Slot, int Row)> into, int index = 0)
        {
            if (!TryGet(index, out var s) || s.PendingSlotRecords is not { Count: > 0 } pending)
                return;
            into.AddRange(pending);
            pending.Clear();
        }

        /// <summary>Queues that a cell slot of a TableView shows another column (EVENT_VIEW_SLOT_COLUMN, sent before the row record of the slot).</summary>
        internal void AddSlotColumnRecord(int index, int slot, int column)
        {
            var s = this[index];
            s.PendingSlotColumnRecords ??= new List<(int Slot, int Column)>();
            s.PendingSlotColumnRecords.Add((slot, column));
        }

        /// <summary>TableView node: appends the slot column records that arrived since the last call to <paramref name="into"/>, in order,
        /// and resets them (call once per Update, with <see cref="TakeSlotRecords"/>).</summary>
        internal void TakeSlotColumnRecords(List<(int Slot, int Column)> into, int index = 0)
        {
            if (!TryGet(index, out var s) || s.PendingSlotColumnRecords is not { Count: > 0 } pending)
                return;
            into.AddRange(pending);
            pending.Clear();
        }

        /// <summary>TableView: the current column after a user change (EVENT_VIEW_CURRENT_COLUMN); a later one replaces it.</summary>
        internal void SetCurrentColumn(int index, int column) => this[index].PendingCurrentColumn = column;

        /// <summary>TableView: the column the user made current since the last call, and resets it; -1 if none. Call once per Update.</summary>
        internal int TakeCurrentColumn(int index = 0)
        {
            if (!TryGet(index, out var s))
                return -1;
            int column = s.PendingCurrentColumn;
            s.PendingCurrentColumn = -1;
            return column;
        }

        /// <summary>Item view: the selection after a user change (EVENT_VIEW_SELECTION); a later one replaces it.</summary>
        internal void SetSelection(int index, int[] rows) => this[index].PendingSelection = rows;

        /// <summary>Item view: the selected rows (ascending) after the last user change since the last call, and resets it; null if
        /// there was none. Call once per Update.</summary>
        internal int[]? TakeSelection(int index = 0)
        {
            if (!TryGet(index, out var s) || s.PendingSelection is not { } rows)
                return null;
            s.PendingSelection = null;
            return rows;
        }

        /// <summary>TreeView: the expanded items after a user change (EVENT_VIEW_EXPANDED); a later one replaces it.</summary>
        internal void SetExpanded(int index, int[] items) => this[index].PendingExpanded = items;

        /// <summary>TreeView: the expanded items (ascending) after the last user change since the last call, and resets it; null if
        /// there was none. Call once per Update.</summary>
        internal int[]? TakeExpanded(int index = 0)
        {
            if (!TryGet(index, out var s) || s.PendingExpanded is not { } items)
                return null;
            s.PendingExpanded = null;
            return items;
        }

        /// <summary>Item view: an activated row (EVENT_VIEW_ACTIVATED); of several between two takes the last counts.</summary>
        internal void SetActivated(int index, int row) => this[index].PendingActivated = row;

        /// <summary>Item view: the row activated last since the last call, and resets it; -1 if none. Call once per Update.</summary>
        internal int TakeActivated(int index = 0)
        {
            if (!TryGet(index, out var s))
                return -1;
            int row = s.PendingActivated;
            s.PendingActivated = -1;
            return row;
        }

        /// <summary>SwipeDelegate: adds <paramref name="count"/> completed swipes to the left (<paramref name="left"/>) or right action.</summary>
        internal void AddSwipeActions(int index, bool left, int count)
        {
            var s = this[index];
            if (left)
                s.PendingLeftActions = (int)Math.Min((long)s.PendingLeftActions + count, int.MaxValue);
            else
                s.PendingRightActions = (int)Math.Min((long)s.PendingRightActions + count, int.MaxValue);
        }

        /// <summary>SwipeDelegate: the completed swipes to the left and to the right action since the last call, and resets them. Call once
        /// per Update.</summary>
        internal void TakeSwipeActions(out int left, out int right, int index = 0)
        {
            left = right = 0;
            if (!TryGet(index, out var s))
                return;
            left = s.PendingLeftActions;
            right = s.PendingRightActions;
            s.PendingLeftActions = s.PendingRightActions = 0;
        }

        /// <summary>A point is down on the item (Point node).</summary>
        public bool IsActive(int index = 0) => TryGet(index, out var s) && s.IsActive;

        /// <summary>
        /// Wheel notches (angleDelta / 120) since the last call, and resets it (Wheel node; call once per Update).
        /// </summary>
        public Vector2 TakeWheel(int index = 0)
        {
            if (!TryGet(index, out var s))
                return default;
            var wheel = s.PendingWheel;
            s.PendingWheel = default;
            return wheel;
        }

        /// <summary>Drag handler: translation of the running (or last) drag in units.</summary>
        public Vector2 DragDelta(int index = 0) => TryGet(index, out var s) ? s.DragDelta : default;

        /// <summary>Drag handler: number of drag updates received so far (changes with every EVENT_DRAG).</summary>
        public int DragUpdates(int index = 0) => TryGet(index, out var s) ? s.DragUpdates : 0;

        /// <summary>Touch Points handler: the points pressed in the item right now. The same instance until the next event.</summary>
        public Spread<TouchPoint> TouchPoints(int index = 0) => TryGet(index, out var s) ? s.TouchPoints : Spread<TouchPoint>.Empty;

        /// <summary>Touch Points handler: number of touch events received so far.</summary>
        public int TouchUpdates(int index = 0) => TryGet(index, out var s) ? s.TouchUpdates : 0;

        /// <summary>Pinch handler: scale factor of the running (or last) gesture, 1 before the first.</summary>
        public float PinchScale(int index = 0) => TryGet(index, out var s) ? s.PinchScale : 1f;

        /// <summary>Pinch handler: rotation in cycles, clockwise positive.</summary>
        public float PinchRotation(int index = 0) => TryGet(index, out var s) ? s.PinchRotation : 0f;

        /// <summary>Pinch handler: translation in units.</summary>
        public Vector2 PinchTranslation(int index = 0) => TryGet(index, out var s) ? s.PinchTranslation : default;

        /// <summary>Pinch handler: pivot in units.</summary>
        public Vector2 PinchPivot(int index = 0) => TryGet(index, out var s) ? s.PinchPivot : default;

        /// <summary>Pinch handler: number of pinch updates received so far.</summary>
        public int PinchUpdates(int index = 0) => TryGet(index, out var s) ? s.PinchUpdates : 0;

        /// <summary>Last pointer position, local to the item, in units (Hover and Point node).</summary>
        public Vector2 PointerPosition(int index = 0) => TryGet(index, out var s) ? s.PointerPosition : default;

        /// <summary>Implicit size of the item (Text: actual text size), in units.</summary>
        public Vector2 MeasuredSize(int index = 0) => TryGet(index, out var s) ? s.MeasuredSize : default;

        /// <summary>Bounding rectangle of the item in window (scene) coordinates, in units.</summary>
        public RectangleF SceneBounds(int index = 0) => TryGet(index, out var s) ? s.SceneBounds : default;

        /// <summary>Video: playback position in seconds (0 until the media is loaded).</summary>
        public float MediaPosition(int index = 0) => TryGet(index, out var s) ? s.MediaPosition : 0;

        /// <summary>Video: media duration in seconds (0 until the media is loaded).</summary>
        public float MediaDuration(int index = 0) => TryGet(index, out var s) ? s.MediaDuration : 0;

        /// <summary>First warning of any slot (e.g. duplicate from the reconciler), null if none.</summary>
        public string? Warning
        {
            get
            {
                for (int i = 0; i < _states.Count; i++)
                    if (_states[i].Warning is { } w)
                        return w;
                return null;
            }
        }

        /// <summary>
        /// First error of any slot (reported by Qt, e.g. a file that cannot be opened, or a rejected apply, or a
        /// failed Build of an IStylable child), null if none.
        /// </summary>
        public string? Error
        {
            get
            {
                for (int i = 0; i < _states.Count; i++)
                    if ((_states[i].ApplyError ?? _states[i].Error ?? _states[i].BuildError) is { } e)
                        return e;
                return null;
            }
        }
    }
}
