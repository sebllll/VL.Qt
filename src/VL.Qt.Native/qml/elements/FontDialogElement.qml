// FontDialog element (elements/type_system_dialogs.cpp); the open state and the events are in SystemDialogBase.qml. vlqtFont is the start
// font, written into selectedFont before an open.
import QtQuick
import QtQuick.Dialogs
SystemDialogBase {
  id: host
  property font vlqtFont

  vlqtDialogObject: dlg

  function vlqtPrepare() {
    dlg.selectedFont = vlqtFont
  }

  FontDialog {
    id: dlg
    parentWindow: host.Window.window
    title: host.vlqtTitle
    onAccepted: host.vlqtAccepted(selectedFont)
    onRejected: host.vlqtRejected()
    onVisibleChanged: if (!visible) Qt.callLater(host.vlqtClosedByQt)
  }
}
