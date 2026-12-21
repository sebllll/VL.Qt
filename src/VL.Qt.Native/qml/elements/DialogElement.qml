// Dialog element (type_popup.cpp). The element itself is an empty host item; the dialog is a Qt Dialog whose parent is the window's content item,
// centered in it, drawn in the overlay above the scene. QtNative sets its contentItem to a Group frame item (the children go into it) and applies
// SIZE through vlqtApplySize. Open state as in PopupElement.qml (vlqtOpen, vlqtShown, vlqtClosing, vlqtUserCount / vlqtUserValue).
// The buttons are Qt's DialogButtonBox (the footer made by style/VLQt/Dialog.qml). Every click on a button and every close by Qt that is not
// a click (Escape, a press outside: Qt calls reject()) is a record (button, result) in vlqtDialog; QtNative takes them in order with
// vlqtTakeDialog (EVENT_DIALOG). The result is that of the button's role as Qt's Dialog acts on it: accept and yes roles accept, reject and no
// roles reject, the others leave the dialog open. A SET VALUE false closes without accept() or reject(), so without a record.
import QtQuick
import QtQuick.Controls
Item {
  id: host
  property bool vlqtOpen: false
  property bool vlqtShown: false
  property bool vlqtModal: true
  property int vlqtClosePolicy: 0x11
  property string vlqtTitle: ""
  property int vlqtButtons: 0x400400
  property int vlqtUserCount: 0
  property bool vlqtUserValue: false
  property bool vlqtClosing: false
  property int vlqtDialogCount: 0
  property var vlqtDialog: []
  // A click that closes the dialog is followed by accepted() or rejected() of Qt, which must not be a record of its own.
  property bool vlqtClickedClose: false
  readonly property QtObject vlqtPanel: panel

  // EVENT_MEASURED reports the size of the dialog (the implicit size); the host item keeps no size of its own, so it is no part of a
  // Group frame (GroupItem skips children without a size).
  implicitWidth: panel.width
  implicitHeight: panel.height
  width: 0
  height: 0

  Window.onWindowChanged: vlqtSync()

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
  // SIZE (auto = false) or the size of the content, header, footer and padding.
  function vlqtApplySize(w, h, auto) {
    panel.width = auto ? undefined : w
    panel.height = auto ? undefined : h
  }
  function vlqtUser(open) {
    vlqtShown = open
    vlqtOpen = open
    vlqtUserValue = open
    ++vlqtUserCount
  }
  function vlqtRecord(button, result) {
    vlqtDialog.push(button, result)
    vlqtDialogCount = vlqtDialog.length / 2
  }
  function vlqtTakeDialog() {
    const records = vlqtDialog
    vlqtDialog = []
    vlqtDialogCount = 0
    return records
  }
  // The standard button of a footer button (QPlatformDialogHelper::StandardButton), 0 if it is none.
  function vlqtStandardButton(box, button) {
    const standard = [0x400, 0x800, 0x4000, 0x10000, 0x40000, 0x80000, 0x100000, 0x200000, 0x400000, 0x800000, 0x1000000, 0x2000000, 0x4000000]
    for (const s of standard)
      if (box.standardButton(s) === button)
        return s
    return 0
  }
  // The result of a role (QPlatformDialogHelper::ButtonRole): AcceptRole 0 and YesRole 5 accept, RejectRole 1 and NoRole 6 reject.
  function vlqtResultOf(role) {
    if (role === 0 || role === 5)
      return 1
    if (role === 1 || role === 6)
      return 2
    return 0
  }

  Dialog {
    id: panel
    parent: host.Window.window ? host.Window.window.contentItem : null
    anchors.centerIn: parent
    margins: 0
    modal: host.vlqtModal
    title: host.vlqtTitle
    standardButtons: host.vlqtButtons
    closePolicy: host.vlqtClosePolicy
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
    onRejected: {
      if (host.vlqtClickedClose)
        host.vlqtClickedClose = false
      else if (host.vlqtShown)
        host.vlqtRecord(0, 2)
    }
    onAccepted: host.vlqtClickedClose = false

    Connections {
      target: panel.footer
      ignoreUnknownSignals: true
      function onClicked(button) {
        const result = host.vlqtResultOf(button.DialogButtonBox.buttonRole)
        host.vlqtClickedClose = result !== 0
        host.vlqtRecord(host.vlqtStandardButton(panel.footer, button), result)
      }
    }
  }
}
