// VL.Qt base style: PageIndicator. Frame = background (padding area), one dot per page: Indicator = size, radius and
// border of each dot and the colour of the current one, Track = the colour of the others. The dots sit in the middle
// of the padding area. dotPressed (set by the element while a click is held) gives the Pressed state of the frame and of the
// dot under the press only (it takes the Indicator colour of Pressed); the other dots keep their own state. dotIndexAt finds
// the dot under a point of the control (-1 in a gap or outside). Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.PageIndicator {
    id: control

    property bool dotPressed: false
    // The dot a held press started on, -1 if none or in a gap.
    readonly property int pressedDot: dotPressed ? dotIndexAt(press.point.pressPosition.x, press.point.pressPosition.y) : -1

    // Passive: only reads where the press began, the element's TapHandler does the tap.
    PointHandler {
        id: press
    }

    function dotIndexAt(x, y) {
        const p = row.mapFromItem(control, x, y)
        const dot = row.childAt(p.x, p.y)
        return dot ? dot.index : -1
    }

    VlStyle.state: VlStyle.stateOf(control.enabled, control.dotPressed, false, false)

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitContentWidth + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitContentHeight + topPadding + bottomPadding)

    padding: 0
    leftPadding: VlStyle.frame.paddingX
    rightPadding: VlStyle.frame.paddingX
    topPadding: VlStyle.frame.paddingY
    bottomPadding: VlStyle.frame.paddingY
    spacing: VlStyle.indicator.size / 2

    // Each dot has a state of its own, so the Pressed colours reach only the dot under the press. They read
    // control.VlStyle.revision, so a changed table re-evaluates value().
    delegate: Rectangle {
        required property int index
        readonly property bool isPressed: index === control.pressedDot
        readonly property int vlState: control.VlStyle.stateOf(control.enabled, isPressed, false, false)

        implicitWidth: control.VlStyle.indicator.size
        implicitHeight: control.VlStyle.indicator.size
        radius: (control.VlStyle.revision, control.VlStyle.value(VlStyle.IndicatorRadius, vlState))
        color: (control.VlStyle.revision, control.VlStyle.value(
            isPressed || index === control.currentIndex ? VlStyle.IndicatorColor : VlStyle.TrackColor, vlState))
        border.color: (control.VlStyle.revision, control.VlStyle.value(VlStyle.BorderColor, vlState))
        border.width: (control.VlStyle.revision, control.VlStyle.value(VlStyle.IndicatorBorderWidth, vlState))
    }

    contentItem: Item {
        implicitWidth: row.implicitWidth
        implicitHeight: row.implicitHeight

        Row {
            id: row
            anchors.centerIn: parent
            spacing: control.spacing

            Repeater {
                model: control.count
                delegate: control.delegate
            }
        }
    }

    background: Rectangle {
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.VlStyle.frame.borderWidth
    }
}
