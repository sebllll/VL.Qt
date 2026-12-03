// Drawer element (type_navigation.cpp). The element itself is an empty host item at its place in the tree; the drawer is a
// Qt Drawer (a popup) whose parent is the window's content item, so it covers the whole window above the scene. QtNative sets
// its contentItem to a Group frame item (the children go into it like into a Group) and applies SIZE through vlqtApplySize.
// vlqtOpen is the requested state (SET VALUE or the user), vlqtShown the state C# knows. SET VALUE sets both and opens or closes;
// a drawer that reaches the other state without that is a user change: an edge drag past half way (Qt opens the popup, aboutToShow,
// as soon as the drag starts, so a drag that snaps back would report too early), Escape or a press outside (aboutToHide).
// The Qt Drawer is `visible` until its closing animation has ended, also after aboutToHide: a drag that snaps back is still visible
// for a moment after the release. vlqtClosing marks that time (aboutToHide to closed); a SET VALUE true in it opens the drawer
// when it has closed, instead of finding it visible already.
// Value input: vlqtUserCount / vlqtUserValue (see "Value inputs" in type_controls.cpp). The VlStyle of the element is attached
// to the panel (style/VLQt/Drawer.qml reads it there).
import QtQuick
import QtQuick.Controls
Item {
  id: host
  property bool vlqtOpen: false
  property bool vlqtShown: false
  property int vlqtEdge: Qt.LeftEdge
  property bool vlqtModal: true
  property bool vlqtInteractive: true
  property int vlqtUserCount: 0
  property bool vlqtUserValue: false
  property bool vlqtClosing: false
  readonly property QtObject vlqtPanel: panel

  // The implicit size is the drawer's (EVENT_MEASURED); the host item keeps no size of its own, so it is no part of a Group frame.
  implicitWidth: panel.width
  implicitHeight: panel.height
  width: 0
  height: 0

  function vlqtSync() {
    if (!panel.parent)
      return
    if (vlqtOpen) {
      if (!panel.visible && !vlqtClosing)
        panel.open()
    } else if (panel.visible) {
      panel.close()
    }
  }
  function vlqtSetOpen(open) {
    vlqtOpen = open
    vlqtShown = open
    vlqtSync()
  }
  // SIZE (auto = false) or the size of the content: the width counts for left and right, the height for top and bottom,
  // the other side is the window's.
  function vlqtApplySize(w, h, auto) {
    if (vlqtEdge === Qt.LeftEdge || vlqtEdge === Qt.RightEdge) {
      panel.width = auto ? undefined : w
      panel.height = Qt.binding(function() { return panel.parent ? panel.parent.height : 0 })
    } else {
      panel.width = Qt.binding(function() { return panel.parent ? panel.parent.width : 0 })
      panel.height = auto ? undefined : h
    }
  }
  // The drawer reached the other state without SET VALUE.
  function vlqtUser(open) {
    vlqtShown = open
    vlqtOpen = open
    vlqtUserValue = open
    ++vlqtUserCount
  }

  Drawer {
    id: panel
    parent: host.Window.window ? host.Window.window.contentItem : null
    edge: host.vlqtEdge
    modal: host.vlqtModal
    interactive: host.vlqtInteractive
    closePolicy: host.vlqtInteractive ? (Popup.CloseOnEscape | Popup.CloseOnPressOutside) : Popup.NoAutoClose
    // Escape reaches the drawer only while it has the focus.
    focus: true
    enabled: host.enabled
    opacity: host.opacity

    property real vlqtLast: 0
    onParentChanged: host.vlqtSync()
    onPositionChanged: {
      if (position >= 0.5 && vlqtLast < 0.5 && !host.vlqtShown)
        host.vlqtUser(true)
      else if (position < 0.5 && vlqtLast >= 0.5 && host.vlqtShown)
        host.vlqtUser(false)
      vlqtLast = position
    }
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
