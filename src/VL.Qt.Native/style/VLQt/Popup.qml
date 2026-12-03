// VL.Qt base style: Popup. Frame = the panel, Track = the dimming of the window while the popup is modal (a modeless popup never dims). The
// element (qml/elements/PopupElement.qml) sets the parent, so there is no Overlay.overlay parent here. The VlStyle is attached to the Popup
// itself. Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.Popup {
    id: control

    VlStyle.state: VlStyle.stateOf(control.enabled, false, false, false)

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
                            implicitContentWidth + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding)

    padding: 0
    leftPadding: VlStyle.frame.paddingX
    rightPadding: VlStyle.frame.paddingX
    topPadding: VlStyle.frame.paddingY
    bottomPadding: VlStyle.frame.paddingY
    font: VlStyle.text.font

    // No enter or exit animation: the popup is there when it opens and gone when it closes.
    background: Rectangle {
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.VlStyle.frame.borderWidth
    }

    T.Overlay.modal: Rectangle {
        color: control.VlStyle.track.color
    }
}
