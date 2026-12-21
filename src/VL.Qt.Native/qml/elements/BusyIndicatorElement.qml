// BusyIndicator element (type_controls.cpp). Display only. SET RUNNING goes straight to Qt's `running`; Qt's default is
// off, so the element switches it on (the protocol default is on). Style VLQt (style/VLQt/BusyIndicator.qml).
import QtQuick
import QtQuick.Controls
BusyIndicator {
  running: true
}
