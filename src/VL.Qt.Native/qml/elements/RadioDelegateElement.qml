// RadioDelegate element (type_controls.cpp "Delegates"). Not autoExclusive and not checkable by the user: a click only counts in
// vlqtClicks (EVENT_CLICK, Elements::takeClicks); C# decides the group and sets `checked` (SET VALUE). Qt makes a delegate checkable
// when `checked` is set on it, so onCheckableChanged takes that back (as in RadioButtonElement.qml).
import QtQuick
import QtQuick.Controls
RadioDelegate {
  autoExclusive: false
  checkable: false
  onCheckableChanged: if (checkable) checkable = false
  property int vlqtClicks: 0
  onClicked: ++vlqtClicks
}
