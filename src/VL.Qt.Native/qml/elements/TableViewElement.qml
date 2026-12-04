// TableView element (elements/type_table_view.cpp). Like ListViewElement.qml: the rows are vlqtSlots (an ItemViewModel), the model of the
// view a table model around them; each delegate is a slot (ItemViewSlot.qml) that reports its row and its column. Current row, column and
// selection are QtNative's: a tap on a slot and the keys of the focused view go to vlqtSlots.tapped / tappedColumn / keyPressed; the
// TableView's own navigation is off. The column widths (vlqtColumnWidths, logical pixels per column) and the row height are read through
// providers: QtNative calls forceLayout when they change. The header views follow this view by syncView.
import QtQuick
TableView {
  id: control
  clip: true
  reuseItems: true
  keyNavigationEnabled: false
  pointerNavigationEnabled: false
  boundsBehavior: Flickable.StopAtBounds
  property QtObject vlqtSlots: null
  property int vlqtUserCount: 0
  property int vlqtUserValue: -1
  property var vlqtColumnWidths: []
  property real vlqtRowHeight: 40

  columnWidthProvider: function(column) { return column < vlqtColumnWidths.length ? vlqtColumnWidths[column] : 100 }
  rowHeightProvider: function(row) { return vlqtRowHeight }

  // ItemViewModel scrolls a new current row into view through this function (a ListView and a GridView have positionViewAtIndex).
  function vlqtPositionRow(row) { control.positionViewAtRow(row, TableView.Contain) }

  Keys.onPressed: (event) => { if (control.vlqtSlots && control.vlqtSlots.keyPressed(event.key, event.modifiers)) event.accepted = true }

  delegate: ItemViewSlot {
    required property int row
    required property int column
    index: row
    vlqtView: control
    vlqtColumn: column
    TableView.onPooled: vlqtPooled()
    TableView.onReused: vlqtReused()
  }
}
