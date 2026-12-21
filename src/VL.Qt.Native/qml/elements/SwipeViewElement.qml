// SwipeView element (type_navigation.cpp). Its children are the pages, each wrapped by QtNative in a plain page slot that this
// file inserts with vlqtInsert / vlqtMove / vlqtTake. vlqtIndex and vlqtApply as in TabBarElement.qml. A user change is a
// swipe that ends on another page than vlqtIndex: currentIndex follows the finger while the view moves, so the handler only notes
// that the index changed outside vlqtBusy (vlqtPending) and the report is made when the view comes to rest. SET VALUE and
// attach / detach run inside vlqtBusy. Value input: vlqtUserCount / vlqtUserValue (see "Value inputs" in type_controls.cpp).
// Style VLQt (style/VLQt/SwipeView.qml).
import QtQuick
import QtQuick.Controls
SwipeView {
  id: control
  property int vlqtIndex: 0
  property int vlqtBusy: 0
  // Qt may move currentIndex a moment after an insert, move, take or SET (when a tab changes size, ...): until the next turn of the
  // event loop every change is ours.
  property bool vlqtHeld: false
  property bool vlqtPending: false
  property int vlqtUserCount: 0
  property int vlqtUserValue: 0

  // A page slot: a plain item owned by this view (made here, a slot made in C++ is not taken by insertItem).
  function vlqtMakeSlot() {
    return Qt.createQmlObject('import QtQuick; Item {}', control)
  }
  function vlqtRelease() { vlqtHeld = false }
  function vlqtHold() {
    vlqtHeld = true
    Qt.callLater(vlqtRelease)
  }
  function vlqtApply() {
    ++vlqtBusy
    if (count > 0) {
      const i = Math.max(0, Math.min(vlqtIndex, count - 1))
      if (currentIndex !== i)
        setCurrentIndex(i)
    }
    --vlqtBusy
    vlqtPending = false
  }
  function vlqtInsert(index, item) {
    vlqtHold()
    ++vlqtBusy
    insertItem(index, item)
    --vlqtBusy
    vlqtApply()
  }
  function vlqtMove(from, to) {
    vlqtHold()
    ++vlqtBusy
    moveItem(from, to)
    --vlqtBusy
    vlqtApply()
  }
  function vlqtTake(index) {
    vlqtHold()
    ++vlqtBusy
    takeItem(index)
    --vlqtBusy
    vlqtApply()
  }
  function vlqtSetIndex(index) {
    vlqtHold()
    vlqtIndex = index
    vlqtApply()
  }
  // The view is at rest: a swipe that ended on another page is a user change.
  function vlqtSettle() {
    if (!vlqtPending || contentItem.moving || contentItem.dragging)
      return
    vlqtPending = false
    if (currentIndex === vlqtIndex)
      return
    vlqtIndex = currentIndex
    vlqtUserValue = currentIndex
    ++vlqtUserCount
  }

  onCurrentIndexChanged: {
    if (vlqtBusy === 0 && !vlqtHeld)
      vlqtPending = true
  }

  Connections {
    target: control.contentItem
    function onMovingChanged() { control.vlqtSettle() }
    function onDraggingChanged() { control.vlqtSettle() }
  }
}
