// VL.Qt base style: PageIndicator. Frame = background (padding area), one dot per page: Indicator = size, radius and
// border of each dot and the colour of the current one, Track = the colour of the others. The dots sit in the middle
// of the padding area. dotPressed (set by the element while a click is held) gives the Pressed state; dotIndexAt finds the
// dot under a point of the control (-1 in a gap or outside). Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.PageIndicator {
    id: control

    property bool dotPressed: false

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

    delegate: Rectangle {
        required property int index

        implicitWidth: control.VlStyle.indicator.size
        implicitHeight: control.VlStyle.indicator.size
        radius: control.VlStyle.indicator.radius
        color: index === control.currentIndex ? control.VlStyle.indicator.color : control.VlStyle.track.color
        border.color: control.VlStyle.indicator.borderColor
        border.width: control.VlStyle.indicator.borderWidth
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
