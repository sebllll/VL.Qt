// VL.Qt base style: ToolSeparator. No frame; Track = the line (its Thickness), 30 long by default. Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.ToolSeparator {
    id: control

    VlStyle.state: VlStyle.stateOf(control.enabled, false, false, false)

    implicitWidth: Math.max(implicitBackgroundWidth + leftInset + rightInset,
                            implicitContentWidth + leftPadding + rightPadding)
    implicitHeight: Math.max(implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding)

    padding: vertical ? 6 : 0
    verticalPadding: vertical ? 0 : 6

    contentItem: Rectangle {
        implicitWidth: control.vertical ? control.VlStyle.track.thickness : 30
        implicitHeight: control.vertical ? 30 : control.VlStyle.track.thickness
        color: control.VlStyle.track.color
        radius: control.VlStyle.track.radius
    }
}
