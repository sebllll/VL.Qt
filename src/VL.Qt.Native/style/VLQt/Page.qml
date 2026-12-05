// VL.Qt base style: Page. Frame = background behind header, content and footer. The children go into the content (a Group frame item, set by
// QtNative); the header and the footer are page slots (qml/elements/PageElement.qml), as wide as the page and as high as their frame. The page
// does not show its title. The padding is the style's unless the element sets vlqtPadding (PADDING pin, >= 0). Values from the attached VlStyle
// (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.Page {
    id: control

    property real vlqtPadding: -1

    VlStyle.state: VlStyle.stateOf(control.enabled, false, false, false)

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
                            implicitContentWidth + leftPadding + rightPadding,
                            implicitHeaderWidth, implicitFooterWidth)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding
                             + (implicitHeaderHeight > 0 ? implicitHeaderHeight + spacing : 0)
                             + (implicitFooterHeight > 0 ? implicitFooterHeight + spacing : 0))

    spacing: 0
    padding: 0
    leftPadding: vlqtPadding >= 0 ? vlqtPadding : VlStyle.frame.paddingX
    rightPadding: vlqtPadding >= 0 ? vlqtPadding : VlStyle.frame.paddingX
    topPadding: vlqtPadding >= 0 ? vlqtPadding : VlStyle.frame.paddingY
    bottomPadding: vlqtPadding >= 0 ? vlqtPadding : VlStyle.frame.paddingY

    background: Rectangle {
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.VlStyle.frame.borderWidth
    }
}
