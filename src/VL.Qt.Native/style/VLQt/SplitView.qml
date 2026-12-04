// VL.Qt base style: SplitView. Frame = background behind the panes, Indicator = the handle between two panes (Track Thickness wide), "Pressed" =
// a handle is being dragged. The panes fill the view (no padding). The panes are page slots made by qml/elements/SplitViewElement.qml.
// AUTO_SIZE: the panes' implicit sizes in a line. Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.SplitView {
    id: control

    VlStyle.state: VlStyle.stateOf(control.enabled, control.resizing, false, false)

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
                            implicitContentWidth + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding)

    // No padding: Qt places the handles without it, so the panes fill the view.
    padding: 0

    handle: Rectangle {
        implicitWidth: control.orientation === Qt.Horizontal ? Math.max(2, control.VlStyle.track.thickness) : control.width
        implicitHeight: control.orientation === Qt.Horizontal ? control.height : Math.max(2, control.VlStyle.track.thickness)
        color: control.VlStyle.indicator.color
    }

    background: Rectangle {
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.VlStyle.frame.borderWidth
    }
}
