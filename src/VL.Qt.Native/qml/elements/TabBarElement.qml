// TabBar element (type_navigation.cpp). Its children are the tabs (any element, TabButton is the one meant for it): QtNative
// puts them in with vlqtInsert / vlqtMove / vlqtTake, never through the item tree. vlqtIndex is the index as last set by SET VALUE
// or chosen by the user; Qt moves currentIndex itself when tabs come and go (also a frame later), so vlqtApply puts it back (clamped to the tabs).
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
  // After a tab came, went or moved, Qt lets the index follow its current tab when the item tree is polished (the next frame):
  // until then every change is ours, and the index is put back (vlqtApply) once it is through.
  property bool vlqtSettling: false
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
    vlqtSettling = true
    ++vlqtBusy
    insertItem(index, item)
    --vlqtBusy
    vlqtApply()
  }
  function vlqtMove(from, to) {
    vlqtHold()
    vlqtSettling = true
    ++vlqtBusy
    moveItem(from, to)
    --vlqtBusy
    vlqtApply()
  }
  function vlqtTake(index) {
    vlqtHold()
    vlqtSettling = true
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
    if (vlqtBusy > 0 || vlqtHeld || vlqtSettling)
      return
    vlqtIndex = currentIndex
    vlqtUserValue = currentIndex
    ++vlqtUserCount
  }

  Connections {
    target: control.Window.window
    function onAfterSynchronizing() {
      if (!control.vlqtSettling)
        return
      control.vlqtApply()
      control.vlqtSettling = false
    }
  }
}
