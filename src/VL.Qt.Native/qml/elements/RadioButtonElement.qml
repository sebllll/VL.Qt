// RadioButton element (type_controls.cpp). Not autoExclusive and not checkable by the user: a click only counts in
// vlqtClicks (EVENT_CLICK, Elements::takeClicks); C# decides the group and sets `checked` (SET VALUE). Qt makes a
// button checkable when `checked` is set on it, so onCheckableChanged takes that back.
import QtQuick
import QtQuick.Controls
RadioButton {
  autoExclusive: false
  checkable: false
  onCheckableChanged: if (checkable) checkable = false
  property int vlqtClicks: 0
  onClicked: ++vlqtClicks
}
