// Page element (type_layout_containers.cpp). The Page of the base style (style/VLQt/Page.qml); QtNative puts a Group frame item in as its
// contentItem and the children into that, except the header and the footer: each sits in a slot item made here (vlqtMakeSlot), handed to Qt's
// header or footer once (vlqtSetHeader, vlqtSetFooter; Qt deletes a replaced header, so the slots are never replaced). A slot without child has no
// size. TITLE is Qt's title (not shown), PADDING is vlqtPadding of the style.
import QtQuick
import QtQuick.Controls
Page {
  id: control

  function vlqtMakeSlot() {
    return Qt.createQmlObject('import QtQuick; Item {}', control)
  }
  function vlqtSetHeader(slot) { header = slot }
  function vlqtSetFooter(slot) { footer = slot }
}
