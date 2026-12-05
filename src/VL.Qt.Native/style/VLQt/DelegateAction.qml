// VL.Qt base style: the action behind a SwipeDelegate (swipe.left / swipe.right). Track Fill colors the area, the label takes the
// Indicator color; the area is as high as the row and as wide as its label needs (that width is the swipe distance).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

Rectangle {
    id: root

    required property T.AbstractButton delegate
    property alias text: label.text

    implicitWidth: label.implicitWidth + 2 * delegate.VlStyle.frame.paddingX
    width: implicitWidth
    height: parent ? parent.height : implicitHeight
    // Behind the row's background (z -1), which covers the action until the row is swiped.
    z: -2
    color: delegate.VlStyle.track.fillColor
    radius: delegate.VlStyle.frame.radius

    Text {
        id: label
        anchors.centerIn: parent
        font: root.delegate.font
        color: root.delegate.VlStyle.indicator.color
    }
}
