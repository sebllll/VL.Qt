// Dial element (type_controls.cpp). Value input like Slider: vlqtUserCount / vlqtUserValue are the generic user-value
// channel (see "Value inputs" in type_controls.cpp). moved = user only (press/drag, arrow keys, wheel), SET VALUE and the
// bounds never fire it. snapMode SnapAlways: with STEP > 0 a drag lands on from + k * step like keys and wheel; STEP 0
// stays continuous. Wheel on: Qt's Dial moves the knob on the wheel but never emits moved for it, so a WheelHandler (not
// blocking, the Dial still handles the wheel) compares the value after the Dial has handled the event and reports a change
// like a key. Style VLQt (style/VLQt/Dial.qml).
import QtQuick
import QtQuick.Controls
Dial {
  wheelEnabled: true
  snapMode: Dial.SnapAlways
  property int vlqtUserCount: 0
  property real vlqtUserValue: 0
  onMoved: { vlqtUserValue = value; ++vlqtUserCount }

  property real vlqtWheelFrom: 0
  property bool vlqtWheelPending: false
  function vlqtWheelDone() {
    vlqtWheelPending = false
    if (value !== vlqtWheelFrom) moved()
  }
  WheelHandler {
    blocking: false
    onWheel: {
      if (!parent.vlqtWheelPending) {
        parent.vlqtWheelPending = true
        parent.vlqtWheelFrom = parent.value
        Qt.callLater(parent.vlqtWheelDone)
      }
    }
  }
}
