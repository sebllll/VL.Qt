// Menu element (type_menu.cpp). The element itself is an empty host item (no size, so a Row, Column or Group frame gives it no space, like
// the Popup's); the menu is a Qt Menu. Where the element is decides what the Menu is (vlqtRole, set by QtNative when a Menu or a MenuBar takes
// it as a child): 0 a popup of its own like PopupElement.qml (parent = the window's content item, anchor point at the host's origin,
// following the host while visible), 1 a submenu of another Menu (Qt places and opens it), 2 a menu of a MenuBar (Qt opens it below its entry).
// The items are Qt's own: QtNative puts them in with vlqtInsertItem / vlqtInsertMenu / vlqtMove / vlqtTakeItem / vlqtTakeMenu, never through the item tree.
// vlqtOpen is the requested state (SET VALUE or the user), vlqtShown the state C# knows. SET VALUE sets both and opens or closes; a menu that
// reaches the other state without that is a user change (a bar entry, a hover over a submenu entry, a trigger, Escape, a press outside:
// aboutToShow / aboutToHide). The Qt Menu is `visible` until its closing animation has ended, also after aboutToHide: vlqtClosing marks that
// time, as in PopupElement.qml.
// Value input: vlqtUserCount / vlqtUserValue (see "Value inputs" in type_controls.cpp). The VlStyle of the element is attached to the menu
// (style/VLQt/Menu.qml reads it there).
import QtQuick
import QtQuick.Controls
Item {
  id: host
  property bool vlqtOpen: false
  property bool vlqtShown: false
  property int vlqtClosePolicy: 0x11
  property string vlqtTitle: ""
  property int vlqtRole: 0
  property var vlqtBar: null
  property int vlqtUserCount: 0
  property bool vlqtUserValue: false
  property bool vlqtClosing: false
  property real vlqtAnchorX: 0
  property real vlqtAnchorY: 0
  readonly property QtObject vlqtPanel: panel

  // EVENT_MEASURED reports the size of the menu (the implicit size); the host item keeps no size of its own.
  implicitWidth: panel.width
  implicitHeight: panel.height
  width: 0
  height: 0

  Window.onWindowChanged: vlqtPlace()
  Component.onCompleted: vlqtPlace()

  // A menu of its own hangs under the window's content item; a submenu or a bar menu is placed by Qt (vlqtSetRole).
  function vlqtPlace() {
    if (vlqtRole !== 0)
      return
    panel.parent = host.Window.window ? host.Window.window.contentItem : null
    vlqtSync()
  }
  function vlqtSetRole(role) {
    if (role !== 0 && panel.visible)
      panel.close()
    vlqtRole = role
    if (role === 0)
      vlqtPlace()
  }
  // role 1: Qt places a submenu by the parent item of its menu, so it follows that of the parent menu.
  function vlqtSetParentMenu(menu) { panel.parent = Qt.binding(() => menu.parent) }
  // role 2: the MenuBar the menu opens below (Qt puts the menu under its entry when it opens it).
  function vlqtSetBar(bar) { vlqtBar = bar }
  function vlqtBarEntry() {
    const bar = vlqtBar
    for (let i = 0; bar && i < bar.count; ++i) {
      const entry = bar.itemAt(i)
      if (entry && entry.menu === panel)
        return entry
    }
    return null
  }
  function vlqtOpenPanel() {
    if (vlqtRole === 2) {
      const entry = vlqtBarEntry()
      if (entry)
        panel.popup(entry, 0, entry.height)
    } else {
      vlqtFollow()
      panel.open()
    }
  }
  function vlqtSync() {
    if (!panel.parent && vlqtRole !== 2)
      return
    if (vlqtOpen) {
      if (!panel.visible && !vlqtClosing)
        vlqtOpenPanel()
    } else if (panel.visible) {
      panel.close()
    }
  }
  function vlqtSetOpen(open) {
    vlqtOpen = open
    vlqtShown = open
    vlqtSync()
  }
  // The menu's anchor point at the host's origin (window coordinates; the parent of the menu is the window's content item).
  function vlqtFollow() {
    if (vlqtRole !== 0 || !panel.parent)
      return
    const p = host.mapToItem(panel.parent, -vlqtAnchorX * panel.width, -vlqtAnchorY * panel.height)
    if (panel.x !== p.x)
      panel.x = p.x
    if (panel.y !== p.y)
      panel.y = p.y
  }
  // ANCHOR (elements/geometry.cpp): fractions of the menu's size.
  function vlqtSetAnchor(fx, fy) {
    vlqtAnchorX = fx
    vlqtAnchorY = fy
    vlqtFollow()
  }
  // SIZE (auto = false) or the size of the content, frame and padding.
  function vlqtApplySize(w, h, auto) {
    panel.width = auto ? undefined : w
    panel.height = auto ? undefined : h
  }
  // The position of a child in Qt's menu: an item itself, a submenu by the menu its entry opens; -1 = not in it.
  function vlqtIndexOf(child) {
    for (let i = 0; i < panel.count; ++i)
      if (panel.itemAt(i) === child || panel.menuAt(i) === child)
        return i
    return -1
  }
  function vlqtInsertItem(index, item) { panel.insertItem(Math.min(index, panel.count), item) }
  function vlqtInsertMenu(index, menu) { panel.insertMenu(Math.min(index, panel.count), menu) }
  function vlqtMove(child, index) {
    const from = vlqtIndexOf(child)
    if (from >= 0)
      panel.moveItem(from, Math.min(index, panel.count - 1))
  }
  function vlqtTakeItem(item) {
    const i = vlqtIndexOf(item)
    if (i >= 0)
      panel.takeItem(i)
  }
  function vlqtTakeMenu(menu) {
    const i = vlqtIndexOf(menu)
    if (i >= 0)
      panel.takeMenu(i)
  }
  // The menu reached the other state without SET VALUE.
  function vlqtUser(open) {
    vlqtShown = open
    vlqtOpen = open
    vlqtUserValue = open
    ++vlqtUserCount
  }

  FrameAnimation {
    running: panel.visible && host.vlqtRole === 0
    onTriggered: host.vlqtFollow()
  }

  Menu {
    id: panel
    title: host.vlqtTitle
    closePolicy: host.vlqtClosePolicy
    // Escape reaches the menu only while it has the focus.
    focus: true
    enabled: host.enabled
    opacity: host.opacity

    onAboutToShow: {
      host.vlqtClosing = false
      if (!host.vlqtShown)
        host.vlqtUser(true)
    }
    onAboutToHide: {
      host.vlqtClosing = true
      if (host.vlqtShown)
        host.vlqtUser(false)
    }
    onClosed: {
      host.vlqtClosing = false
      host.vlqtSync()
    }
  }
}
