// CheckDelegate element (type_controls.cpp "Delegates"), one of the two toggle delegates; SwitchDelegateElement.qml is the same but for
// the type. toggled = user only (click, Space); SET VALUE (checked) never fires it. Tristate is not exposed.
import QtQuick
import QtQuick.Controls
CheckDelegate {
  property int vlqtUserCount: 0
  property bool vlqtUserValue: false
  onToggled: { vlqtUserValue = checked; ++vlqtUserCount }
}
