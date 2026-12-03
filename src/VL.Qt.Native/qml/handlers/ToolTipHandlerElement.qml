// ToolTip handler (scene/handlers.cpp). A HoverHandler (passive: takes no presses, like the Hover handler) with a ToolTip at its item: the
// hover starts -> after vlqtDelay the tip opens, the hover ends -> it closes, vlqtTimeout > 0 closes it after that time (ms, 0 = Qt's -1).
// vlqtSetOpen opens it at once (SET VALUE true, also without hover) or closes it; the hover rules go on as before. An empty vlqtText never
// shows (and hides an open tip). vlqtVisible follows Qt's aboutToShow / aboutToHide, so it is true from the open to the end of the closing
// animation of Qt, and is what QtNative reports as EVENT_VALUE (it holds back what a SET VALUE caused: scene/handlers.cpp collectToolTip).
// The tip is the one of the base style (ToolTip.qml of VLQt, else Basic): centered above the item, kept inside the window by Qt.
import QtQuick
import QtQuick.Controls
HoverHandler {
  id: handler
  property string vlqtText: ""
  property int vlqtDelay: 500
  property int vlqtTimeout: 0
  property bool vlqtVisible: false

  function vlqtSetOpen(open) {
    vlqtDelayTimer.stop()
    if (open) {
      if (vlqtText !== "" && parent)
        vlqtTip.open()
    } else {
      vlqtTip.close()
    }
  }
  onHoveredChanged: {
    vlqtDelayTimer.stop()
    if (hovered) {
      if (vlqtText !== "" && !vlqtTip.visible)
        vlqtDelayTimer.restart()
    } else {
      vlqtTip.close()
    }
  }
  // The text went away while the tip is shown.
  onVlqtTextChanged: {
    if (vlqtText === "") {
      vlqtDelayTimer.stop()
      vlqtTip.close()
    }
  }

  property Timer vlqtDelayTimer: Timer {
    interval: Math.max(0, handler.vlqtDelay)
    onTriggered: {
      if (handler.hovered && handler.vlqtText !== "")
        handler.vlqtTip.open()
    }
  }
  property ToolTip vlqtTip: ToolTip {
    parent: handler.parent
    text: handler.vlqtText
    timeout: handler.vlqtTimeout > 0 ? handler.vlqtTimeout : -1
    onAboutToShow: handler.vlqtVisible = true
    onAboutToHide: handler.vlqtVisible = false
  }
}
