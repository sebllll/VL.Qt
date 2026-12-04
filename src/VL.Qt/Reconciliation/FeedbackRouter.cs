using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using VL.Lib.Collections;
using VL.Lib.IO;
using Stride.Core.Mathematics;
using VL.Qt.Elements;
using VL.Qt.Wire;

namespace VL.Qt.Reconciliation
{
    /// <summary>
    /// Feedback ids of one window: <c>uint feedbackId ↔ FeedbackSlot</c>. The reconciler acquires an id per binding and releases
    /// it on unbind, slot change or destroy; <see cref="Dispatch"/> writes the poll buffer into the bound slots. Ids count up and
    /// are not reused, so late events of a released id are dropped. Several ids may share a slot (one per occurrence). Main thread only.
    /// Design: docs/design/reconciler.md, "Feedback binding"; docs/design/events-and-interaction.md, "Feedback binding".
    /// </summary>
    internal sealed class FeedbackRouter
    {
        private struct Binding
        {
            public Binding(FeedbackSlot slot, bool primary)
            {
                Slot = slot;
                Primary = primary;
                Hovered = false;
                Pressed = false;
                Focused = false;
            }

            public FeedbackSlot Slot { get; }
            public bool Primary { get; set; }

            /// <summary>This id's hover bit, counted in <see cref="FeedbackState.HoverCount"/>.</summary>
            public bool Hovered { get; set; }

            /// <summary>This id's press bit, counted in <see cref="FeedbackState.PressCount"/>.</summary>
            public bool Pressed { get; set; }

            /// <summary>This id's focus bit, counted in <see cref="FeedbackState.FocusCount"/>.</summary>
            public bool Focused { get; set; }
        }

        private readonly Dictionary<uint, Binding> _slots = new();
        private uint _last;

        /// <summary>Number of live ids.</summary>
        public int Count => _slots.Count;

        /// <summary>
        /// New id (≠ 0) for <paramref name="slot"/>. <paramref name="primary"/> = false for a further occurrence of
        /// an element: its state values are dropped and its release leaves the slot alone.
        /// </summary>
        public uint Acquire(FeedbackSlot slot, bool primary = true)
        {
            if (slot.IsNone)
                throw new ArgumentException("no feedback", nameof(slot));
            do
            {
                unchecked { _last++; }
            }
            while (_last == 0 || _slots.ContainsKey(_last));
            _slots.Add(_last, new Binding(slot, primary));
            return _last;
        }

        /// <summary>Whether <paramref name="feedbackId"/> is live and primary.</summary>
        public bool IsPrimary(uint feedbackId) => _slots.TryGetValue(feedbackId, out var b) && b.Primary;

        /// <summary>
        /// Demotes <paramref name="feedbackId"/> to a further occurrence (false) or promotes it (true); 0 / unknown: no-op.
        /// A demotion resets the slot's state like <see cref="Release"/>: another occurrence becomes primary with a new
        /// feedbackId and BIND, and QtNative sends only what differs from nothing (an error that is gone would never be
        /// cleared). The id keeps its hover and press bits, its Qt object is still hovered or pressed.
        /// The reconciler promotes by a new feedbackId and BIND instead, so QtNative sends the current state again.
        /// </summary>
        public void SetPrimary(uint feedbackId, bool primary)
        {
            ref var b = ref CollectionsMarshal.GetValueRefOrNullRef(_slots, feedbackId);
            if (feedbackId == 0 || Unsafe.IsNullRef(ref b) || b.Primary == primary)
                return;
            b.Primary = primary;
            if (!primary)
                ResetPrimaryState(b.Slot);
        }

        /// <summary>
        /// Frees <paramref name="feedbackId"/> (0 / unknown: no-op) and takes back its hover and press bits: the slot stays
        /// hovered or pressed while another id still holds one. A primary feedbackId also clears active, the pending taps and
        /// wheel and the error of its slot; a further occurrence's feedbackId leaves those as they are.
        /// </summary>
        public void Release(uint feedbackId)
        {
            if (feedbackId != 0 && _slots.Remove(feedbackId, out var b))
                Free(b);
        }

        /// <summary>Takes back the bits of a freed <paramref name="b"/>; a primary one also resets the slot's other state.</summary>
        private static void Free(in Binding b)
        {
            if (!b.Slot.Feedback!.TryGet(b.Slot.Index, out var state))
                return;
            if (b.Hovered)
                state.HoverCount--;
            if (b.Pressed)
                state.PressCount--;
            if (b.Focused)
                state.FocusCount--;
            state.IsHovered = state.HoverCount > 0;
            state.IsPressed = state.PressCount > 0;
            state.IsFocused = state.FocusCount > 0;
            if (b.Primary)
                ResetPrimaryState(b.Slot);
        }

        /// <summary>Resets what only the primary id writes or the handler owns (not hover and press, which follow the bits of all ids).</summary>
        private static void ResetPrimaryState(FeedbackSlot slot)
        {
            if (slot.Feedback!.TryGet(slot.Index, out var state))
            {
                state.IsActive = false;
                state.HoveredLink = string.Empty;
                state.TapCount = 0;
                state.PendingLongPresses = 0;
                state.PendingWheel = default;
                state.PendingKeys?.Clear(); // the records belong to the old handler
                if (state.TouchPoints.Count > 0)
                {
                    state.TouchPoints = Spread<TouchPoint>.Empty; // the points belong to the old handler
                    unchecked { state.TouchUpdates++; }
                }
                state.Error = null; // the element is gone (or re-bound: QtNative sends its current error again)
            }
        }

        /// <summary>
        /// Mapping of the scene the poll buffers come from, set by <see cref="Reconciler.Update(Element?, in SpaceMapping)"/>:
        /// <see cref="Dispatch"/> converts the logical pixels of Qt to units with it.
        /// </summary>
        public SpaceMapping Mapping { get; set; } = SpaceMapping.Default;

        /// <summary>
        /// Frees all ids at once, like <see cref="Release"/> for each, for <see cref="Reconciler.Discard"/>, which does not walk the
        /// mirror. A disposed renderer releases its ids one by one with the mirror (<c>Reconciler.Clear</c>).
        /// </summary>
        public void Clear()
        {
            foreach (var b in _slots.Values)
                Free(b);
            _slots.Clear();
        }

        /// <summary>
        /// Writes the records of a poll buffer (<see cref="EventReader"/>) into the bound slots. The id resolves
        /// to the slot of the binding (feedback + slot index); one item = one binding, so several elements on
        /// one feedback are told apart by their ids.
        /// Records with an unknown id, an unknown event or a too short payload are ignored. Values from Qt (logical pixels)
        /// are converted to units (<see cref="Mapping"/>; SceneBounds is in root coordinates, QtNative maps it). State values
        /// (Measured, SceneBounds, Media, Error) of an id that is not primary are ignored too.
        /// </summary>
        public DispatchResult Dispatch(ReadOnlySpan<byte> poll)
        {
            int applied = 0, ignored = 0;
            var r = new EventReader(poll);
            while (r.MoveNext())
            {
                ref var b = ref CollectionsMarshal.GetValueRefOrNullRef(_slots, r.FeedbackId);
                if (!Unsafe.IsNullRef(ref b) && (b.Primary || !IsState(r.Event)) && Apply(ref r, ref b, Mapping))
                    applied++;
                else
                    ignored++;
            }
            return new DispatchResult(applied, ignored, r.Error);
        }

        /// <summary>Events that report the state of an element (only the primary occurrence writes them).</summary>
        private static bool IsState(ushort ev)
            => ev == Protocol.EventId.Measured || ev == Protocol.EventId.SceneBounds || ev == Protocol.EventId.Media || ev == Protocol.EventId.Error;

        private static float ReadF32(ReadOnlySpan<byte> p, int offset)
            => System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(p.Slice(offset));

        private const int touchPointSize = 24;
        private const int maxTouchPoints = 64;

        /// <summary>EVENT_TOUCH_POINTS: u32 count, then per point id, x, y, pressure, w, h. Sent on change, i.e. every frame of a moving
        /// touch: the points are structs, one spread is allocated per event.</summary>
        private static bool ApplyTouchPoints(ReadOnlySpan<byte> payload, FeedbackState state, in SpaceMapping mapping)
        {
            if (payload.Length < 4)
                return false;
            uint count = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(payload);
            if (count > maxTouchPoints || payload.Length < 4 + (long)count * touchPointSize)
                return false;
            if (count == 0)
            {
                if (state.TouchPoints.Count == 0)
                    return true; // already empty
                state.TouchPoints = Spread<TouchPoint>.Empty;
            }
            else
            {
                var builder = new SpreadBuilder<TouchPoint>((int)count);
                for (int i = 0; i < count; i++)
                {
                    var p = payload.Slice(4 + i * touchPointSize, touchPointSize);
                    builder.Add(new TouchPoint(
                        (int)Math.Min(System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(p), int.MaxValue),
                        mapping.FromQt(new Vector2(ReadF32(p, 4), ReadF32(p, 8))),
                        ReadF32(p, 12),
                        mapping.FromQt(new Vector2(ReadF32(p, 16), ReadF32(p, 20)))));
                }
                state.TouchPoints = builder.ToSpread();
            }
            unchecked { state.TouchUpdates++; }
            return true;
        }

        /// <summary>
        /// EVENT_VALUE: u16 value type, u16 0, then the value encoded like SET (i32, f32, bool u8, string u32 len + UTF-8, vec2, f32 array
        /// u32 count + floats). Sent only after a user change, so allocating the string or array is fine. Keeps the last change until it
        /// is taken, with the unit scale of the window, for a value that is a length (ScrollView, SplitView).
        /// </summary>
        private static bool ApplyValue(ReadOnlySpan<byte> payload, ElementFeedback feedback, int index, in SpaceMapping mapping)
        {
            if (payload.Length < 4)
                return false;
            ushort type = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(payload);
            var v = payload.Slice(4);
            int bits = 0;
            int bitsY = 0;
            string? str = null;
            float[]? floats = null;
            switch (type)
            {
                case Protocol.ValueType.I32:
                case Protocol.ValueType.F32:
                    if (v.Length < 4) return false;
                    bits = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(v);
                    break;
                case Protocol.ValueType.Bool:
                    if (v.Length < 1) return false;
                    bits = v[0] != 0 ? 1 : 0;
                    break;
                case Protocol.ValueType.String:
                    if (v.Length < 4) return false;
                    uint n = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(v);
                    if (n > (uint)(v.Length - 4)) return false;
                    str = Encoding.UTF8.GetString(v.Slice(4, (int)n));
                    break;
                case Protocol.ValueType.Vec2:
                    if (v.Length < 8) return false;
                    bits = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(v);
                    bitsY = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(v.Slice(4));
                    break;
                case Protocol.ValueType.F32Array:
                    if (v.Length < 4) return false;
                    uint count = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(v);
                    if (count > (uint)(v.Length - 4) / 4) return false;
                    floats = new float[count];
                    for (int i = 0; i < floats.Length; i++)
                        floats[i] = System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(v.Slice(4 + 4 * i));
                    break;
                default:
                    return false;
            }
            var s = feedback[index];
            s.HasPendingValue = true;
            s.PendingValueType = type;
            s.PendingValue = bits;
            s.PendingValueY = bitsY;
            s.PendingString = str;
            s.PendingFloats = floats;
            s.PendingUnitScale = mapping.UnitScale;
            return true;
        }

        /// <summary>Validates the record first, so ignored records do not grow the feedback's slot list.</summary>
        private static bool Apply(ref EventReader r, ref Binding b, in SpaceMapping mapping)
        {
            var feedback = b.Slot.Feedback!;
            int index = b.Slot.Index;
            int len = r.Payload.Length;
            switch (r.Event)
            {
                case Protocol.EventId.Measured:
                    if (len < 8) return false;
                    feedback[index].MeasuredSize = mapping.FromQt(new Vector2(r.ReadF32(0), r.ReadF32(4)));
                    return true;
                case Protocol.EventId.SceneBounds:
                    if (len < 16) return false;
                    feedback[index].SceneBounds = mapping.FromQt(new RectangleF(r.ReadF32(0), r.ReadF32(4), r.ReadF32(8), r.ReadF32(12)));
                    return true;
                case Protocol.EventId.Hover:
                    if (len < 1) return false;
                    var hs = feedback[index];
                    bool hovered = r.Payload[0] != 0;
                    if (b.Hovered != hovered)
                    {
                        b.Hovered = hovered;
                        hs.HoverCount += hovered ? 1 : -1;
                    }
                    hs.IsHovered = hs.HoverCount > 0;
                    return true;
                case Protocol.EventId.Press:
                    if (len < 1) return false;
                    var ps = feedback[index];
                    bool pressed = r.Payload[0] != 0;
                    if (b.Pressed != pressed)
                    {
                        b.Pressed = pressed;
                        ps.PressCount += pressed ? 1 : -1;
                    }
                    ps.IsPressed = ps.PressCount > 0;
                    return true;
                case Protocol.EventId.Click:
                    if (len < 4) return false;
                    int delta = (int)Math.Min(r.ReadU32(0), int.MaxValue);
                    if (delta == 0) return true;
                    var c = feedback[index];
                    c.PendingClicks = (int)Math.Min((long)c.PendingClicks + delta, int.MaxValue);
                    return true;
                case Protocol.EventId.TapCount:
                    if (len < 4) return false;
                    feedback[index].TapCount = (int)Math.Min(r.ReadU32(0), int.MaxValue);
                    return true;
                case Protocol.EventId.LongPress:
                    if (len < 4) return false;
                    int presses = (int)Math.Min(r.ReadU32(0), int.MaxValue);
                    if (presses == 0) return true;
                    var lp = feedback[index];
                    lp.PendingLongPresses = (int)Math.Min((long)lp.PendingLongPresses + presses, int.MaxValue);
                    return true;
                case Protocol.EventId.Active:
                    if (len < 1) return false;
                    feedback[index].IsActive = r.Payload[0] != 0;
                    return true;
                case Protocol.EventId.Wheel:
                    if (len < 8) return false;
                    var wh = feedback[index]; // notches, not converted (not a length)
                    wh.PendingWheel += new Vector2(r.ReadF32(0), r.ReadF32(4));
                    return true;
                case Protocol.EventId.Drag:
                    if (len < 8) return false;
                    var dr = feedback[index];
                    dr.DragDelta = mapping.FromQt(new Vector2(r.ReadF32(0), r.ReadF32(4)));
                    unchecked { dr.DragUpdates++; }
                    return true;
                case Protocol.EventId.TouchPoints:
                    return ApplyTouchPoints(r.Payload, feedback[index], mapping);
                case Protocol.EventId.Pinch:
                    if (len < 24) return false;
                    var pi = feedback[index]; // scale: factor, rotation: degrees -> cycles, translation and pivot: pixels -> units
                    pi.PinchScale = r.ReadF32(0);
                    pi.PinchRotation = r.ReadF32(4) / 360f;
                    pi.PinchTranslation = mapping.FromQt(new Vector2(r.ReadF32(8), r.ReadF32(12)));
                    pi.PinchPivot = mapping.FromQt(new Vector2(r.ReadF32(16), r.ReadF32(20)));
                    unchecked { pi.PinchUpdates++; }
                    return true;
                case Protocol.EventId.Pointer:
                    if (len < 8) return false;
                    feedback[index].PointerPosition = mapping.FromQt(new Vector2(r.ReadF32(0), r.ReadF32(4)));
                    return true;
                case Protocol.EventId.Media:
                    if (len < 8) return false;
                    var m = feedback[index]; // seconds, not converted
                    m.MediaPosition = r.ReadF32(0);
                    m.MediaDuration = r.ReadF32(4);
                    return true;
                case Protocol.EventId.Value:
                    return ApplyValue(r.Payload, feedback, index, mapping);
                case Protocol.EventId.QmlProperty:
                    if (!QmlEventDecoder.TryDecodeProperty(r.Payload, mapping, out var qmlName, out var qmlValue)) return false;
                    feedback.SetQmlProperty(index, qmlName, qmlValue);
                    return true;
                case Protocol.EventId.QmlSignal:
                    if (!QmlEventDecoder.TryDecodeSignal(r.Payload, mapping, out var qmlSignal)) return false;
                    feedback.AddQmlSignal(index, qmlSignal);
                    return true;
                case Protocol.EventId.LinkHovered:
                    // On change only; empty = no link. Strings are allocated per change, not per frame.
                    feedback[index].HoveredLink = len == 0 ? string.Empty : Encoding.UTF8.GetString(r.Payload);
                    return true;
                case Protocol.EventId.LinkClicked:
                    if (len == 0) return false;
                    var lc = feedback[index];
                    var pending = lc.PendingLinkClicks ??= new List<string>();
                    if (pending.Count < ElementFeedback.MaxPendingLinkClicks)
                        pending.Add(Encoding.UTF8.GetString(r.Payload));
                    return true;
                case Protocol.EventId.Key:
                    // A key without a vvvv value is not reported; the record is still valid.
                    if (len < 12) return false;
                    var key = InputMapping.FromQtKey(r.ReadI32(0), r.ReadI32(4));
                    if (key == Keys.None) return true;
                    uint keyFlags = r.ReadU32(8);
                    feedback.AddKey(index, new KeyRecord(key, (keyFlags & Protocol.KeyRecordFlags.Release) != 0, (keyFlags & Protocol.KeyRecordFlags.AutoRepeat) != 0));
                    return true;
                case Protocol.EventId.Focus:
                    if (len < 1) return false;
                    var fs = feedback[index];
                    bool focused = r.Payload[0] != 0;
                    if (b.Focused != focused)
                    {
                        b.Focused = focused;
                        fs.FocusCount += focused ? 1 : -1;
                    }
                    fs.IsFocused = fs.FocusCount > 0;
                    return true;
                case Protocol.EventId.Dialog:
                    if (len < 8) return false;
                    feedback.AddDialogRecord(index, new DialogRecord((DialogButton)r.ReadU32(0), (DialogResult)r.ReadU32(4)));
                    return true;
                case Protocol.EventId.DialogSelection:
                    // u16 value type, u16 0, value; allocates per pick only.
                    if (len < 4 || !QmlEventDecoder.TryReadValue(r.Payload.Slice(4), (ushort)(r.ReadU32(0) & 0xFFFF), mapping, out var selection, out _))
                        return false;
                    feedback.SetDialogSelection(index, selection);
                    return true;
                case Protocol.EventId.ViewSlot:
                    if (len < 8) return false;
                    feedback.AddSlotRecord(index, r.ReadI32(0), r.ReadI32(4));
                    return true;
                case Protocol.EventId.ViewSlotColumn:
                    if (len < 8) return false;
                    feedback.AddSlotColumnRecord(index, r.ReadI32(0), r.ReadI32(4));
                    return true;
                case Protocol.EventId.ViewCurrentColumn:
                    if (len < 4) return false;
                    feedback.SetCurrentColumn(index, r.ReadI32(0));
                    return true;
                case Protocol.EventId.ViewSelection:
                {
                    // Only on a user change: the array is allocated per change, not per frame.
                    if (len % 4 != 0) return false;
                    var rows = len == 0 ? Array.Empty<int>() : new int[len / 4];
                    for (int i = 0; i < rows.Length; i++)
                        rows[i] = r.ReadI32(4 * i);
                    feedback.SetSelection(index, rows);
                    return true;
                }
                case Protocol.EventId.ViewExpanded:
                {
                    // Only on a user change: the array is allocated per change, not per frame.
                    if (len % 4 != 0) return false;
                    var items = len == 0 ? Array.Empty<int>() : new int[len / 4];
                    for (int i = 0; i < items.Length; i++)
                        items[i] = r.ReadI32(4 * i);
                    feedback.SetExpanded(index, items);
                    return true;
                }
                case Protocol.EventId.ViewActivated:
                    if (len < 4) return false;
                    feedback.SetActivated(index, r.ReadI32(0));
                    return true;
                case Protocol.EventId.LeftAction or Protocol.EventId.RightAction:
                    if (len < 4) return false;
                    int swipes = (int)Math.Min(r.ReadU32(0), int.MaxValue);
                    if (swipes > 0)
                        feedback.AddSwipeActions(index, r.Event == Protocol.EventId.LeftAction, swipes);
                    return true;
                case Protocol.EventId.Error:
                    // Sent only on change (allocation is fine); empty = cleared.
                    feedback[index].Error = len == 0 ? null : Encoding.UTF8.GetString(r.Payload);
                    return true;
                default:
                    return false;
            }
        }
    }
}
