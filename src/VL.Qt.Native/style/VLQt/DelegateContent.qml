// VL.Qt base style: the content of the four delegates (ItemDelegate, CheckDelegate, RadioDelegate, SwitchDelegate): the icon, when
// one is set, and the text, left aligned. QtNative puts the icon item (an image resource, type_controls.cpp "Delegates") into iconHost,
// which is visible only while the delegate has an icon. `reserved` is the room the indicator on the right takes.
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

Item {
    id: root

    required property T.AbstractButton delegate
    property real reserved: 0
    readonly property alias iconHost: iconHost

    implicitWidth: (iconHost.visible ? iconHost.width + delegate.spacing : 0) + label.implicitWidth + reserved
    implicitHeight: Math.max(label.implicitHeight, iconHost.visible ? iconHost.height : 0)

    // The icon is a square, 1.5 times the text size, at least 16.
    Item {
        id: iconHost
        objectName: "vlqtIconHost"
        visible: false
        width: Math.max(16, Math.round(root.delegate.font.pixelSize * 1.5))
        height: width
        anchors.verticalCenter: parent.verticalCenter
    }

    Text {
        id: label
        x: iconHost.visible ? iconHost.width + root.delegate.spacing : 0
        width: Math.max(0, parent.width - x - root.reserved)
        height: parent.height
        text: root.delegate.text
        font: root.delegate.font
        color: root.delegate.VlStyle.text.color
        horizontalAlignment: Text.AlignLeft
        verticalAlignment: Text.AlignVCenter
        elide: Text.ElideRight
    }
}
