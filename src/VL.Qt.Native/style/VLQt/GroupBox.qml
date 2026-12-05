// VL.Qt base style: GroupBox. Frame = background and border below the title; the title uses the text style of the box and takes its place above
// the content only while it is not empty. The children go into the content (a Group frame item, set by QtNative); the padding is the style's
// unless the element sets vlqtPadding (PADDING pin, >= 0). Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.GroupBox {
    id: control

    property real vlqtPadding: -1

    VlStyle.state: VlStyle.stateOf(control.enabled, false, false, false)

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
                            implicitContentWidth + leftPadding + rightPadding,
                            implicitLabelWidth + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding)

    spacing: 6
    padding: 0
    leftPadding: vlqtPadding >= 0 ? vlqtPadding : VlStyle.frame.paddingX
    rightPadding: vlqtPadding >= 0 ? vlqtPadding : VlStyle.frame.paddingX
    bottomPadding: vlqtPadding >= 0 ? vlqtPadding : VlStyle.frame.paddingY
    topPadding: (vlqtPadding >= 0 ? vlqtPadding : VlStyle.frame.paddingY) + (implicitLabelWidth > 0 ? implicitLabelHeight + spacing : 0)
    font: VlStyle.text.font

    label: Text {
        x: control.leftPadding
        width: control.availableWidth
        text: control.title
        font: control.font
        color: control.VlStyle.text.color
        elide: Text.ElideRight
        verticalAlignment: Text.AlignVCenter
    }

    background: Rectangle {
        y: control.topPadding - control.bottomPadding
        width: parent.width
        height: parent.height - control.topPadding + control.bottomPadding
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.VlStyle.frame.borderWidth
    }
}
