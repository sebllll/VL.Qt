// ListView element (elements/type_views.cpp). The model (vlqtSlots, a C++ row model without roles) is set by QtNative on first
// use. Each delegate is a slot: it takes a slot number from vlqtSlots when Qt makes it and reports the row it shows when Qt
// reuses it, pools it or moves its row; the holder carries the content QtNative puts into the slot and is shown only while the
// content was built for the row shown (vlqtBuiltRow, SLOT_ROWS). QtNative sets the height of each slot (vlqtHeight: Row Height,
// or the bottom of the content). Current row and selection are QtNative's (elements/type_views.cpp): a tap on a slot and the
// keys of the focused view go to vlqtSlots.tapped / keyPressed; ListView's own key navigation is off. vlqtUserCount and
// vlqtUserValue carry a user change of the current row to the poll (EVENT_VALUE, set by QtNative).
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

    // A tap on the row: press and release within the drag distance. Above the content, so the press reaches the handler before a
    // widget in the row takes it (a handler of the delegate itself would come after the widget and never see it). PointHandler
    // only watches (passive grab, the press stays unaccepted): the widget still gets its click (a TapHandler here takes it), and a
    // drag that scrolls the view moves the point past the distance.
    Item {
      anchors.fill: parent
      z: 1
      PointHandler {
        id: tap
        property bool vlqtDown: false
        property bool vlqtMoved: false
        property point vlqtStart
        property int vlqtModifiers: 0
        onActiveChanged: {
          if (active) {
            vlqtDown = true
            vlqtMoved = false
            vlqtStart = point.scenePosition
            vlqtModifiers = point.modifiers
          } else if (vlqtDown) {
            vlqtDown = false
            if (!vlqtMoved && control.vlqtSlots)
              control.vlqtSlots.tapped(slot.index, vlqtModifiers)
          }
        }
        onPointChanged: if (vlqtDown && Math.hypot(point.scenePosition.x - vlqtStart.x, point.scenePosition.y - vlqtStart.y)
                            >= Qt.styleHints.startDragDistance) vlqtMoved = true
        onCanceled: vlqtDown = false
      }
    }

    Component.onCompleted: vlqtSlot = control.vlqtSlots ? control.vlqtSlots.slotCreated(slot, index) : -1
    Component.onDestruction: if (control.vlqtSlots) control.vlqtSlots.slotDestroyed(vlqtSlot)
    onIndexChanged: if (vlqtSlot >= 0 && control.vlqtSlots) control.vlqtSlots.slotRow(vlqtSlot, index)
    ListView.onPooled: if (control.vlqtSlots) control.vlqtSlots.slotRow(vlqtSlot, -1)
    ListView.onReused: if (control.vlqtSlots) control.vlqtSlots.slotRow(vlqtSlot, index)
  }
}
