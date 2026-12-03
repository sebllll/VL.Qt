// RoundButton element (type_controls.cpp). Same clicks as ButtonElement.qml: clicked counted in vlqtClicks, sent as
// EVENT_CLICK by the poll (Elements::takeClicks). Style VLQt (style/VLQt/RoundButton.qml): the frame is round.
import QtQuick
import QtQuick.Controls
RoundButton {
  property int vlqtClicks: 0
  onClicked: ++vlqtClicks
}
