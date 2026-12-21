// VL.Qt base style: Drawer. Frame = the panel (Radius rounds the corners away from the edge), Border = the line along the open
// side (the frame's border width and colour), Track = the dimming of the window while the drawer is modal. The element
// (qml/elements/DrawerElement.qml) sets the parent, so there is no Overlay.overlay parent here. The VlStyle is attached to the
// Drawer itself. Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.Drawer {
    id: control

    readonly property bool horizontal: edge === Qt.LeftEdge || edge === Qt.RightEdge
    readonly property real line: VlStyle.frame.borderWidth

    VlStyle.state: VlStyle.stateOf(control.enabled, false, false, false)

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
                            implicitContentWidth + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding)

    padding: 0
    leftPadding: VlStyle.frame.paddingX + (edge === Qt.RightEdge ? line : 0)
    rightPadding: VlStyle.frame.paddingX + (edge === Qt.LeftEdge ? line : 0)
    topPadding: VlStyle.frame.paddingY + (edge === Qt.BottomEdge ? line : 0)
    bottomPadding: VlStyle.frame.paddingY + (edge === Qt.TopEdge ? line : 0)

    enter: Transition { SmoothedAnimation { velocity: 5 } }
    exit: Transition { SmoothedAnimation { velocity: 5 } }

    // The rounded rectangle reaches past the edge by its radius, so only the corners away from the edge are round.
    background: Item {
        clip: true

        Rectangle {
            x: control.edge === Qt.LeftEdge ? -radius : 0
            y: control.edge === Qt.TopEdge ? -radius : 0
            width: parent.width + (control.horizontal ? radius : 0)
            height: parent.height + (control.horizontal ? 0 : radius)
            color: control.VlStyle.frame.color
            radius: control.VlStyle.frame.radius
        }

        // The line along the open side.
        Rectangle {
            width: control.horizontal ? control.line : parent.width
            height: control.horizontal ? parent.height : control.line
            x: control.edge === Qt.LeftEdge ? parent.width - width : 0
            y: control.edge === Qt.TopEdge ? parent.height - height : 0
            color: control.VlStyle.frame.borderColor
        }
    }

    T.Overlay.modal: Rectangle {
        color: control.VlStyle.track.color
    }
}
