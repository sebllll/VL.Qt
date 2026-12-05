// GridView element (elements/type_views.cpp). Like ListViewElement.qml: the model is vlqtSlots, each delegate a slot
// (ItemViewSlot.qml), current cell and selection QtNative's (a tap on a slot and the keys of the focused view go to vlqtSlots.tapped /
// keyPressed; GridView's own key navigation is off). The cells are as large as CELL_SIZE (cellWidth, cellHeight), laid out by FLOW.
import QtQuick
GridView {
  id: control
  clip: true
  reuseItems: true
  keyNavigationEnabled: false
  boundsBehavior: Flickable.StopAtBounds
  cellWidth: 100
  cellHeight: 100
  property QtObject vlqtSlots: null
  property int vlqtUserCount: 0
  property int vlqtUserValue: -1

  Keys.onPressed: (event) => { if (control.vlqtSlots && control.vlqtSlots.keyPressed(event.key, event.modifiers)) event.accepted = true }

  delegate: ItemViewSlot {
    vlqtView: control
    width: control.cellWidth
    height: control.cellHeight
    GridView.onPooled: vlqtPooled()
    GridView.onReused: vlqtReused()
  }
}
