// VL.Qt base style: StackView. Frame = background behind the pages (the frame colour of the base style). AUTO_SIZE: the size of the
// page on top. The transitions are Qt's own slide (Basic style). Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.StackView {
    id: control

    VlStyle.state: VlStyle.stateOf(control.enabled, false, false, false)

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
                            (currentItem ? currentItem.implicitWidth : 0) + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             (currentItem ? currentItem.implicitHeight : 0) + topPadding + bottomPadding)

    padding: 0
    leftPadding: VlStyle.frame.paddingX
    rightPadding: VlStyle.frame.paddingX
    topPadding: VlStyle.frame.paddingY
    bottomPadding: VlStyle.frame.paddingY

    popEnter: Transition {
        XAnimator { from: -control.width; to: 0; duration: 400; easing.type: Easing.OutCubic }
    }
    popExit: Transition {
        XAnimator { from: 0; to: control.width; duration: 400; easing.type: Easing.OutCubic }
    }
    pushEnter: Transition {
        XAnimator { from: control.width; to: 0; duration: 400; easing.type: Easing.OutCubic }
    }
    pushExit: Transition {
        XAnimator { from: 0; to: -control.width; duration: 400; easing.type: Easing.OutCubic }
    }
    replaceEnter: Transition {
        XAnimator { from: control.width; to: 0; duration: 400; easing.type: Easing.OutCubic }
    }
    replaceExit: Transition {
        XAnimator { from: 0; to: -control.width; duration: 400; easing.type: Easing.OutCubic }
    }

    background: Rectangle {
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.VlStyle.frame.borderWidth
    }
}
