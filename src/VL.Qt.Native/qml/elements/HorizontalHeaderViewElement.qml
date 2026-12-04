// HorizontalHeaderView element (elements/type_table_view.cpp): the titles above the columns of the TableView whose link key it has. QtNative
// sets vlqtTable to that table (none while it does not exist); the header takes its scroll position and column widths from it. Its one
// row is as high as the element.
import QtQuick
import QtQuick.Controls
HorizontalHeaderView {
  id: control
  property var vlqtTable: null
  syncView: vlqtTable
  clip: true
  interactive: false
  implicitHeight: 40 // Basic's binding to contentHeight would loop with rowHeightProvider; the element's Size replaces it
  boundsBehavior: Flickable.StopAtBounds
  rowHeightProvider: function(row) { return control.height }
  onHeightChanged: forceLayout()
}
