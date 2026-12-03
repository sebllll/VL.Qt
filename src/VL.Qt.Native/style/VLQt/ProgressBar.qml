// VL.Qt base style: ProgressBar. Frame = background (padding area), Track = the groove (Thickness, Radius) with
// TrackFill = the part up to the value; indeterminate: a segment of TrackFill that moves along the groove.
// Values from the attached VlStyle (see Button.qml). The state is never Pressed (display only).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.ProgressBar {
    id: control

    VlStyle.state: VlStyle.stateOf(control.enabled, false, false, false)

    // AUTO_SIZE: along the bar 8 indicator sizes, across the groove plus padding.
    implicitWidth: Math.max(VlStyle.frame.minWidth, 8 * VlStyle.indicator.size + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, VlStyle.track.thickness + topPadding + bottomPadding)

    padding: 0
    leftPadding: VlStyle.frame.paddingX
    rightPadding: VlStyle.frame.paddingX
    topPadding: VlStyle.frame.paddingY
    bottomPadding: VlStyle.frame.paddingY

    background: Rectangle {
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.VlStyle.frame.borderWidth
    }

    contentItem: Item {
        Rectangle {
            id: groove
            y: (parent.height - height) / 2
            width: parent.width
            height: control.VlStyle.track.thickness
            radius: control.VlStyle.track.radius
            color: control.VlStyle.track.color
            clip: true

            Rectangle {
                visible: !control.indeterminate
                width: control.position * parent.width
                height: parent.height
                radius: control.VlStyle.track.radius
                color: control.VlStyle.track.fillColor
            }

            // The segment runs in from the left edge and out at the right one.
            Rectangle {
                id: segment
                visible: control.indeterminate
                width: parent.width * 0.3
                height: parent.height
                radius: control.VlStyle.track.radius
                color: control.VlStyle.track.fillColor

                XAnimator on x {
                    running: control.indeterminate && control.visible
                    from: -segment.width
                    to: groove.width
                    duration: 1400
                    loops: Animation.Infinite
                }
            }
        }
    }
}
