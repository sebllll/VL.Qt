// SwitchDelegate element (type_controls.cpp "Delegates"), one of the two toggle delegates; CheckDelegateElement.qml is the same but for
// the type. toggled = user only (click, Space); SET VALUE (checked) never fires it. A drag that flips the switch also sends toggled.
import QtQuick
import QtQuick.Controls
SwitchDelegate {
  property int vlqtUserCount: 0
  property bool vlqtUserValue: false
  onToggled: { vlqtUserValue = checked; ++vlqtUserCount }
}
