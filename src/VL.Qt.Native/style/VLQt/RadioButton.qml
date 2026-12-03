// VL.Qt base style: RadioButton. Frame = background (padding area), Track = the circle, Indicator = the dot (shown
// while checked; half the circle), Text = label. Like the CheckBox the circle sits left, or centred in larger bounds
// without a label. Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.RadioButton {
    id: control

    VlStyle.state: VlStyle.stateOf(control.enabled, control.down, control.hovered, control.checked)

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
                            implicitContentWidth + leftPadding + rightPadding,
                            implicitIndicatorWidth + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding,
                             implicitIndicatorHeight + topPadding + bottomPadding)

    padding: 0
    leftPadding: VlStyle.frame.paddingX
    rightPadding: VlStyle.frame.paddingX
    topPadding: VlStyle.frame.paddingY
    bottomPadding: VlStyle.frame.paddingY
    spacing: text ? Math.round(VlStyle.indicator.size * 0.5) : 0
    font: VlStyle.text.font

    indicator: Rectangle {
        x: control.text ? control.leftPadding : control.leftPadding + (control.availableWidth - width) / 2
        y: control.topPadding + (control.availableHeight - height) / 2
        implicitWidth: control.VlStyle.indicator.size
        implicitHeight: control.VlStyle.indicator.size
        radius: width / 2
        color: control.VlStyle.track.color
        border.color: control.VlStyle.indicator.borderColor
        border.width: control.VlStyle.indicator.borderWidth

        Rectangle {
            anchors.centerIn: parent
            width: parent.width / 2
            height: width
            radius: width / 2
            color: control.VlStyle.indicator.color
            visible: control.checked
        }
    }

    contentItem: Text {
        leftPadding: control.text ? control.indicator.width + control.spacing : 0
        text: control.text
        font: control.font
        color: control.VlStyle.text.color
        verticalAlignment: Text.AlignVCenter
        elide: Text.ElideRight
    }

    background: Rectangle {
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.VlStyle.frame.borderWidth
    }
}
