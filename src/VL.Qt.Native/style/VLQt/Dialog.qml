// VL.Qt base style: Dialog. Frame = the panel, the title (header) uses the text style of the dialog, Track = the dimming of the window while
// the dialog is modal. The buttons of the footer are drawn like Button with the style of the dialog (DialogButtonBox.qml). The element
// (qml/elements/DialogElement.qml) sets the parent. The VlStyle is attached to the Dialog itself. Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.Dialog {
    id: control

    VlStyle.state: VlStyle.stateOf(control.enabled, false, false, false)

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
                            implicitContentWidth + leftPadding + rightPadding,
                            implicitHeaderWidth,
                            implicitFooterWidth)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding
                             + (header && header.visible && implicitHeaderHeight > 0 ? implicitHeaderHeight + spacing : 0)
                             + (footer && implicitFooterHeight > 0 ? implicitFooterHeight + spacing : 0))

    padding: 0
    leftPadding: VlStyle.frame.paddingX
    rightPadding: VlStyle.frame.paddingX
    topPadding: VlStyle.frame.paddingY
    bottomPadding: VlStyle.frame.paddingY
    spacing: 0
    font: VlStyle.text.font

    background: Rectangle {
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.VlStyle.frame.borderWidth
    }

    header: Text {
        visible: control.title !== ""
        text: control.title
        font: control.font
        color: control.VlStyle.text.color
        elide: Text.ElideRight
        verticalAlignment: Text.AlignVCenter
        leftPadding: control.VlStyle.frame.paddingX
        rightPadding: control.VlStyle.frame.paddingX
        topPadding: control.VlStyle.frame.paddingY
        bottomPadding: control.VlStyle.frame.paddingY
    }

    // Always visible and zero high without buttons: Qt's footer does not take its place again when `visible` flips while the buttons are
    // replaced (a button swapped at run time then sticks out below the dialog).
    footer: DialogButtonBox {
        vlqtStyle: control.VlStyle
    }

    T.Overlay.modal: Rectangle {
        color: control.VlStyle.track.color
    }
}
