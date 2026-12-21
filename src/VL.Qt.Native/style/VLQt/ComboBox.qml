// VL.Qt base style: ComboBox (not editable). Frame = box, Text = the current entry and the entries of the popup,
// Indicator = the arrow (a triangle, Indicator colour) at the right, Track fill colour = the highlighted entry of the
// popup. "Pressed" state = the popup is open. The popup takes the frame of the box. Values from the attached VlStyle (see
// Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.ComboBox {
    id: control

    // The arrow is a triangle of the indicator size, with the frame padding on both sides.
    readonly property real arrowSize: VlStyle.indicator.size
    // AUTO_SIZE: the width follows the widest entry (the model is a string list), not the current one. Qt's own
    // implicitContentWidthPolicy: WidestText measures an empty model when the element sets ITEMS after it is created.
    readonly property real widestItem: {
        let w = 0
        const items = control.model
        if (items && items.length !== undefined)
            for (let i = 0; i < items.length; ++i)
                w = Math.max(w, metrics.advanceWidth(String(items[i])))
        return w
    }

    VlStyle.state: VlStyle.stateOf(control.enabled, control.down || control.popup.visible, control.hovered, false)

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
                            Math.max(implicitContentWidth, widestItem) + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding)

    padding: 0
    leftPadding: VlStyle.frame.paddingX
    rightPadding: VlStyle.frame.paddingX + arrowSize + VlStyle.frame.paddingX
    topPadding: VlStyle.frame.paddingY
    bottomPadding: VlStyle.frame.paddingY
    spacing: 0
    font: VlStyle.text.font

    FontMetrics {
        id: metrics
        font: control.font
    }

    delegate: T.ItemDelegate {
        id: item
        required property var model
        required property int index

        width: ListView.view.width
        implicitHeight: Math.max(control.implicitHeight, implicitContentHeight + topPadding + bottomPadding)
        leftPadding: control.VlStyle.frame.paddingX
        rightPadding: control.VlStyle.frame.paddingX
        topPadding: control.VlStyle.frame.paddingY
        bottomPadding: control.VlStyle.frame.paddingY
        text: control.textAt(index)
        font: control.font
        highlighted: control.highlightedIndex === index
        hoverEnabled: control.hoverEnabled

        contentItem: Text {
            text: item.text
            font: item.font
            color: control.VlStyle.text.color
            verticalAlignment: Text.AlignVCenter
            elide: Text.ElideRight
        }

        background: Rectangle {
            visible: item.highlighted
            color: control.VlStyle.track.fillColor
        }
    }

    indicator: Item {
        x: control.width - width - control.VlStyle.frame.paddingX
        y: control.topPadding + (control.availableHeight - height) / 2
        width: control.arrowSize
        height: control.arrowSize / 2
        clip: true

        // The lower half of a diamond: a triangle pointing down.
        Rectangle {
            x: (parent.width - width) / 2
            y: -height / 2
            width: parent.width / Math.SQRT2
            height: width
            rotation: 45
            color: control.VlStyle.indicator.color
        }
    }

    contentItem: Text {
        text: control.displayText
        font: control.font
        color: control.VlStyle.text.color
        verticalAlignment: Text.AlignVCenter
        elide: Text.ElideRight
    }

    background: Rectangle {
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.VlStyle.frame.borderWidth
    }

    popup: T.Popup {
        y: control.height
        width: control.width
        height: Math.min(contentItem.implicitHeight, control.Window.height - topMargin - bottomMargin)
        topMargin: 6
        bottomMargin: 6
        padding: 0
        font: control.font

        contentItem: ListView {
            clip: true
            implicitHeight: contentHeight
            model: control.delegateModel
            currentIndex: control.highlightedIndex
            highlightMoveDuration: 0
        }

        background: Rectangle {
            color: control.VlStyle.frame.color
            radius: control.VlStyle.frame.radius
            border.color: control.VlStyle.frame.borderColor
            border.width: control.VlStyle.frame.borderWidth
        }
    }
}
