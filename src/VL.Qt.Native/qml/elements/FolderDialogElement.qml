// FolderDialog element (elements/type_system_dialogs.cpp); the open state and the events are in SystemDialogBase.qml.
import QtQuick
import QtQuick.Dialogs
SystemDialogBase {
  id: host
  property url vlqtCurrentFolder

  vlqtDialogObject: dlg

  function vlqtPrepare() {
    if (vlqtCurrentFolder.toString() !== "")
      dlg.currentFolder = vlqtCurrentFolder
  }

  FolderDialog {
    id: dlg
    parentWindow: host.Window.window
    title: host.vlqtTitle
    onAccepted: host.vlqtAccepted([selectedFolder])
    onRejected: host.vlqtRejected()
    onVisibleChanged: if (!visible) Qt.callLater(host.vlqtClosedByQt)
  }
}
