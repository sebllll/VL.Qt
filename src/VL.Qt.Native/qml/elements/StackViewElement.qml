// StackView element (type_navigation.cpp). Its children are the pages, each wrapped by QtNative in a plain page slot that is
// parked hidden under the view until it is on the stack. No events. vlqtSync gets all slots in order and the top (slot index,
// -1 = empty): rebuild puts exactly the slots 0..top on the stack without a transition (a child came, went or moved);
// otherwise a higher top pushes the slots above the current one in one push and a lower top pops to it (one transition each).
import QtQuick
import QtQuick.Controls
StackView {
  id: control
  // The index as last set by SET VALUE (depth - 1 once the stack has caught up).
  property int vlqtIndex: 0

  // A page slot: a plain item owned by this view.
  function vlqtMakeSlot() {
    return Qt.createQmlObject('import QtQuick; Item {}', control)
  }

  function vlqtSync(slots, top, rebuild) {
    if (rebuild) {
      clear(StackView.Immediate)
      if (top >= 0)
        push(slots.slice(0, top + 1), StackView.Immediate)
      return
    }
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
}
