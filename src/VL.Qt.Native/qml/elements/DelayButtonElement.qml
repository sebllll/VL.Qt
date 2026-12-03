// DelayButton element (type_controls.cpp). Not checkable by the user: it activates once per hold (activated ->
// vlqtClicks, sent as EVENT_CLICK by Elements::takeClicks). Qt latches an activated button: at the release it sets
// `checked` and keeps progress at 1 until the next press. This element does not latch: onCheckedChanged takes the
// check back (Qt then jumps progress to 0) and runs progress back from where it was to 0 in 30 % of `delay`, like
// Qt's own run back after an early release (style/VLQt/DelayButton.qml has that transition).
// progress is reported through the generic user-value channel (vlqtUserCount / vlqtUserValue, "Value inputs" in
// type_controls.cpp): EVENT_VALUE f32 0..1, several changes between two polls give the last one.
import QtQuick
import QtQuick.Controls
DelayButton {
  id: control
  checkable: false
  property int vlqtClicks: 0
  property int vlqtUserCount: 0
  property real vlqtUserValue: 0
  onActivated: ++vlqtClicks
  onProgressChanged: { vlqtUserValue = progress; ++vlqtUserCount }
  onCheckedChanged: {
    if (!checked)
      return
    const p = progress
    checked = false
    progress = p
    runBack.duration = delay * 0.3 * p
    runBack.restart()
  }
  onPressedChanged: if (pressed) runBack.stop()
  NumberAnimation {
    id: runBack
    target: control
    property: "progress"
    to: 0
  }
}
