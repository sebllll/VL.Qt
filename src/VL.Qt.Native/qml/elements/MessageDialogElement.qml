// MessageDialog element (elements/type_system_dialogs.cpp); the open state and the events are in SystemDialogBase.qml. A click on a button is
// the close: one record (button, result of the role). Qt's accepted() or rejected() that follows it finds the dialog finished and does nothing.
// A close without a button (Escape, the window's close button) is rejected() alone: (0, 2). No selection.
import QtQuick
import QtQuick.Dialogs
SystemDialogBase {
  id: host
  property string vlqtText: ""
  property string vlqtInformativeText: ""
  property string vlqtDetailedText: ""
  property int vlqtButtons: 0x400

  vlqtDialogObject: dlg
  vlqtHasSelection: false

  // The result of a role (QPlatformDialogHelper::ButtonRole): AcceptRole 0 and YesRole 5 accept, RejectRole 1 and NoRole 6 reject, the others none.
  function vlqtResultOf(role) {
    if (role === 0 || role === 5)
      return 1
    if (role === 1 || role === 6)
      return 2
    return 0
  }
  function vlqtClicked(button, role) {
    if (vlqtShown)
      vlqtFinish(button, vlqtResultOf(role))
  }

  MessageDialog {
    id: dlg
    parentWindow: host.Window.window
    title: host.vlqtTitle
    text: host.vlqtText
    informativeText: host.vlqtInformativeText
    detailedText: host.vlqtDetailedText
    buttons: host.vlqtButtons
    onButtonClicked: (button, role) => host.vlqtClicked(button, role)
    onAccepted: host.vlqtAccepted(null, 0)
    onRejected: host.vlqtRejected()
    onVisibleChanged: if (!visible) Qt.callLater(host.vlqtClosedByQt)
  }
}
