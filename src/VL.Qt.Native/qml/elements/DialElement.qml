// Dial element (type_controls.cpp). Value input like Slider: vlqtUserCount / vlqtUserValue are the generic user-value
// channel (see "Value inputs" in type_controls.cpp). moved = user only (press/drag, arrow keys, wheel), SET VALUE and the
// bounds never fire it. snapMode SnapAlways: with STEP > 0 a drag lands on from + k * step like keys and wheel; STEP 0
// stays continuous. Wheel on. Style VLQt (style/VLQt/Dial.qml).
import QtQuick
import QtQuick.Controls
Dial {
  wheelEnabled: true
  snapMode: Dial.SnapAlways
  property int vlqtUserCount: 0
  property real vlqtUserValue: 0
  onMoved: { vlqtUserValue = value; ++vlqtUserCount }
}
