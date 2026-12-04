// VerticalHeaderView element (elements/type_table_view.cpp): the titles beside the rows of the TableView whose link key it has, like
// HorizontalHeaderViewElement.qml. Its one column is as wide as the element.
import QtQuick
import QtQuick.Controls
VerticalHeaderView {
  id: control
  property var vlqtTable: null
  syncView: vlqtTable
  clip: true
  interactive: false
  implicitWidth: 60 // as in HorizontalHeaderViewElement.qml
  boundsBehavior: Flickable.StopAtBounds
  columnWidthProvider: function(column) { return control.width }
  onWidthChanged: forceLayout()
}
