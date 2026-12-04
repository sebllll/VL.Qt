// MenuBar element (type_menu.cpp), an ordinary item in the layout. Its children are Menu elements: QtNative puts their Qt menus in with
// vlqtInsertMenu / vlqtMove / vlqtTakeMenu, never through the item tree. No events; the open state is the Menu's. Style VLQt (style/VLQt/MenuBar.qml).
import QtQuick
import QtQuick.Controls
MenuBar {
  function vlqtIndexOf(menu) {
    for (let i = 0; i < count; ++i)
      if (menuAt(i) === menu)
        return i
    return -1
  }
  function vlqtInsertMenu(index, menu) { insertMenu(Math.min(index, count), menu) }
  function vlqtMove(menu, index) {
    const from = vlqtIndexOf(menu)
    if (from >= 0)
      moveItem(from, Math.min(index, count - 1))
  }
  function vlqtTakeMenu(menu) {
    const i = vlqtIndexOf(menu)
    if (i >= 0)
      takeMenu(i)
  }
}
