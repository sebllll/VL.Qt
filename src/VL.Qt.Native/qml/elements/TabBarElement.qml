// TabBar element (type_navigation.cpp). Its children are the tabs (any element, TabButton is the one meant for it): QtNative
// puts them in with vlqtInsert / vlqtMove / vlqtTake, never through the item tree. vlqtIndex is the index as last set by SET VALUE
// or chosen by the user; Qt moves currentIndex itself when tabs come and go, so vlqtApply puts it back (clamped to the tabs).
// Value input: vlqtUserCount / vlqtUserValue are the generic user-value channel (see "Value inputs" in type_controls.cpp). A user
// change is a currentIndexChanged outside vlqtBusy (click, keys); SET VALUE, insert, move and take run inside it, so they never
// report. Style VLQt (style/VLQt/TabBar.qml).
import QtQuick
import QtQuick.Controls
TabBar {
  id: control
  property int vlqtIndex: 0
  property int vlqtBusy: 0
  // Qt may move currentIndex a moment after an insert, move, take or SET (when a tab changes size, ...): until the next turn of the
  // event loop every change is ours.
  property bool vlqtHeld: false
  property int vlqtUserCount: 0
  property int vlqtUserValue: 0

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

  onCurrentIndexChanged: {
    if (vlqtBusy > 0 || vlqtHeld)
      return
    vlqtIndex = currentIndex
    vlqtUserValue = currentIndex
    ++vlqtUserCount
  }
}
