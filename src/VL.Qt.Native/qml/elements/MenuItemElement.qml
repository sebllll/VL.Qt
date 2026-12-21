// MenuItem element (type_menu.cpp), an item of a Menu. Qt's triggered signal (click, Enter, Space; a disabled item gives none) is counted in
// vlqtClicks and sent as EVENT_CLICK by the poll (Elements::takeClicks); a trigger of a checkable item also toggles `checked`, and toggled
// is the user change of it: vlqtUserValue / vlqtUserCount are the generic user-value channel (see "Value inputs" in type_controls.cpp), so
// SET VALUE (checked) never echoes. Style VLQt (style/VLQt/MenuItem.qml).
import QtQuick
import QtQuick.Controls
MenuItem {
  property int vlqtClicks: 0
  property int vlqtUserCount: 0
  property bool vlqtUserValue: false
  onTriggered: ++vlqtClicks
  onToggled: { vlqtUserValue = checked; ++vlqtUserCount }
}
