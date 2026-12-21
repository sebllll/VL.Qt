// ComboBox element (type_controls.cpp). Not editable. Value input: vlqtUserCount / vlqtUserValue are the generic
// user-value channel (see "Value inputs" in type_controls.cpp), set in the handler of `activated` (a choice in the popup,
// also of the current entry). SET VALUE (currentIndex) and SET ITEMS (model) never fire it. Style VLQt
// (style/VLQt/ComboBox.qml; its AUTO_SIZE width follows the widest item).
import QtQuick
import QtQuick.Controls
ComboBox {
  property int vlqtUserCount: 0
  property int vlqtUserValue: 0
  onActivated: function(index) { vlqtUserValue = index; ++vlqtUserCount }
}
