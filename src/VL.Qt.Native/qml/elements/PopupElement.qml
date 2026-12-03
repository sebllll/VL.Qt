// Popup element (type_popup.cpp). The element itself is a host item at its place in the tree (its size is the popup's size); the popup is a
// Qt Popup whose parent is the window's content item, so it is drawn in the overlay above the scene. QtNative sets its contentItem to a Group
// frame item (the children go into it like into a Group) and applies SIZE through vlqtApplySize.
// The popup's top left lies at the top left of the host in the window: Qt follows the geometry of the host and its ancestors, not their
// transforms, so a frame animation (running while the popup is visible) moves the popup to where the host is.
// vlqtOpen is the requested state (SET VALUE or the user), vlqtShown the state C# knows. SET VALUE sets both and opens or closes; a popup that
// reaches the other state without that is a user change (Escape, a press outside; aboutToHide). The Qt Popup is `visible` until its closing
// animation has ended, also after aboutToHide: vlqtClosing marks that time (aboutToHide to closed); a SET VALUE true in it opens the popup when
// it has closed, instead of finding it visible already (as in DrawerElement.qml).
// Value input: vlqtUserCount / vlqtUserValue (see "Value inputs" in type_controls.cpp). The VlStyle of the element is attached to the popup
// (style/VLQt/Popup.qml reads it there).
import QtQuick
import QtQuick.Controls
Item {
  id: host
  property bool vlqtOpen: false
  property bool vlqtShown: false
  property bool vlqtModal: false
  property int vlqtClosePolicy: 0x11
  property int vlqtUserCount: 0
  property bool vlqtUserValue: false
  property bool vlqtClosing: false
  readonly property QtObject vlqtPanel: panel

  implicitWidth: panel.width
  implicitHeight: panel.height

  Window.onWindowChanged: vlqtSync()

  function vlqtSync() {
    if (!panel.parent)
      return
    if (vlqtOpen) {
      if (!panel.visible && !vlqtClosing) {
        vlqtFollow()
        panel.open()
      }
    } else if (panel.visible) {
      panel.close()
    }
  }
  function vlqtSetOpen(open) {
    vlqtOpen = open
    vlqtShown = open
    vlqtSync()
  }
  // The popup's top left at the top left of the host (window coordinates; the parent of the popup is the window's content item).
  function vlqtFollow() {
    if (!panel.parent)
      return
    const p = host.mapToItem(panel.parent, 0, 0)
    if (panel.x !== p.x)
      panel.x = p.x
    if (panel.y !== p.y)
      panel.y = p.y
  }
  // SIZE (auto = false) or the size of the content, frame and padding.
  function vlqtApplySize(w, h, auto) {
    panel.width = auto ? undefined : w
    panel.height = auto ? undefined : h
  }
  // The popup reached the other state without SET VALUE.
  function vlqtUser(open) {
    vlqtShown = open
    vlqtOpen = open
    vlqtUserValue = open
    ++vlqtUserCount
  }

  FrameAnimation {
    running: panel.visible
    onTriggered: host.vlqtFollow()
  }

  Popup {
    id: panel
    parent: host.Window.window ? host.Window.window.contentItem : null
    margins: 0
    modal: host.vlqtModal
    closePolicy: host.vlqtClosePolicy
    // Escape reaches the popup only while it has the focus.
    focus: true
    enabled: host.enabled
    opacity: host.opacity

    onParentChanged: host.vlqtSync()
    onAboutToShow: host.vlqtClosing = false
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
