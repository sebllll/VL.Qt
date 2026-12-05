// VL.Qt base style: TabButton. Frame = background of the tab, Text = its label, Indicator = the mark under the current tab
// (its colour counts only while the tab is Checked = current; its height is the Track Thickness, the same as the line of the
// TabBar: Indicator Size is the edge of a handle or knob and would cover the label). The states: Disabled, Pressed, Hovered,
// Checked (the current tab). Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.TabButton {
    id: control

    VlStyle.state: VlStyle.stateOf(control.enabled, control.down, control.hovered, control.checked)

    // AUTO_SIZE: content + padding, at least the frame's minimum size.
    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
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

    contentItem: Text {
        text: control.text
        font: control.font
        color: control.VlStyle.text.color
        horizontalAlignment: Text.AlignHCenter
        verticalAlignment: Text.AlignVCenter
        elide: Text.ElideRight
    }

    background: Rectangle {
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.VlStyle.frame.borderWidth

        Rectangle {
            visible: control.checked
            anchors.bottom: parent.bottom
            width: parent.width
            height: control.VlStyle.track.thickness
            color: control.VlStyle.indicator.color
        }
    }
}
