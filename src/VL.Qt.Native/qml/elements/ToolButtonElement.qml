// ToolButton element (type_controls.cpp). Same clicks as ButtonElement.qml: clicked counted in vlqtClicks, sent as
// EVENT_CLICK by the poll (Elements::takeClicks). Style VLQt (style/VLQt/ToolButton.qml): flat, the frame shows on hover and press.
import QtQuick
import QtQuick.Controls
ToolButton {
  property int vlqtClicks: 0
  onClicked: ++vlqtClicks
}
