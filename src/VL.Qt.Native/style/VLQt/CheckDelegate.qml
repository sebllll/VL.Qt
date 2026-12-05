// VL.Qt base style: CheckDelegate. Frame = the row, Text = label, the box on the right = Track (like CheckBox), the check mark = Indicator.
// Values from the attached VlStyle (see Button.qml). The state ranks like the sibling widgets; highlighted is drawn by DelegateBackground.
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.CheckDelegate {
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
    spacing: Math.round(VlStyle.indicator.size * 0.5)
    font: VlStyle.text.font

    // The box sits on the right, centred vertically.
    indicator: Rectangle {
        x: control.width - control.rightPadding - width
        y: control.topPadding + (control.availableHeight - height) / 2
        implicitWidth: control.VlStyle.indicator.size
        implicitHeight: control.VlStyle.indicator.size
        color: control.VlStyle.track.color
        radius: control.VlStyle.indicator.radius
        border.color: control.VlStyle.indicator.borderColor
        border.width: control.VlStyle.indicator.borderWidth

        // Check mark: an L (right and bottom bar) turned by 45 degrees, as in CheckBox.qml.
        Item {
            readonly property real thickness: Math.max(1.5, parent.width * 0.12)
            width: parent.width * 0.3
            height: parent.width * 0.55
            x: (parent.width - width) / 2
            y: (parent.height - height) / 2 - parent.height * 0.08
            rotation: 45
            visible: control.checkState === Qt.Checked

            Rectangle {
                x: parent.width - parent.thickness
                width: parent.thickness
                height: parent.height
                color: control.VlStyle.indicator.color
            }
            Rectangle {
                y: parent.height - parent.thickness
                width: parent.width
                height: parent.thickness
                color: control.VlStyle.indicator.color
            }
        }
    }

    contentItem: DelegateContent {
        delegate: control
        reserved: control.indicator.width + control.spacing
    }

    background: DelegateBackground {
        delegate: control
    }
}
