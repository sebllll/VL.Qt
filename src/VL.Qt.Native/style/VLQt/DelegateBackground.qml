// VL.Qt base style: the background of the four delegates. Frame = the row; a highlighted delegate (the current row of a view) is
// tinted with the TrackFill color, inside the border.
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

Rectangle {
    id: root

    required property T.AbstractButton delegate

    color: delegate.VlStyle.frame.color
    radius: delegate.VlStyle.frame.radius
    border.color: delegate.VlStyle.frame.borderColor
    border.width: delegate.VlStyle.frame.borderWidth

    Rectangle {
        anchors.fill: parent
        anchors.margins: root.border.width
        radius: Math.max(0, root.radius - root.border.width)
        color: root.delegate.VlStyle.track.fillColor
        opacity: 0.4
        visible: root.delegate.highlighted
    }
}
