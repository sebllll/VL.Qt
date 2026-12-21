// VL.Qt base style: SwipeDelegate. Frame = the row, Text = label, the actions behind the row: Track Fill (DelegateAction.qml) with the
// label in the Indicator color. Values from the attached VlStyle (see Button.qml). leftAction / rightAction are the labels the element
// sets (type_controls.cpp "Delegates"); an empty label has no action, so that side cannot be swiped. Swiping right shows the left action.
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.SwipeDelegate {
    id: control

    property string leftAction: ""
    property string rightAction: ""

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

    swipe.left: control.leftAction !== "" ? leftComponent : null
    swipe.right: control.rightAction !== "" ? rightComponent : null
    swipe.transition: Transition {
        SmoothedAnimation { velocity: 3; easing.type: Easing.InOutCubic }
    }

    Component {
        id: leftComponent
        DelegateAction {
            delegate: control
            text: control.leftAction
            anchors.left: parent.left
        }
    }

    Component {
        id: rightComponent
        DelegateAction {
            delegate: control
            text: control.rightAction
            anchors.right: parent.right
        }
    }

    contentItem: DelegateContent {
        delegate: control
    }

    background: DelegateBackground {
        delegate: control
    }
}
