#include "elements/element_types.h"
#include "elements/elements.h"
#include "elements/geometry.h"

#include <QtQuick/QQuickItem>

#include <string>
#include <utility>
#include <vector>

namespace vlqt {

// The popup widgets Popup and Dialog (protocol.md "Popup"); the ToolTip handler is an input handler (scene/handlers.cpp).
//
// Both are hosts like the Drawer (type_navigation.cpp: the overlay functions): the element's item stays in the tree, the QML of the type
// (qml/elements/PopupElement.qml, DialogElement.qml) has a QML popup under the window's content item whose contentItem is a Group frame item
// that the children go into. What is different from the Drawer:
//   Popup   the host item is at the place of the element and has the size of the popup (SIZE and AUTO_SIZE apply to the popup and the host).
//           The popup stands at the host's top left in the window and follows it.
//   Dialog  the host item is empty (as the Drawer's); the dialog is centered in the window. SIZE and AUTO_SIZE apply to the dialog.
// SET VALUE opens and closes through the element's QML and never echoes; EVENT_VALUE (false) and EVENT_DIALOG come from the QML as user
// changes (value input, see "Value inputs" in type_controls.cpp, and Elements::takeDialogRecords).

namespace {

constexpr const char* kPopupQml = "qrc:/vlqt/qml/elements/PopupElement.qml";
constexpr const char* kDialogQml = "qrc:/vlqt/qml/elements/DialogElement.qml";

// Qt's closePolicy bits: CloseOnPressOutside 0x01 and CloseOnEscape 0x10 (CloseOnPressOutsideParent and the release flags are not offered).
constexpr qint32 closePolicyBits = 0x11;
// QPlatformDialogHelper::StandardButton values of the 13 buttons the public DialogButton enum has.
constexpr qint32 standardButtonBits = 0x400 | 0x800 | 0x4000 | 0x10000 | 0x40000 | 0x80000 | 0x100000 | 0x200000 | 0x400000 | 0x800000
    | 0x1000000 | 0x2000000 | 0x4000000;

bool setOpen(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    overlayContent(n); // the contentItem is the Group frame item before the popup opens
    callQml(n.item, "vlqtSetOpen", v.b);
    return true;
}

bool setClosePolicy(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    if ((v.i & ~closePolicyBits) != 0) {
        err = "invalid close policy bits " + std::to_string(v.i);
        return false;
    }
    return writeQml(n.item, rp, v.i, err);
}

bool setStandardButtons(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    if ((v.i & ~standardButtonBits) != 0) {
        err = "invalid standard button bits " + std::to_string(v.i);
        return false;
    }
    return writeQml(n.item, rp, v.i, err);
}

// The size of the popup (and of its host item: the popup's size, or the implicit size of the item while AUTO_SIZE is on).
void applyPopupSize(ElementEntry& n)
{
    overlayContent(n);
    if (isAutoSized(n)) {
        n.item->resetWidth();
        n.item->resetHeight();
    } else {
        n.item->setWidth(n.size[0]);
        n.item->setHeight(n.size[1]);
    }
    callQml(n.item, "vlqtApplySize", n.size[0], n.size[1], isAutoSized(n));
}

// The dialog's size; the host item keeps none.
void applyDialogSize(ElementEntry& n)
{
    overlayContent(n);
    callQml(n.item, "vlqtApplySize", n.size[0], n.size[1], isAutoSized(n));
}

std::vector<PropDef> popupProps()
{
    return {
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_BOOL, setOpen, nullptr},
        {VLQT_PROPERTY_MODAL, VLQT_VALUE_TYPE_BOOL, setQmlBool, "vlqtModal"},
        {VLQT_PROPERTY_CLOSE_POLICY, VLQT_VALUE_TYPE_I32, setClosePolicy, "vlqtClosePolicy"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

std::vector<PropDef> dialogProps()
{
    return {
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_BOOL, setOpen, nullptr},
        {VLQT_PROPERTY_TITLE, VLQT_VALUE_TYPE_STRING, setQmlString, "vlqtTitle"},
        {VLQT_PROPERTY_STANDARD_BUTTONS, VLQT_VALUE_TYPE_I32, setStandardButtons, "vlqtButtons"},
        {VLQT_PROPERTY_MODAL, VLQT_VALUE_TYPE_BOOL, setQmlBool, "vlqtModal"},
        {VLQT_PROPERTY_CLOSE_POLICY, VLQT_VALUE_TYPE_I32, setClosePolicy, "vlqtClosePolicy"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

TypeDef overlayHost(quint16 id, const char* name, const char* qml, std::vector<PropDef> props, void (*applySize)(ElementEntry&))
{
    TypeDef t{id, name, qml, std::move(props)};
    t.autoSize = AutoSize::Always;
    t.styled = true;
    t.container = true;
    t.applySize = applySize;
    t.attachChild = attachOverlayChild;
    t.detachChild = detachOverlayChild;
    t.beforeDestroy = beforeDestroyOverlay;
    t.styleOwner = overlayPanel;
    t.inputItem = overlayInputItem;
    return t;
}

} // namespace

TypeDef popupType()
{
    return overlayHost(VLQT_ELEMENT_TYPE_POPUP, "POPUP", kPopupQml, popupProps(), applyPopupSize);
}

TypeDef dialogType()
{
    return overlayHost(VLQT_ELEMENT_TYPE_DIALOG, "DIALOG", kDialogQml, dialogProps(), applyDialogSize);
}

} // namespace vlqt
