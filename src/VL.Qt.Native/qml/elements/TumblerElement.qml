// Tumbler element (type_controls.cpp). Value input: vlqtUserCount / vlqtUserValue are the generic user-value channel (see
// "Value inputs" in type_controls.cpp). A user move is a change of currentIndex while the wheel moves (drag, flick), or a
// step of the keys (Up, Down; the Tumbler needs the focus, Tab: the wheel view takes the press itself) or of the mouse wheel,
// which Qt's Tumbler does not handle itself and which are done here.
// SET VALUE (currentIndex) and SET ITEMS (model, which makes Qt reset the index) change currentIndex too, outside `moving`,
// so they never count. wrap and visibleItemCount are set here, not left to Qt: Qt's wrap default depends on the item count
// and its default is 3 rows. Style VLQt (style/VLQt/Tumbler.qml).
import QtQuick
import QtQuick.Controls
Tumbler {
  id: control
  wrap: true
  visibleItemCount: 5
  focusPolicy: Qt.StrongFocus
  property int vlqtUserCount: 0
  property int vlqtUserValue: 0
  // Wheel delta not yet turned into steps (one step per 120, a notch).
  property real vlqtWheel: 0

  function vlqtReport(index) {
    vlqtUserValue = index
    ++vlqtUserCount
  }

  // One row up (-1) or down (1); the wrap setting decides at the ends.
  function vlqtStep(delta) {
    if (count < 1)
      return
    const next = wrap ? (currentIndex + delta + count) % count : Math.max(0, Math.min(count - 1, currentIndex + delta))
    if (next === currentIndex)
      return
    currentIndex = next
    vlqtReport(next)
  }

  onCurrentIndexChanged: { if (moving) vlqtReport(currentIndex) }
  Keys.onUpPressed: vlqtStep(-1)
  Keys.onDownPressed: vlqtStep(1)

  WheelHandler {
    acceptedDevices: PointerDevice.Mouse | PointerDevice.TouchPad
    onWheel: function(event) {
      control.vlqtWheel += event.angleDelta.y
      while (Math.abs(control.vlqtWheel) >= 120) {
        control.vlqtStep(control.vlqtWheel > 0 ? -1 : 1)
        control.vlqtWheel -= control.vlqtWheel > 0 ? 120 : -120
      }
    }
  }
}
