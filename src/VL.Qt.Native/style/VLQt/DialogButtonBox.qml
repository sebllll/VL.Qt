// VL.Qt base style: DialogButtonBox, the footer of the Dialog. The buttons are VLQt Buttons that follow the VlStyle of the dialog
// (vlqtStyle, set by Dialog.qml): a table written by SET_STYLE reaches the bar's own VlStyle objects through VlStyle.source. Without a
// dialog of VL.Qt (the bar of a dialog Qt Quick draws for a system dialog) the buttons follow the bar's own VlStyle, which the style scope
// of that dialog sets (vl_style.h). The bar itself draws nothing.
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.DialogButtonBox {
    id: control

    // The VlStyle of the dialog the bar belongs to.
    property var vlqtStyle: control.VlStyle

    implicitWidth: Math.max(implicitBackgroundWidth + leftInset + rightInset,
                            implicitContentWidth + leftPadding + rightPadding)
    implicitHeight: count === 0 ? 0 : Math.max(implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding)
    contentWidth: (contentItem as ListView)?.contentWidth

    spacing: 8
    padding: 8
    alignment: Qt.AlignRight

    delegate: Button {
        VlStyle.source: control.vlqtStyle
    }

    contentItem: ListView {
        implicitWidth: contentWidth
        model: control.contentModel
        spacing: control.spacing
        orientation: ListView.Horizontal
        boundsBehavior: Flickable.StopAtBounds
        snapMode: ListView.SnapToItem
    }
}
