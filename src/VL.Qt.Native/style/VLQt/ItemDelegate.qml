// VL.Qt base style: ItemDelegate. Frame = the row (tinted while highlighted), Text = label; the icon sits left of the text.
// Values from the attached VlStyle (see Button.qml). The state ranks like the sibling widgets; highlighted is drawn by DelegateBackground.
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.ItemDelegate {
    id: control

    VlStyle.state: VlStyle.stateOf(control.enabled, control.down, control.hovered, control.checked)

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
                            implicitContentWidth + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding)

    padding: 0
    leftPadding: VlStyle.frame.paddingX
    rightPadding: VlStyle.frame.paddingX
    topPadding: VlStyle.frame.paddingY
    bottomPadding: VlStyle.frame.paddingY
    spacing: Math.round(VlStyle.indicator.size * 0.5)
    font: VlStyle.text.font

    contentItem: DelegateContent {
        delegate: control
    }

    background: DelegateBackground {
        delegate: control
    }
}
