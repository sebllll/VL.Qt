// VL.Qt base style: SwitchDelegate. Frame = the row, Text = label, the lane on the right = Track (TrackFill while on), the knob = Indicator.
// Values from the attached VlStyle (see Button.qml). The state ranks like the sibling widgets; highlighted is drawn by DelegateBackground.
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.SwitchDelegate {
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

    // The lane sits on the right, centred vertically: Track colour off, TrackFill on; the knob is the Indicator (as in Switch.qml).
    indicator: Rectangle {
        x: control.width - control.rightPadding - width
        y: control.topPadding + (control.availableHeight - height) / 2
        implicitWidth: 2 * control.VlStyle.indicator.size
        implicitHeight: control.VlStyle.indicator.size
        radius: control.VlStyle.track.radius
        color: control.checked ? control.VlStyle.track.fillColor : control.VlStyle.track.color

        Rectangle {
            x: Math.max(0, Math.min(parent.width - width, control.visualPosition * parent.width - width / 2))
            width: control.VlStyle.indicator.size
            height: control.VlStyle.indicator.size
            radius: control.VlStyle.indicator.radius
            color: control.VlStyle.indicator.color
            border.color: control.VlStyle.indicator.borderColor
            border.width: control.VlStyle.indicator.borderWidth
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
