// VL.Qt base style: TabBar. Frame = background behind the tabs, Track = the line under the tabs (its Thickness). The tabs are
// the children (TabButton is the one meant for it); with AUTO_SIZE off Qt shares the bar's width among them. Values from the
// attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.TabBar {
    id: control

    VlStyle.state: VlStyle.stateOf(control.enabled, false, false, false)

    // Qt shares the bar's width equally among the tabs but sizes the bar to the sum of their implicit widths, so the widest label
    // would be elided: AUTO_SIZE needs count x widest tab. The binding reads itemAt(i).implicitWidth, so it follows every tab.
    readonly property real vlqtTabsWidth: {
        let widest = 0
        for (let i = 0; i < control.count; ++i) {
            const tab = control.itemAt(i)
            if (tab)
                widest = Math.max(widest, tab.implicitWidth)
        }
        return widest * control.count + control.spacing * Math.max(0, control.count - 1)
    }

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
                            vlqtTabsWidth + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding)

    padding: 0
    leftPadding: VlStyle.frame.paddingX
    rightPadding: VlStyle.frame.paddingX
    topPadding: VlStyle.frame.paddingY
    bottomPadding: VlStyle.frame.paddingY
    spacing: 0

    contentItem: ListView {
        model: control.contentModel
        currentIndex: control.currentIndex

        spacing: control.spacing
        orientation: ListView.Horizontal
        boundsBehavior: Flickable.StopAtBounds
        flickableDirection: Flickable.AutoFlickIfNeeded
        snapMode: ListView.SnapToItem

        highlightMoveDuration: 0
        highlightRangeMode: ListView.ApplyRange
        preferredHighlightBegin: 40
        preferredHighlightEnd: width - 40
    }

    background: Rectangle {
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.VlStyle.frame.borderWidth

        Rectangle {
            anchors.bottom: parent.bottom
            width: parent.width
            height: control.VlStyle.track.thickness
            color: control.VlStyle.track.color
        }
    }
}
