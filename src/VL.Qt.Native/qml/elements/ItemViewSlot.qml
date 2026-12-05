// The delegate of the item views (ListViewElement.qml, GridViewElement.qml; elements/type_views.cpp). It takes a slot number from
// the view's vlqtSlots when Qt makes it and reports the row it shows when Qt reuses it, pools it or moves its row; the holder carries
// the content QtNative puts into the slot and is shown only while the content was built for the row shown (vlqtBuiltRow,
// SLOT_ROWS). The view sets vlqtView, the size, and calls vlqtPooled / vlqtReused from its attached pooled / reused signals. A tap
// on the slot goes to vlqtSlots.tapped. In a table (TableViewElement.qml) a slot is a cell, and its index the cell index.
import QtQuick
Item {
  id: slot
  required property int index
  property Item vlqtView: null
  property int vlqtSlot: -1
  property int vlqtBuiltRow: -1
  readonly property Item vlqtHolder: holder
  readonly property QtObject vlqtSlots: vlqtView ? vlqtView.vlqtSlots : null

  function vlqtPooled() {
    if (!vlqtSlots) return
    vlqtSlots.slotRow(vlqtSlot, -1)
  }
  function vlqtReused() {
    if (!vlqtSlots) return
    vlqtSlots.slotRow(vlqtSlot, index)
  }

  Item {
    id: holder
    visible: slot.vlqtBuiltRow === slot.index
  }

  // A tap on the slot: press and release within the drag distance. Above the content, so the press reaches the handler before a
  // widget in the slot takes it (a handler of the delegate itself would come after the widget and never see it). PointHandler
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
          if (!vlqtMoved && slot.vlqtSlots)
            slot.vlqtSlots.tapped(slot.index, vlqtModifiers)
        }
      }
      onPointChanged: if (vlqtDown && Math.hypot(point.scenePosition.x - vlqtStart.x, point.scenePosition.y - vlqtStart.y)
                          >= Qt.styleHints.startDragDistance) vlqtMoved = true
      onCanceled: vlqtDown = false
    }
  }

  Component.onCompleted: vlqtSlot = vlqtSlots ? vlqtSlots.slotCreated(slot, index) : -1
  Component.onDestruction: if (vlqtSlots) vlqtSlots.slotDestroyed(vlqtSlot)
  onIndexChanged: if (vlqtSlot >= 0 && vlqtSlots) vlqtSlots.slotRow(vlqtSlot, index)
}
