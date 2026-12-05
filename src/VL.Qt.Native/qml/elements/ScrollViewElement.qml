// ScrollView element (type_layout_containers.cpp): a ScrollView (it carries the attached VlStyle, like TextAreaElement.qml; there is no
// style/VLQt/ScrollView.qml) whose content is a Group frame item that QtNative puts into the Flickable's content (vlqtContentParent) with the children
// in it. vlqtSetContent is the content size (the extent of the children); vlqtSetPosition is SET VALUE: vlqtX / vlqtY keep the wanted offset and
// vlqtApply clamps it to the content, again whenever the content or the view changes size. A change of contentX / contentY outside vlqtBusy is
// a user change (wheel, drag, flick, a scroll bar): vlqtUserValue holds the last offset, reported once per poll (vlqtUserCount; see "Value inputs"
// in type_controls.cpp). The scroll bars follow the policy per axis; the kind Indicator is a bar that takes no input (interactive off, thin).
// AUTO_SIZE on: the size is the content's, so nothing scrolls.
import QtQuick
import QtQuick.Controls
import VLQt.Style
ScrollView {
  id: view
  property real vlqtPadding: -1
  property int vlqtHorizontalPolicy: 0
  property int vlqtVerticalPolicy: 0
  property int vlqtKind: 0
  property real vlqtX: 0
  property real vlqtY: 0
  property int vlqtBusy: 0
  property int vlqtUserCount: 0
  property vector2d vlqtUserValue: Qt.vector2d(0, 0)
  readonly property Item vlqtContentParent: contentItem.contentItem

  VlStyle.state: VlStyle.stateOf(view.enabled, false, false, false)

  padding: 0
  leftPadding: vlqtPadding >= 0 ? vlqtPadding : VlStyle.frame.paddingX
  rightPadding: vlqtPadding >= 0 ? vlqtPadding : VlStyle.frame.paddingX
  topPadding: vlqtPadding >= 0 ? vlqtPadding : VlStyle.frame.paddingY
  bottomPadding: vlqtPadding >= 0 ? vlqtPadding : VlStyle.frame.paddingY
  implicitWidth: Math.max(VlStyle.frame.minWidth, contentWidth + leftPadding + rightPadding)
  implicitHeight: Math.max(VlStyle.frame.minHeight, contentHeight + topPadding + bottomPadding)

  function vlqtApply() {
    const flick = contentItem
    ++vlqtBusy
    flick.contentX = Math.max(0, Math.min(vlqtX, flick.contentWidth - flick.width))
    flick.contentY = Math.max(0, Math.min(vlqtY, flick.contentHeight - flick.height))
    --vlqtBusy
  }
  function vlqtSetPosition(x, y) {
    vlqtX = x
    vlqtY = y
    vlqtApply()
  }
  function vlqtSetContent(w, h) {
    ++vlqtBusy
    contentWidth = w
    contentHeight = h
    --vlqtBusy
    vlqtApply()
  }
  function vlqtMoved() {
    if (vlqtBusy > 0)
      return
    const flick = contentItem
    vlqtX = flick.contentX
    vlqtY = flick.contentY
    vlqtUserValue = Qt.vector2d(flick.contentX, flick.contentY)
    ++vlqtUserCount
  }

  Connections {
    target: view.contentItem
    function onContentXChanged() { view.vlqtMoved() }
    function onContentYChanged() { view.vlqtMoved() }
    // The viewport changed size: the wanted offset is clamped to the new content bounds.
    function onWidthChanged() { view.vlqtApply() }
    function onHeightChanged() { view.vlqtApply() }
  }

  background: Rectangle {
    color: view.VlStyle.frame.color
    radius: view.VlStyle.frame.radius
    border.color: view.VlStyle.frame.borderColor
    border.width: view.VlStyle.frame.borderWidth
  }

  ScrollBar.vertical: ScrollBar {
    parent: view
    x: view.mirrored ? 0 : view.width - width
    y: view.topPadding
    height: view.availableHeight
    active: view.ScrollBar.horizontal.active
    policy: view.vlqtVerticalPolicy
    interactive: view.vlqtKind === 0
    padding: 2
    background: Rectangle {
      visible: parent.interactive && parent.active
      color: view.VlStyle.track.color
      radius: width / 2
      opacity: 0.5
    }
    contentItem: Rectangle {
      implicitWidth: parent.interactive ? Math.max(2, view.VlStyle.track.thickness) : 2
      radius: width / 2
      color: view.VlStyle.indicator.color
      opacity: parent.policy === ScrollBar.AlwaysOn || (parent.active && parent.size < 1.0) ? 0.75 : 0
      Behavior on opacity { NumberAnimation { duration: 200 } }
    }
  }
  ScrollBar.horizontal: ScrollBar {
    parent: view
    x: view.leftPadding
    y: view.height - height
    width: view.availableWidth
    active: view.ScrollBar.vertical.active
    policy: view.vlqtHorizontalPolicy
    interactive: view.vlqtKind === 0
    padding: 2
    background: Rectangle {
      visible: parent.interactive && parent.active
      color: view.VlStyle.track.color
      radius: height / 2
      opacity: 0.5
    }
    contentItem: Rectangle {
      implicitHeight: parent.interactive ? Math.max(2, view.VlStyle.track.thickness) : 2
      radius: height / 2
      color: view.VlStyle.indicator.color
      opacity: parent.policy === ScrollBar.AlwaysOn || (parent.active && parent.size < 1.0) ? 0.75 : 0
      Behavior on opacity { NumberAnimation { duration: 200 } }
    }
  }
}
