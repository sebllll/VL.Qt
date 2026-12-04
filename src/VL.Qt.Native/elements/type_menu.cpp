#include "elements/element_types.h"
#include "elements/elements.h"
#include "elements/geometry.h"

#include <QtCore/QMetaObject>
#include <QtCore/QVariant>
#include <QtQuick/QQuickItem>

#include <algorithm>
#include <string>
#include <utility>
#include <vector>

namespace vlqt {

// The menu widgets Menu, MenuItem, MenuBar, MenuSeparator and ToolSeparator (protocol.md "Menu").
//
// Menu and MenuBar are hosts like the TabBar (type_navigation.cpp): their children are elements that QtNative does not put into the item
// tree but hands to the host type (TypeDef::attachChild / detachChild). The QML of the host (qml/elements/MenuElement.qml,
// MenuBarElement.qml) has the functions that do the Qt part (insertItem, insertMenu, moveItem, takeItem, takeMenu); where a child sits in
// Qt's menu is looked up there, so QtNative keeps no list of its own. What is different from the overlay hosts (Popup, Dialog): the
// children are not in a Group frame item but in Qt's menu, which lays them out (its width is the widest item's: updateItemsWidth);
// a MenuItem or MenuSeparator is an item of the menu
// (insertItem), a Menu a submenu (insertMenu), and a Menu in a MenuBar one of its menus.
//
// A Menu is an empty host item at its place in the tree (no size, so a Row, Column or Group frame gives it no space, as the Popup's) with
// a Qt Menu as its popup (vlqtPanel). Taken by a Menu or a MenuBar it is a submenu or a bar menu (vlqtRole 1, 2): its host item then
// hangs under the item of that host, which has no content and no size, and Qt places and opens the menu.
// SET VALUE opens and closes through the element's QML and never echoes; EVENT_VALUE comes from the QML as user change (value input, see
// "Value inputs" in type_controls.cpp), EVENT_CLICK of a MenuItem as for the buttons (Elements::takeClicks).

namespace {

constexpr const char* kMenuQml = "qrc:/vlqt/qml/elements/MenuElement.qml";
constexpr const char* kMenuItemQml = "qrc:/vlqt/qml/elements/MenuItemElement.qml";
constexpr const char* kMenuBarQml = "qrc:/vlqt/qml/elements/MenuBarElement.qml";
constexpr const char* kMenuSeparatorQml = "qrc:/vlqt/qml/elements/MenuSeparatorElement.qml";
constexpr const char* kToolSeparatorQml = "qrc:/vlqt/qml/elements/ToolSeparatorElement.qml";

// The Qt object that goes into Qt's menu for a child: the Qt menu of a Menu element, the item of any other.
QVariant qtObjectOf(const ElementEntry& child)
{
    QObject* o = child.type == VLQT_ELEMENT_TYPE_MENU ? overlayPanel(child) : static_cast<QObject*>(child.item);
    return QVariant::fromValue<QObject*>(o);
}

// The role of a Menu: 0 a popup of its own, 1 a submenu, 2 a menu of a MenuBar (MenuElement.qml vlqtSetRole).
void setRole(ElementEntry& menu, int role, ElementEntry* host)
{
    callQml(menu.item, "vlqtSetRole", role);
    if (role == 1)
        callQml(menu.item, "vlqtSetParentMenu", QVariant::fromValue<QObject*>(overlayPanel(*host)));
    else if (role == 2)
        callQml(menu.item, "vlqtSetBar", QVariant::fromValue<QObject*>(host->item));
}

QObject* panelOf(QQuickItem* host) { return host->property("vlqtPanel").value<QObject*>(); }

QQuickItem* itemAt(QObject* panel, int index)
{
    QQuickItem* item = nullptr;
    QMetaObject::invokeMethod(panel, "itemAt", Q_RETURN_ARG(QQuickItem*, item), Q_ARG(int, index));
    return item;
}

// Qt's menu takes its width from the background only: the widest item is written to the menu's lqtItemsWidth (style/VLQt/Menu.qml binds
// to it). Called when items come and go and when the implicit width of one changes (watchWidth); never per frame.
void updateItemsWidth(QQuickItem* host)
{
    QObject* panel = panelOf(host);
    const int count = panel->property("count").toInt();
    qreal width = 0;
    for (int i = 0; i < count; ++i)
        if (const QQuickItem* item = itemAt(panel, i))
            width = std::max(width, item->implicitWidth());
    panel->setProperty("vlqtItemsWidth", width);
}

void watchWidth(QQuickItem* host, QQuickItem* item)
{
    QObject::connect(item, &QQuickItem::implicitWidthChanged, host, [host] { updateItemsWidth(host); });
}

// Puts the child into the host's Qt menu at `index` (a child already in it moves there).
void attachMenuChild(Elements& els, ElementEntry& host, ElementEntry& child, quint32 index)
{
    if (child.navHost == host.item) {
        callQml(host.item, "vlqtMove", qtObjectOf(child), int(index));
        return;
    }
    child.navHost = host.item;
    const bool menu = child.type == VLQT_ELEMENT_TYPE_MENU;
    if (menu) {
        // Not in the layout, not at a place of its own: Qt places the menu. The item stays in the tree below the host's item.
        child.item->setParentItem(host.item);
        setRole(child, host.type == VLQT_ELEMENT_TYPE_MENU_BAR ? 2 : 1, &host);
    } else {
        child.xf->inLayout = true; // Qt's menu places its items
        els.placeAfterReparent(child);
    }
    callQml(host.item, menu ? "vlqtInsertMenu" : "vlqtInsertItem", int(index), qtObjectOf(child));
    if (host.type != VLQT_ELEMENT_TYPE_MENU)
        return;
    // A submenu's entry is an item of Qt's own; its width follows the title.
    QQuickItem* watched = child.item;
    if (menu) {
        QObject* panel = panelOf(host.item);
        watched = itemAt(panel, std::min(int(index), panel->property("count").toInt() - 1));
    }
    if (watched)
        watchWidth(host.item, watched);
    updateItemsWidth(host.item);}

void detachMenuChild(Elements&, ElementEntry& host, ElementEntry& child)
{
    const bool menu = child.type == VLQT_ELEMENT_TYPE_MENU;
    if (host.type == VLQT_ELEMENT_TYPE_MENU && !menu)
        QObject::disconnect(child.item, &QQuickItem::implicitWidthChanged, host.item, nullptr);
    callQml(host.item, menu ? "vlqtTakeMenu" : "vlqtTakeItem", qtObjectOf(child));
    if (host.type == VLQT_ELEMENT_TYPE_MENU)
        updateItemsWidth(host.item);    child.item->setParentItem(nullptr);
    if (menu)
        setRole(child, 0, nullptr);
}

// A MenuBar takes only menus.
bool acceptsMenuOnly(const ElementEntry&, const ElementEntry& child, std::string& err)
{
    if (child.type == VLQT_ELEMENT_TYPE_MENU)
        return true;
    err = "a MenuBar takes only Menu elements";
    return false;
}

bool setOpen(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    callQml(n.item, "vlqtSetOpen", v.b);
    return true;
}

// The size of the menu; the host item keeps none.
void applyMenuSize(ElementEntry& n)
{
    callQml(n.item, "vlqtApplySize", n.size[0], n.size[1], isAutoSized(n));
}

// ANCHOR of a Menu of its own: the host has no size to resolve it against, so the menu places itself by it.
void applyMenuAnchor(ElementEntry& n)
{
    callQml(n.item, "vlqtSetAnchor", n.xf->fx, n.xf->fy);
}

std::vector<PropDef> menuProps()
{
    return {
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_BOOL, setOpen, nullptr},
        {VLQT_PROPERTY_TITLE, VLQT_VALUE_TYPE_STRING, setQmlString, "vlqtTitle"},
        {VLQT_PROPERTY_CLOSE_POLICY, VLQT_VALUE_TYPE_I32, setClosePolicy, "vlqtClosePolicy"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

std::vector<PropDef> menuItemProps()
{
    return {
        {VLQT_PROPERTY_TEXT, VLQT_VALUE_TYPE_STRING, setQmlString, "text"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
        {VLQT_PROPERTY_CHECKABLE, VLQT_VALUE_TYPE_BOOL, setQmlBool, "checkable"},
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_BOOL, setQmlBool, "checked"},
    };
}

std::vector<PropDef> menuBarProps()
{
    return {
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

std::vector<PropDef> toolSeparatorProps()
{
    return {
        {VLQT_PROPERTY_ORIENTATION, VLQT_VALUE_TYPE_I32, setQmlEnum<Qt::Horizontal, Qt::Vertical>, "orientation"},
    };
}

// What the menu widgets share: the implicit size (text + style padding) and SET_STYLE.
TypeDef widget(quint16 id, const char* name, const char* qml, std::vector<PropDef> props)
{
    TypeDef t{id, name, qml, std::move(props)};
    t.autoSize = AutoSize::Always;
    t.styled = true;
    return t;
}

} // namespace

TypeDef menuType()
{
    TypeDef t = widget(VLQT_ELEMENT_TYPE_MENU, "MENU", kMenuQml, menuProps());
    t.container = true;
    t.applySize = applyMenuSize;
    t.applyAnchor = applyMenuAnchor;
    t.attachChild = attachMenuChild;
    t.detachChild = detachMenuChild;
    t.styleOwner = overlayPanel;
    t.inputItem = overlayInputItem;
    return t;
}

TypeDef menuItemType()
{
    return widget(VLQT_ELEMENT_TYPE_MENU_ITEM, "MENU_ITEM", kMenuItemQml, menuItemProps());
}

TypeDef menuBarType()
{
    TypeDef t = widget(VLQT_ELEMENT_TYPE_MENU_BAR, "MENU_BAR", kMenuBarQml, menuBarProps());
    t.container = true;
    t.attachChild = attachMenuChild;
    t.detachChild = detachMenuChild;
    t.acceptsChild = acceptsMenuOnly;
    return t;
}

TypeDef menuSeparatorType()
{
    return widget(VLQT_ELEMENT_TYPE_MENU_SEPARATOR, "MENU_SEPARATOR", kMenuSeparatorQml, {});
}

TypeDef toolSeparatorType()
{
    return widget(VLQT_ELEMENT_TYPE_TOOL_SEPARATOR, "TOOL_SEPARATOR", kToolSeparatorQml, toolSeparatorProps());
}

} // namespace vlqt
