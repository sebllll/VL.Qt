// VL.Qt base style: RoundButton. Like Button (Frame + Text), but the frame is round: radius = half the shorter side
// (a circle for a square size, a pill for a wide one); Frame.Radius is not used. Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.RoundButton {
    id: control

    VlStyle.state: VlStyle.stateOf(control.enabled, control.down, control.hovered, control.checked)

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
                            implicitContentWidth + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding)

    padding: 0
    leftPadding: VlStyle.frame.paddingX
    rightPadding: VlStyle.frame.paddingX
    topPadding: VlStyle.frame.paddingY
    bottomPadding: VlStyle.frame.paddingY
    spacing: 0
    font: VlStyle.text.font
    radius: Math.min(width, height) / 2

    contentItem: Text {
        text: control.text
        font: control.font
        color: control.VlStyle.text.color
        horizontalAlignment: Text.AlignHCenter
        verticalAlignment: Text.AlignVCenter
        elide: Text.ElideRight
    }

    background: Rectangle {
        color: control.VlStyle.frame.color
        radius: control.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.VlStyle.frame.borderWidth
    }
}
