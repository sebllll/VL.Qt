// RangeSlider element (type_controls.cpp). Value input: vlqtUserCount / vlqtUserValue are the generic user-value channel
// (see "Value inputs" in type_controls.cpp); the value is the pair (first, second), sent as EVENT_VALUE vec2 after a
// `moved` of either handle. SET VALUE (setValues) and the bounds never fire it. snapMode SnapAlways like Slider.
// Style VLQt (style/VLQt/RangeSlider.qml).
import QtQuick
import QtQuick.Controls
RangeSlider {
  snapMode: RangeSlider.SnapAlways
  property int vlqtUserCount: 0
  property vector2d vlqtUserValue: Qt.vector2d(0, 1)
  first.onMoved: { vlqtUserValue = Qt.vector2d(first.value, second.value); ++vlqtUserCount }
  second.onMoved: { vlqtUserValue = Qt.vector2d(first.value, second.value); ++vlqtUserCount }
}
