// VL.Qt base style: MenuSeparator. No frame; Track = the line (its Thickness). Qt's menu sets the width. Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.MenuSeparator {
    id: control

    VlStyle.state: VlStyle.stateOf(control.enabled, false, false, false)

    implicitWidth: Math.max(implicitBackgroundWidth + leftInset + rightInset,
                            implicitContentWidth + leftPadding + rightPadding)
    implicitHeight: Math.max(implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding)

    padding: 0
    verticalPadding: 4

    contentItem: Rectangle {
        implicitWidth: 0
        implicitHeight: control.VlStyle.track.thickness
        color: control.VlStyle.track.color
        radius: control.VlStyle.track.radius
    }
}
