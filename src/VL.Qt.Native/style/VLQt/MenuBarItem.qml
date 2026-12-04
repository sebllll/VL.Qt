// VL.Qt base style: MenuBarItem, the entry of a menu in the MenuBar (made by the delegate of MenuBar.qml, which gives it the VlStyle of the
// bar). Text = the title of its menu; the background is Track Fill while its menu is open, the Frame colour of the Hovered state while the
// pointer or the keys are on it, and none otherwise.
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.MenuBarItem {
    id: control

    readonly property bool open: control.menu && control.menu.visible

    VlStyle.state: VlStyle.stateOf(control.enabled, control.down, control.highlighted, false)

    implicitWidth: Math.max(implicitBackgroundWidth + leftInset + rightInset,
                            implicitContentWidth + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding)

    padding: 0
    leftPadding: VlStyle.frame.paddingX
    rightPadding: VlStyle.frame.paddingX
    topPadding: VlStyle.frame.paddingY
    bottomPadding: VlStyle.frame.paddingY
    spacing: 0
    font: VlStyle.text.font

    // A disabled menu greys its entry out.
    enabled: control.menu ? control.menu.enabled : true

    contentItem: Text {
        text: control.text
        font: control.font
        color: control.VlStyle.text.color
        horizontalAlignment: Text.AlignHCenter
        verticalAlignment: Text.AlignVCenter
        elide: Text.ElideRight
    }

    background: Rectangle {
        visible: control.open || control.highlighted || control.down
        color: control.open ? control.VlStyle.track.fillColor : control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
    }
}
