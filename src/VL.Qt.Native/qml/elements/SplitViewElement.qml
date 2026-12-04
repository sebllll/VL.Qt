// SplitView element (type_layout_containers.cpp). Its children are the panes, each wrapped by QtNative in a pane slot made here (vlqtMakeSlot)
// that vlqtInsert / vlqtMove / vlqtTake put in and out (Container API). vlqtSetPreferred sets the preferred size of a slot along the
// orientation (<= 0 = the frame of the pane's child) and resets the other axis. A user change is a handle drag (resizing): the size of every pane along the
// orientation is reported (vlqtUserValue, an array) once per frame while it runs and when it ends. SET SIZES never reports. Value input:
// vlqtUserCount / vlqtUserValue (see "Value inputs" in type_controls.cpp). Style VLQt (style/VLQt/SplitView.qml).
import QtQuick
import QtQuick.Controls
SplitView {
  id: control
  property int vlqtUserCount: 0
  property var vlqtUserValue: []

  function vlqtMakeSlot() {
    return Qt.createQmlObject('import QtQuick; Item {}', control)
  }
  function vlqtInsert(index, slot) { insertItem(index, slot) }
  function vlqtMove(from, to) { moveItem(from, to) }
  function vlqtTake(index) { takeItem(index) }
  function vlqtSetPreferred(slot, size) {
    // undefined resets the attached property: Qt takes an assigned -1 as a size and makes the pane 0 wide instead of the frame of its child.
    const horizontal = orientation === Qt.Horizontal
    const preferred = size > 0 ? size : undefined
    slot.SplitView.preferredWidth = horizontal ? preferred : undefined
    slot.SplitView.preferredHeight = horizontal ? undefined : preferred
  }
  function vlqtReport() {
    const sizes = []
    for (let i = 0; i < count; ++i) {
      const pane = itemAt(i)
      sizes.push(orientation === Qt.Horizontal ? pane.width : pane.height)
    }
    vlqtUserValue = sizes
    ++vlqtUserCount
  }

  onResizingChanged: {
    if (!resizing)
      vlqtReport()
  }

  FrameAnimation {
    running: control.resizing
    onTriggered: control.vlqtReport()
  }
}
