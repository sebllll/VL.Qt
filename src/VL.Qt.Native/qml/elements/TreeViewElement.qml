// TreeView element (elements/type_tree_view.cpp). The model (vlqtSlots, a C++ tree built from the depths of the outline) is set by
// QtNative on first use. Each delegate is a TreeViewDelegate (style VLQt: indentation, indicator) whose contentItem is a slot
// (ItemViewSlot.qml) that shows the item of the delegate's row (vlqtSlots.itemOfRow; vlqtRevision makes it read again after the
// rows changed). Current row, selection and expanded rows are QtNative's: TableView's own pointer and key navigation are off, a tap on
// a slot and the keys of the focused view go to vlqtSlots; the indicator expands and collapses through TreeView. One column as wide as
// the view; the rows are vlqtRowHeight high, or (0) as high as their slot (vlqtHeight, set by QtNative).
import QtQuick
import QtQuick.Controls
TreeView {
  id: control
  clip: true
  reuseItems: true
  keyNavigationEnabled: false
  pointerNavigationEnabled: false
  boundsBehavior: Flickable.StopAtBounds
  property QtObject vlqtSlots: null
  property int vlqtUserCount: 0
  property int vlqtUserValue: -1
  property int vlqtRevision: 0
  property real vlqtRowHeight: 40
  property real vlqtIndentation: 20

  columnWidthProvider: function(column) { return control.width }
  rowHeightProvider: function(row) { return control.vlqtRowHeight > 0 ? control.vlqtRowHeight : -1 }
  onWidthChanged: forceLayout()

  // Glue to TableView.PositionMode for QtNative (scrollTo) and a layout after a row changed its height.
  function vlqtShowRow(row) { positionViewAtRow(row, TableView.Contain) }
  function vlqtLayoutLater() { Qt.callLater(control.forceLayout) }

  Keys.onPressed: (event) => { if (control.vlqtSlots && control.vlqtSlots.keyPressed(event.key, event.modifiers)) event.accepted = true }

  delegate: TreeViewDelegate {
    id: rowDelegate
    indentation: control.vlqtIndentation
    contentItem: ItemViewSlot {
      property real vlqtHeight: 40
      vlqtView: control
      index: control.vlqtSlots ? control.vlqtSlots.itemOfRow(rowDelegate.row, control.vlqtRevision) : -1
      implicitHeight: vlqtHeight
      onVlqtHeightChanged: if (control.vlqtRowHeight <= 0) control.vlqtLayoutLater()
    }
    TableView.onPooled: contentItem.vlqtPooled()
    TableView.onReused: contentItem.vlqtReused()
  }
}
