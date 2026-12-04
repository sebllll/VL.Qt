// StackView element (type_navigation.cpp). Its children are the pages, each wrapped by QtNative in a plain page slot that is
// parked hidden under the view until it is on the stack. No events. vlqtSync gets all slots in order and the top (slot index,
// -1 = empty): rebuild puts exactly the slots 0..top on the stack without a transition (a child came, went or moved);
// otherwise a higher top pushes the slots above the current one in one push and a lower top pops to it (one transition each).
// A top that comes while a transition runs waits for its end, only the last one is kept: a push or pop on pages still sliding
// starts their next transition from the wrong place and lets the old one finish on them (pages jump, the top one hides).
import QtQuick
import QtQuick.Controls
StackView {
  id: control
  // The index as last set by SET VALUE (depth - 1 once the stack has caught up).
  property int vlqtIndex: 0
  // The slots and top of the last vlqtSync that came while busy, null if none waits. QtNative rebuilds for a change of the
  // slots up to the higher of depth - 1 and the top, so the slots kept here stay valid for that range.
  property var vlqtPending: null

  // A page slot: a plain item owned by this view.
  function vlqtMakeSlot() {
    return Qt.createQmlObject('import QtQuick; Item {}', control)
  }

  function vlqtSync(slots, top, rebuild) {
    if (rebuild) {
      vlqtPending = null
      clear(StackView.Immediate)
      if (top >= 0)
        push(slots.slice(0, top + 1), StackView.Immediate)
      return
    }
    if (busy) {
      vlqtPending = { slots: slots, top: top }
      return
    }
    vlqtGo(slots, top)
  }

  function vlqtGo(slots, top) {
    const current = depth - 1
    if (top === current)
      return
    if (top < 0)
      clear(StackView.Immediate)
    else if (top > current)
      push(slots.slice(current + 1, top + 1))
    else
      pop(slots[top])
  }

  // After the signal: the view finishes its bookkeeping of the ended transition first.
  onBusyChanged: if (!busy && vlqtPending)
    Qt.callLater(vlqtFlush)

  function vlqtFlush() {
    if (busy || !vlqtPending)
      return
    const p = vlqtPending
    vlqtPending = null
    vlqtGo(p.slots, p.top)
  }
}
