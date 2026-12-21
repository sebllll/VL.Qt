// VL.Qt base style: BusyIndicator. Frame = background (padding area), Track = the ring (Thickness; Radius is not used)
// with TrackFill = the arc that turns around it. Not running: frame and ring are hidden, the item keeps its size.
// Values from the attached VlStyle (see Button.qml). The state is never Pressed (display only).
import QtQuick
import QtQuick.Shapes
import QtQuick.Templates as T
import VLQt.Style

T.BusyIndicator {
    id: control

    VlStyle.state: VlStyle.stateOf(control.enabled, false, false, false)

    // AUTO_SIZE: a square of 2 indicator sizes plus the padding.
    implicitWidth: Math.max(VlStyle.frame.minWidth, 2 * VlStyle.indicator.size + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, 2 * VlStyle.indicator.size + topPadding + bottomPadding)

    padding: 0
    leftPadding: VlStyle.frame.paddingX
    rightPadding: VlStyle.frame.paddingX
    topPadding: VlStyle.frame.paddingY
    bottomPadding: VlStyle.frame.paddingY

    background: Rectangle {
        visible: control.running
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.VlStyle.frame.borderWidth
    }

    contentItem: Item {
        id: ring
        visible: control.running
        readonly property real arcRadius: Math.max(0, Math.min(width, height) / 2 - control.VlStyle.track.thickness / 2)

        Shape {
            anchors.fill: parent
            preferredRendererType: Shape.CurveRenderer

            ShapePath {
                fillColor: "transparent"
                strokeColor: control.VlStyle.track.color
                strokeWidth: control.VlStyle.track.thickness
                PathAngleArc {
                    centerX: ring.width / 2
                    centerY: ring.height / 2
                    radiusX: ring.arcRadius
                    radiusY: ring.arcRadius
                    startAngle: 0
                    sweepAngle: 360
                }
            }
        }

        Item {
            anchors.fill: parent

            RotationAnimator on rotation {
                running: control.running && control.visible
                from: 0
                to: 360
                duration: 1000
                loops: Animation.Infinite
            }

            Shape {
                anchors.fill: parent
                preferredRendererType: Shape.CurveRenderer

                ShapePath {
                    fillColor: "transparent"
                    strokeColor: control.VlStyle.track.fillColor
                    strokeWidth: control.VlStyle.track.thickness
                    capStyle: ShapePath.RoundCap
                    PathAngleArc {
                        centerX: ring.width / 2
                        centerY: ring.height / 2
                        radiusX: ring.arcRadius
                        radiusY: ring.arcRadius
                        startAngle: -90
                        sweepAngle: 100
                    }
                }
            }
        }
    }
}
