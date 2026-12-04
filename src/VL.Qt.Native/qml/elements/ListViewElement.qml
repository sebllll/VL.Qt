// ListView element (elements/type_views.cpp). The model (vlqtSlots, a C++ row model without roles) is set by QtNative on first
// use. Each delegate is a slot (ItemViewSlot.qml); QtNative sets the height of each slot (vlqtHeight: Row Height, or the bottom of
// the content). Current row and selection are QtNative's: a tap on a slot and the keys of the focused view go to vlqtSlots.tapped /
// keyPressed; ListView's own key navigation is off. vlqtUserCount and vlqtUserValue carry a user change of the current row to the
// poll (EVENT_VALUE, set by QtNative).
import QtQuick
ListView {
  id: control
  clip: true
  reuseItems: true
  keyNavigationEnabled: false
  boundsBehavior: Flickable.StopAtBounds
  property QtObject vlqtSlots: null
  property int vlqtUserCount: 0
  property int vlqtUserValue: -1

  Keys.onPressed: (event) => { if (control.vlqtSlots && control.vlqtSlots.keyPressed(event.key, event.modifiers)) event.accepted = true }

  delegate: ItemViewSlot {
    property real vlqtHeight: 40
    vlqtView: control
    width: ListView.view ? ListView.view.width : 0
    height: vlqtHeight
    ListView.onPooled: vlqtPooled()
    ListView.onReused: vlqtReused()
  }
}
