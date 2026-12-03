// VL.Qt base style: Menu. Frame = the panel; the items are Qt's: MenuItem and MenuSeparator elements, and the entries of the submenus, which are
// MenuItems drawn with the VlStyle of the menu (VlStyle.source). The element (qml/elements/MenuElement.qml) sets the parent of a menu of its own.
// The VlStyle is attached to the Menu itself. Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Templates as T
import VLQt.Style

T.Menu {
    id: control

    VlStyle.state: VlStyle.stateOf(control.enabled, false, false, false)

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
                            itemsWidth() + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             implicitContentHeight + topPadding + bottomPadding)

    // Qt's menu takes its width from the background only: the width of the widest item is read here (a binding on it follows the count and
    // the implicit width of every item).
    function itemsWidth() {
        let w = 0
        for (let i = 0; i < count; ++i) {
            const item = itemAt(i)
            if (item)
                w = Math.max(w, item.implicitWidth)
        }
        return w
    }

    padding: 0
    leftPadding: VlStyle.frame.paddingX
    rightPadding: VlStyle.frame.paddingX
    topPadding: VlStyle.frame.paddingY
    bottomPadding: VlStyle.frame.paddingY
    margins: 0
    overlap: 1
    font: VlStyle.text.font

    // Only the entries of submenus come from here (Qt makes them from the delegate); a submenu that is disabled greys its entry out.
    delegate: MenuItem {
        VlStyle.source: control.VlStyle
        enabled: subMenu ? subMenu.enabled : true
    }

    contentItem: ListView {
        implicitHeight: contentHeight
        model: control.contentModel
        interactive: Window.window ? contentHeight + control.topPadding + control.bottomPadding > control.height : false
        clip: true
        currentIndex: control.currentIndex
    }

    // No enter or exit animation: the menu is there when it opens and gone when it closes.
    background: Rectangle {
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.VlStyle.frame.borderWidth
    }
}
