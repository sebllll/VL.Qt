// FileDialog element (elements/type_system_dialogs.cpp); the open state and the events are in SystemDialogBase.qml. The folder and the file
// arrive as URLs from the type's setters (they make the file URLs), the name filters as a string list.
import QtQuick
import QtQuick.Dialogs
SystemDialogBase {
  id: host
  property int vlqtFileMode: 0
  property string vlqtFolderText: ""
  property string vlqtFileText: ""
  property var vlqtNameFilters: []
  property url vlqtCurrentFolder
  property url vlqtSelectedFile

  vlqtDialogObject: dlg

  function vlqtPrepare() {
    // Qt takes the folder and the selection when it opens; an empty URL is "not set".
    if (vlqtCurrentFolder.toString() !== "")
      dlg.currentFolder = vlqtCurrentFolder
    if (vlqtSelectedFile.toString() !== "")
      dlg.selectedFile = vlqtSelectedFile
  }

  FileDialog {
    id: dlg
    parentWindow: host.Window.window
    title: host.vlqtTitle
    fileMode: host.vlqtFileMode
    nameFilters: host.vlqtNameFilters
    onAccepted: host.vlqtAccepted(selectedFiles)
    onRejected: host.vlqtRejected()
    onVisibleChanged: if (!visible) Qt.callLater(host.vlqtClosedByQt)
  }
}
