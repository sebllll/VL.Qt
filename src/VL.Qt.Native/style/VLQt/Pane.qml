// VL.Qt base style: Pane. Frame = background (a Pane has no border in this style). The children go into the content (a Group frame item, set
// by QtNative); the padding is the style's unless the element sets vlqtPadding (PADDING pin, >= 0). Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.Pane {
    id: control

    property real vlqtPadding: -1

    VlStyle.state: VlStyle.stateOf(control.enabled, false, false, false)

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
                            implicitContentWidth + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding)

    padding: 0
    leftPadding: vlqtPadding >= 0 ? vlqtPadding : VlStyle.frame.paddingX
    rightPadding: vlqtPadding >= 0 ? vlqtPadding : VlStyle.frame.paddingX
    topPadding: vlqtPadding >= 0 ? vlqtPadding : VlStyle.frame.paddingY
    bottomPadding: vlqtPadding >= 0 ? vlqtPadding : VlStyle.frame.paddingY

    background: Rectangle {
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
    }
}
