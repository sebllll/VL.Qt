// VL.Qt base style: Dial. Frame = background (padding area), Track = the ring (Thickness; Radius is not used) with
// TrackFill = the part from the start up to the value, Indicator = the knob that sits on the ring at the value.
// The ring spans the dial's start to end angle (Qt: 0 = up, clockwise), the diameter is the shorter side inside the
// padding. Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Shapes
import QtQuick.Templates as T
import VLQt.Style

T.Dial {
    id: control

    // Centre and ring of the dial, from the area left by the padding; the ring's centre line keeps the knob inside.
    readonly property real cx: leftPadding + availableWidth / 2
    readonly property real cy: topPadding + availableHeight / 2
    readonly property real ringRadius: Math.max(0, Math.min(availableWidth, availableHeight) / 2
                                                   - Math.max(VlStyle.track.thickness, VlStyle.indicator.size) / 2)

    VlStyle.state: VlStyle.stateOf(control.enabled, control.pressed, control.hovered, false)

    // AUTO_SIZE: a square of 6 knob sizes plus the padding.
    implicitWidth: Math.max(VlStyle.frame.minWidth, 6 * VlStyle.indicator.size + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, 6 * VlStyle.indicator.size + topPadding + bottomPadding)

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

        // PathAngleArc counts from east, clockwise; the dial from north, so its angles are shifted by 90 degrees.
        Shape {
            anchors.fill: parent
            preferredRendererType: Shape.CurveRenderer

            ShapePath {
                fillColor: "transparent"
                strokeColor: control.VlStyle.track.color
                strokeWidth: control.VlStyle.track.thickness
                capStyle: ShapePath.RoundCap
                PathAngleArc {
                    centerX: control.cx
                    centerY: control.cy
                    radiusX: control.ringRadius
                    radiusY: control.ringRadius
                    startAngle: control.startAngle - 90
                    sweepAngle: control.endAngle - control.startAngle
                }
            }

            ShapePath {
                fillColor: "transparent"
                strokeColor: control.VlStyle.track.fillColor
                strokeWidth: control.VlStyle.track.thickness
                capStyle: ShapePath.RoundCap
                PathAngleArc {
                    centerX: control.cx
                    centerY: control.cy
                    radiusX: control.ringRadius
                    radiusY: control.ringRadius
                    startAngle: control.startAngle - 90
                    sweepAngle: Math.max(0.01, control.angle - control.startAngle)
                }
            }
        }
    }

    handle: Rectangle {
        readonly property real radians: control.angle * Math.PI / 180
        x: control.cx + Math.sin(radians) * control.ringRadius - width / 2
        y: control.cy - Math.cos(radians) * control.ringRadius - height / 2
        implicitWidth: control.VlStyle.indicator.size
        implicitHeight: control.VlStyle.indicator.size
        color: control.VlStyle.indicator.color
        radius: control.VlStyle.indicator.radius
        border.color: control.VlStyle.indicator.borderColor
        border.width: control.VlStyle.indicator.borderWidth
    }
}
