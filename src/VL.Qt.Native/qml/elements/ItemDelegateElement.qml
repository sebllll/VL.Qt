// ItemDelegate element (type_controls.cpp "Delegates"). Base style VLQt (style/VLQt/ItemDelegate.qml). Clicks are Qt's clicked signal
// (release over the delegate; disabled = none), counted in vlqtClicks and sent as EVENT_CLICK by the poll (Elements::takeClicks).
import QtQuick
import QtQuick.Controls
ItemDelegate {
  property int vlqtClicks: 0
  onClicked: ++vlqtClicks
}
