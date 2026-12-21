// TableView element (elements/type_table_view.cpp). Like ListViewElement.qml: the cells are the rows of vlqtSlots (an ItemViewModel), the
// model of the view a table model of the rows of vlqtColumnCount cells they fill; each delegate is a slot (ItemViewSlot.qml) that reports
// its cell index (row * vlqtColumnCount + column) as its row. Current cell and selection are QtNative's: a tap on a slot and the keys of
// the focused view go to vlqtSlots.tapped / keyPressed; the TableView's own navigation is off. The column widths (vlqtColumnWidths,
// logical pixels per column) and the row height are read through providers: QtNative calls forceLayout when they change. The header
// views follow this view by syncView.
import QtQuick
TableView {
  id: control
  clip: true
  reuseItems: true
  keyNavigationEnabled: false
  pointerNavigationEnabled: false
  animate: false // vlqtPositionCell jumps like positionViewAtIndex of a ListView: a key move or the patch shows the cell at once
  boundsBehavior: Flickable.StopAtBounds
  property QtObject vlqtSlots: null
  property int vlqtUserCount: 0
  property int vlqtUserValue: -1
  property int vlqtColumnCount: 0
  property var vlqtColumnWidths: []
  property real vlqtRowHeight: 40

  columnWidthProvider: function(column) { return column < vlqtColumnWidths.length ? vlqtColumnWidths[column] : 100 }
  rowHeightProvider: function(row) { return vlqtRowHeight }

  // ItemViewModel scrolls a new current cell into view through this function (a ListView and a GridView have positionViewAtIndex).
  function vlqtPositionCell(row, column) { control.positionViewAtCell(Qt.point(column, row), TableView.Contain) }

  Keys.onPressed: (event) => { if (control.vlqtSlots && control.vlqtSlots.keyPressed(event.key, event.modifiers)) event.accepted = true }

  delegate: ItemViewSlot {
    required property int row
    required property int column
    index: row * control.vlqtColumnCount + column
    vlqtView: control
    TableView.onPooled: vlqtPooled()
    TableView.onReused: vlqtReused()
  }
}
