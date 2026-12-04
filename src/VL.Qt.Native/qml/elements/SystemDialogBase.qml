// Base of the system dialog elements (elements/type_system_dialogs.cpp; FileDialogElement.qml and its siblings). The element is an empty host
// item with no size; the dialog of QtQuick.Dialogs is its child, opened with open() and never with exec(), so the Qt thread goes on while a native
// dialog is up. The type's file sets vlqtDialogObject to its dialog and calls vlqtAccepted(selection) / vlqtRejected() from the dialog's signals.
//
// Open state: SET VALUE calls vlqtSetOpen, which never reports back. What the user closing the dialog leaves for the poll, in this order:
//   vlqtSelection  what the user picked (an accepting close only, vlqtTakeSelection; EVENT_DIALOG_SELECTION)
//   vlqtDialog     flat pairs (button, result) (vlqtTakeDialog; EVENT_DIALOG)
//   vlqtUserValue  false (vlqtUserCount; EVENT_VALUE)
// A close by SET VALUE false, DESTROY or RESET raises none of them: vlqtShown is false before close() runs.
import QtQuick
Item {
  id: host
  property bool vlqtOpen: false
  property bool vlqtShown: false
  property string vlqtTitle: ""
  property int vlqtUserCount: 0
  property bool vlqtUserValue: false
  property int vlqtDialogCount: 0
  property var vlqtDialog: []
  property int vlqtSelectionCount: 0
  property var vlqtSelection: null
  // The dialog of the type, set by its file.
  property QtObject vlqtDialogObject: null
  // Windows FileDialog and FolderDialog (set by type_system_dialogs.cpp): a close() before Qt has started the dialog's thread killed the
  // process, so after open() a close waits until the poll has seen the dialog window (vlqtDialogStarted).
  property bool vlqtWaitForWindow: false
  property bool vlqtWaitingForWindow: false
  // False when the type has no selection at an accepting close (MessageDialog).
  property bool vlqtHasSelection: true

  width: 0
  height: 0

  Window.onWindowChanged: vlqtSync()

  // Overridden by the type's file: applies what Qt reads only when it opens (start color, start font, file URLs).
  function vlqtPrepare() {}

  function vlqtSync() {
    const d = vlqtDialogObject
    if (!d || !host.Window.window)
      return
    if (vlqtOpen && !d.visible) {
      vlqtPrepare()
      vlqtWaitingForWindow = vlqtWaitForWindow
      d.open()
    } else if (!vlqtOpen && d.visible && !vlqtWaitingForWindow) {
      d.close()
    }
  }
  function vlqtSetOpen(open) {
    vlqtOpen = open
    vlqtShown = open
    vlqtSync()
  }
  // The poll found the dialog window: a close that waited for it runs now.
  function vlqtDialogStarted() {
    vlqtWaitingForWindow = false
    vlqtSync()
  }
  // DESTROY and RESET: closes an open dialog without events.
  function vlqtForceClose() {
    vlqtShown = false
    vlqtOpen = false
    if (vlqtDialogObject && vlqtDialogObject.visible)
      vlqtDialogObject.close()
  }
  function vlqtFinish(button, result) {
    vlqtDialog.push(button, result)
    vlqtDialogCount = vlqtDialog.length / 2
    vlqtShown = false
    vlqtOpen = false
    vlqtWaitingForWindow = false
    vlqtUserValue = false
    ++vlqtUserCount
  }
  function vlqtAccepted(selection, button) {
    if (!vlqtShown)
      return
    if (vlqtHasSelection) {
      vlqtSelection = selection
      ++vlqtSelectionCount
    }
    vlqtFinish(button === undefined ? 0 : button, 1)
  }
  function vlqtRejected(button) {
    if (!vlqtShown)
      return
    vlqtFinish(button === undefined ? 0 : button, 2)
  }
  // Qt closes a dialog before it reports accepted() or rejected(); a close that reports neither (the owner window going away) is a rejection.
  function vlqtClosedByQt() {
    if (vlqtShown && vlqtDialogObject && !vlqtDialogObject.visible)
      vlqtRejected(0)
  }
  function vlqtTakeSelection() {
    const s = vlqtSelection
    vlqtSelection = null
    vlqtSelectionCount = 0
    return s
  }
  function vlqtTakeDialog() {
    const records = vlqtDialog
    vlqtDialog = []
    vlqtDialogCount = 0
    return records
  }
}
