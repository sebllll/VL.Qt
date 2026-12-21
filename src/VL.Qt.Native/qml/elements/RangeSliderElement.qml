// RangeSlider element (type_controls.cpp). Value input: vlqtUserCount / vlqtUserValue are the generic user-value channel
// (see "Value inputs" in type_controls.cpp); the value is the pair (first, second), sent as EVENT_VALUE vec2 after a
// `moved` of either handle. SET VALUE (setValues) and the bounds never fire it. snapMode SnapAlways like Slider.
// Dragging the part between the two handles moves the whole range (QML glue below): the distance stays, the range
// stops at the bounds, and the step snaps the shift. Qt's `moved` does not fire for it, so it sends the event itself.
// Style VLQt (style/VLQt/RangeSlider.qml).
import QtQuick
import QtQuick.Controls
RangeSlider {
  snapMode: RangeSlider.SnapAlways
  property int vlqtUserCount: 0
  property vector2d vlqtUserValue: Qt.vector2d(0, 1)
  first.onMoved: { vlqtUserValue = Qt.vector2d(first.value, second.value); ++vlqtUserCount }
  second.onMoved: { vlqtUserValue = Qt.vector2d(first.value, second.value); ++vlqtUserCount }

  MouseArea {
    id: rangeDrag
    property real startFirst: 0
    property real startSecond: 0
    property real startPos: 0
    readonly property var firstHandle: parent.first.handle
    readonly property var secondHandle: parent.second.handle
    readonly property bool horizontal: parent.horizontal
    // The vertical slider has its low handle at the bottom: the gap runs from the upper handle to the lower one.
    x: horizontal ? firstHandle.x + firstHandle.width : parent.leftPadding
    y: horizontal ? parent.topPadding : secondHandle.y + secondHandle.height
    width: horizontal ? Math.max(0, secondHandle.x - x) : parent.availableWidth
    height: horizontal ? parent.availableHeight : Math.max(0, firstHandle.y - y)
    preventStealing: true

    function position(mouse) { return horizontal ? mouse.x + x : mouse.y + y }

    onPressed: (mouse) => {
      startFirst = parent.first.value
      startSecond = parent.second.value
      startPos = position(mouse)
    }
    onPositionChanged: (mouse) => {
      if (!pressed)
        return
      const ctl = parent
      const travel = horizontal ? ctl.availableWidth - firstHandle.width : ctl.availableHeight - firstHandle.height
      const span = ctl.to - ctl.from
      if (travel <= 0 || span <= 0)
        return
      // Pixels to values; the vertical slider has its low value at the bottom.
      let delta = (position(mouse) - startPos) / travel * span * (horizontal ? 1 : -1)
      if (ctl.stepSize > 0)
        delta = Math.round(delta / ctl.stepSize) * ctl.stepSize
      delta = Math.max(ctl.from - startFirst, Math.min(ctl.to - startSecond, delta))
      const a = startFirst + delta
      const b = startSecond + delta
      if (a === ctl.first.value && b === ctl.second.value)
        return
      ctl.setValues(a, b)
      vlqtUserValue = Qt.vector2d(ctl.first.value, ctl.second.value)
      ++vlqtUserCount
    }
  }
}
