// VL.Qt base style: MenuItem. Frame = background of the item (its border shows only while the item is highlighted), Text = its label,
// Indicator = the check mark of a checkable item and the arrow of a submenu entry. The states: Disabled, Pressed, Hovered (the highlighted
// item: pointer or keys), Checked. The width is Qt's menu's. Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.MenuItem {
    id: control

    VlStyle.state: VlStyle.stateOf(control.enabled, control.down, control.highlighted, control.checked)

    // The room of the check mark (checkable item) and of the arrow (submenu entry): the indicator's size and a gap.
    readonly property real markSpace: VlStyle.indicator.size + VlStyle.frame.paddingX

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
                            implicitContentWidth + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding)

    padding: 0
    leftPadding: VlStyle.frame.paddingX + (checkable ? markSpace : 0)
    rightPadding: VlStyle.frame.paddingX + (subMenu ? markSpace : 0)
    topPadding: VlStyle.frame.paddingY
    bottomPadding: VlStyle.frame.paddingY
    spacing: 0
    font: VlStyle.text.font

    contentItem: Text {
        text: control.text
        font: control.font
        color: control.VlStyle.text.color
        horizontalAlignment: Text.AlignLeft
        verticalAlignment: Text.AlignVCenter
        elide: Text.ElideRight
    }

    // Check mark: an L (right and bottom bar) turned by 45 degrees.
    indicator: Item {
        x: control.VlStyle.frame.paddingX
        y: control.topPadding + (control.availableHeight - height) / 2
        implicitWidth: control.VlStyle.indicator.size
        implicitHeight: control.VlStyle.indicator.size
        visible: control.checkable && control.checked

        Item {
            readonly property real thickness: Math.max(1.5, parent.width * 0.12)
            width: parent.width * 0.3
            height: parent.width * 0.55
            x: (parent.width - width) / 2
            y: (parent.height - height) / 2 - parent.height * 0.08
            rotation: 45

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

    // Arrow of a submenu entry: a chevron, the top and right edge of a square turned by 45 degrees.
    arrow: Item {
        x: control.width - control.VlStyle.frame.paddingX - width
        y: control.topPadding + (control.availableHeight - height) / 2
        implicitWidth: control.VlStyle.indicator.size
        implicitHeight: control.VlStyle.indicator.size
        visible: control.subMenu

        Item {
            readonly property real thickness: Math.max(1.5, parent.width * 0.12)
            width: parent.width * 0.4
            height: width
            x: (parent.width - width) / 2 - width * 0.2
            y: (parent.height - height) / 2
            rotation: 45

            Rectangle {
                width: parent.width
                height: parent.thickness
                color: control.VlStyle.indicator.color
            }
            Rectangle {
                x: parent.width - parent.thickness
                width: parent.thickness
                height: parent.height
                color: control.VlStyle.indicator.color
            }
        }
    }

    background: Rectangle {
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.highlighted || control.down ? control.VlStyle.frame.borderWidth : 0
    }
}
