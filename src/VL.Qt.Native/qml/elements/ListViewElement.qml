// ListView element (elements/type_views.cpp). The model (vlqtSlots, a C++ row model without roles) is set by QtNative on first
// use. Each delegate is a slot: it takes a slot number from vlqtSlots when Qt makes it and reports the row it shows when Qt
// reuses it, pools it or moves its row; the holder carries the content QtNative puts into the slot and is shown only while the
// content was built for the row shown (vlqtBuiltRow, SLOT_ROWS). QtNative sets the height of each slot (vlqtHeight: Row Height,
// or the bottom of the content).
import QtQuick
ListView {
  id: control
  clip: true
  reuseItems: true
  boundsBehavior: Flickable.StopAtBounds
  property QtObject vlqtSlots: null

  delegate: Item {
    id: slot
    required property int index
    property int vlqtSlot: -1
    property int vlqtBuiltRow: -1
    property real vlqtHeight: 40
    readonly property Item vlqtHolder: holder
    width: ListView.view ? ListView.view.width : 0
    height: vlqtHeight

    Item {
      id: holder
      visible: slot.vlqtBuiltRow === slot.index
    }

    Component.onCompleted: vlqtSlot = control.vlqtSlots ? control.vlqtSlots.slotCreated(slot, index) : -1
    Component.onDestruction: if (control.vlqtSlots) control.vlqtSlots.slotDestroyed(vlqtSlot)
    onIndexChanged: if (vlqtSlot >= 0 && control.vlqtSlots) control.vlqtSlots.slotRow(vlqtSlot, index)
    ListView.onPooled: if (control.vlqtSlots) control.vlqtSlots.slotRow(vlqtSlot, -1)
    ListView.onReused: if (control.vlqtSlots) control.vlqtSlots.slotRow(vlqtSlot, index)
  }
}
