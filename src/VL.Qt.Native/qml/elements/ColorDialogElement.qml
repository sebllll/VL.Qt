// ColorDialog element (elements/type_system_dialogs.cpp); the open state and the events are in SystemDialogBase.qml. vlqtColor is the start color.
import QtQuick
import QtQuick.Dialogs
SystemDialogBase {
  id: host
  property color vlqtColor: "white"
  property bool vlqtShowAlpha: false

  vlqtDialogObject: dlg
  // Upright, the color field about square (Qt's own: 226 x 600, too tall). The width grows to the footer's (about 263 with the base style).
  vlqtQuickDialogSize: Qt.size(229, 468)

  function vlqtPrepare() {
    dlg.selectedColor = vlqtColor
  }

  ColorDialog {
    id: dlg
    parentWindow: host.Window.window
    title: host.vlqtTitle
    // The eye dropper of Qt's own dialog takes the mouse through the app's window; a modal dialog in a window of its own blocks the
    // events of that window, so the eye dropper picked nothing. The app's window stays usable while the dialog is open.
    modality: Qt.NonModal
    options: host.vlqtShowAlpha ? ColorDialog.ShowAlphaChannel : 0
    onAccepted: host.vlqtAccepted(selectedColor)
    onRejected: host.vlqtRejected()
    onVisibleChanged: if (!visible) Qt.callLater(host.vlqtClosedByQt)
  }
}
