#include "elements/element_types.h"
#include "elements/elements.h"
#include "elements/geometry.h"
#include "elements/group_item.h"

#include <QtCore/QMetaObject>
#include <QtCore/QPointer>
#include <QtCore/QVariant>
#include <QtQuick/QQuickItem>

#include <algorithm>
#include <memory>
#include <vector>

namespace vlqt {

// The navigation widgets TabBar, TabButton, SwipeView, StackView and Drawer (protocol.md "Navigation").
//
// TabBar, SwipeView, StackView and Drawer are hosts: their children are elements that QtNative does not put into the item tree
// itself but hands to the host type (TypeDef::attachChild / detachChild, called by Scene::reparent and the destroy paths). The
// QML of each host (qml/elements/*Element.qml) has the functions that do the Qt part (insertItem, takeItem, push, pop, ...); the
// C++ here keeps the children in order (NavState) and creates what Qt needs around them:
//   TabBar     the child item is the tab (Container::insertItem); Qt owns its x/y, so it is inLayout.
//   SwipeView  each child sits in a plain page slot (a QQuickItem owned by the host) that is the Container item; the slot's
//              implicit size is the child's frame, Qt sizes the slot to the view.
//   StackView  the same slots, parked hidden under the view; the stack holds the slots 0..VALUE (StackViewElement.qml vlqtSync).
//   Drawer     the host item is empty; the QML Drawer's contentItem is a Group frame item (GroupItem), the children go into it. The
//              overlay functions (overlayPanel ... beforeDestroyOverlay) do this for every overlay host; Popup and Dialog (type_popup.cpp)
//              use them too.
// Every SET VALUE of an index type or the open state goes through the element's QML (vlqtSetIndex, vlqtSetOpen) and never
// echoes; Qt moving currentIndex when children come and go is put back by the QML (vlqtApply).

struct NavState {
    std::vector<QPointer<QQuickItem>> children; // the element children in order (their items, not their slots)
};

void callQml(QObject* item, const char* fn, const QVariant& a, const QVariant& b, const QVariant& c)
{
    bool ok;
    if (c.isValid())
        ok = QMetaObject::invokeMethod(item, fn, Q_ARG(QVariant, a), Q_ARG(QVariant, b), Q_ARG(QVariant, c));
    else if (b.isValid())
        ok = QMetaObject::invokeMethod(item, fn, Q_ARG(QVariant, a), Q_ARG(QVariant, b));
    else if (a.isValid())
        ok = QMetaObject::invokeMethod(item, fn, Q_ARG(QVariant, a));
    else
        ok = QMetaObject::invokeMethod(item, fn);
    Q_ASSERT_X(ok, "callQml", fn);
    Q_UNUSED(ok);
}

namespace {

constexpr const char* kTabBarQml = "qrc:/vlqt/qml/elements/TabBarElement.qml";
constexpr const char* kTabButtonQml = "qrc:/vlqt/qml/elements/TabButtonElement.qml";
constexpr const char* kSwipeViewQml = "qrc:/vlqt/qml/elements/SwipeViewElement.qml";
constexpr const char* kStackViewQml = "qrc:/vlqt/qml/elements/StackViewElement.qml";
constexpr const char* kDrawerQml = "qrc:/vlqt/qml/elements/DrawerElement.qml";

NavState& navState(ElementEntry& host)
{
    if (!host.nav)
        host.nav = std::make_shared<NavState>();
    return *host.nav;
}

QVariant object(QObject* o) { return QVariant::fromValue<QObject*>(o); }

int positionOf(const NavState& s, const QQuickItem* item)
{
    for (size_t i = 0; i < s.children.size(); ++i)
        if (s.children[i] == item)
            return int(i);
    return -1;
}

// The index a child goes to: its REPARENT index, at most the end of the list (`count` = children without it when it is a move).
int clampIndex(quint32 index, int count) { return int(std::min<quint32>(index, quint32(count))); }

// Wraps the child's item in a page slot: a plain item made by the host's QML (it owns it), as big (implicit) as the child's frame.
QQuickItem* makeSlot(Elements& els, ElementEntry& host, ElementEntry& child)
{
    QVariant made;
    QMetaObject::invokeMethod(host.item, "vlqtMakeSlot", Q_RETURN_ARG(QVariant, made));
    auto* slot = qobject_cast<QQuickItem*>(made.value<QObject*>());
    Q_ASSERT(slot);
    QQuickItem* item = child.item;
    auto frame = [slot, item] {
        slot->setProperty("implicitWidth", item->width());
        slot->setProperty("implicitHeight", item->height());
    };
    QObject::connect(item, &QQuickItem::widthChanged, slot, frame);
    QObject::connect(item, &QQuickItem::heightChanged, slot, frame);
    frame();
    item->setParentItem(slot);
    child.xf->inLayout = false;
    els.placeAfterReparent(child); // x/y = -anchor, like in a Group
    return slot;
}

// The slot of an attached child; the child is its only content.
QQuickItem* slotOf(const ElementEntry& child) { return child.item->parentItem(); }

// Takes the slot away from its child (the child is unparented) and deletes it, after the host has let go of it.
void dropSlot(QQuickItem* slot, ElementEntry& child)
{
    child.item->setParentItem(nullptr);
    slot->deleteLater();
}

// ---------------------------------------------------------------------------------------------
// TabBar

void attachTab(Elements& els, ElementEntry& host, ElementEntry& child, quint32 index)
{
    NavState& s = navState(host);
    const int pos = positionOf(s, child.item);
    if (pos >= 0) { // already a tab of this host: move it
        const int to = clampIndex(index, int(s.children.size()) - 1);
        if (to == pos)
            return;
        auto moved = s.children[size_t(pos)];
        s.children.erase(s.children.begin() + pos);
        s.children.insert(s.children.begin() + to, moved);
        callQml(host.item, "vlqtMove", pos, to);
        return;
    }
    const int at = clampIndex(index, int(s.children.size()));
    s.children.insert(s.children.begin() + at, child.item);
    child.navHost = host.item;
    child.xf->inLayout = true; // the tab bar places its tabs
    callQml(host.item, "vlqtInsert", at, object(child.item));
    els.placeAfterReparent(child);
}

void detachTab(Elements&, ElementEntry& host, ElementEntry& child)
{
    NavState& s = navState(host);
    const int pos = positionOf(s, child.item);
    if (pos < 0)
        return;
    s.children.erase(s.children.begin() + pos);
    callQml(host.item, "vlqtTake", pos);
    child.item->setParentItem(nullptr);
}

bool setIndexOfView(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    callQml(n.item, "vlqtSetIndex", int(v.i));
    return true;
}

// ---------------------------------------------------------------------------------------------
// SwipeView

void attachPage(Elements& els, ElementEntry& host, ElementEntry& child, quint32 index)
{
    NavState& s = navState(host);
    const int pos = positionOf(s, child.item);
    if (pos >= 0) {
        const int to = clampIndex(index, int(s.children.size()) - 1);
        if (to == pos)
            return;
        auto moved = s.children[size_t(pos)];
        s.children.erase(s.children.begin() + pos);
        s.children.insert(s.children.begin() + to, moved);
        callQml(host.item, "vlqtMove", pos, to);
        return;
    }
    const int at = clampIndex(index, int(s.children.size()));
    s.children.insert(s.children.begin() + at, child.item);
    child.navHost = host.item;
    QQuickItem* slot = makeSlot(els, host, child);
    callQml(host.item, "vlqtInsert", at, object(slot));
}

void detachPage(Elements&, ElementEntry& host, ElementEntry& child)
{
    NavState& s = navState(host);
    const int pos = positionOf(s, child.item);
    if (pos < 0)
        return;
    QQuickItem* slot = slotOf(child);
    s.children.erase(s.children.begin() + pos);
    callQml(host.item, "vlqtTake", pos);
    dropSlot(slot, child);
}

// ---------------------------------------------------------------------------------------------
// StackView

// Puts the stack in line with the slots and VALUE; rebuild: exactly the slots 0..top without a transition.
void syncStack(ElementEntry& host, bool rebuild)
{
    const NavState& s = navState(host);
    QVariantList pages;
    for (const auto& c : s.children)
        pages << object(c->parentItem());
    const int n = int(pages.size());
    const int value = host.item->property("vlqtIndex").toInt();
    const int top = n > 0 ? std::clamp(value, 0, n - 1) : -1;
    callQml(host.item, "vlqtSync", pages, top, rebuild);
}

// The highest slot the stack holds or a waiting top will reach (StackViewElement.qml keeps a top that comes during a transition
// until it ends): a change at or below it rebuilds the stack.
int stackTop(ElementEntry& host)
{
    const int n = int(navState(host).children.size());
    const int target = n > 0 ? std::clamp(host.item->property("vlqtIndex").toInt(), 0, n - 1) : -1;
    return std::max(host.item->property("depth").toInt() - 1, target);
}

void attachStackPage(Elements& els, ElementEntry& host, ElementEntry& child, quint32 index)
{
    NavState& s = navState(host);
    const int top = stackTop(host);
    const int pos = positionOf(s, child.item);
    if (pos >= 0) {
        const int to = clampIndex(index, int(s.children.size()) - 1);
        if (to == pos)
            return;
        auto moved = s.children[size_t(pos)];
        s.children.erase(s.children.begin() + pos);
        s.children.insert(s.children.begin() + to, moved);
        if (std::min(pos, to) <= top)
            syncStack(host, true);
        return;
    }
    const int at = clampIndex(index, int(s.children.size()));
    s.children.insert(s.children.begin() + at, child.item);
    child.navHost = host.item;
    QQuickItem* slot = makeSlot(els, host, child);
    slot->setParentItem(host.item); // parked under the view until it is on the stack
    slot->setVisible(false);
    syncStack(host, at <= top || top < 0);
}

void detachStackPage(Elements&, ElementEntry& host, ElementEntry& child)
{
    NavState& s = navState(host);
    const int pos = positionOf(s, child.item);
    if (pos < 0)
        return;
    QQuickItem* slot = slotOf(child);
    const int top = stackTop(host);
    s.children.erase(s.children.begin() + pos);
    if (pos <= top)
        syncStack(host, true); // the slot leaves the stack before it is deleted
    dropSlot(slot, child);
}

bool setStackIndex(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    n.item->setProperty("vlqtIndex", int(v.i));
    syncStack(n, false);
    return true;
}

} // namespace

// ---------------------------------------------------------------------------------------------
// Overlay hosts (Drawer, Popup, Dialog; declared in element_types.h): a QML popup whose contentItem is a Group frame item.

QObject* overlayPanel(const ElementEntry& n) { return n.item->property("vlqtPanel").value<QObject*>(); }

QQuickItem* overlayInputItem(const ElementEntry& n)
{
    QObject* panel = overlayPanel(n);
    return panel ? panel->property("popupItem").value<QQuickItem*>() : n.item;
}

// The content item of a host item: the Group frame item that is its direct QObject child (GroupItem has no Q_OBJECT).
GroupItem* contentOf(QQuickItem* host)
{
    for (QObject* c : host->children())
        if (auto* item = qobject_cast<QQuickItem*>(c); item && isGroup(item))
            return static_cast<GroupItem*>(item);
    return nullptr;
}

// The content of the drawer: a Group frame item, made on first use (the QML has the default Drawer without content).
GroupItem* overlayContent(ElementEntry& host)
{
    if (auto* g = contentOf(host.item))
        return g;
    auto* g = new GroupItem();
    g->setParent(host.item); // deleted with the host
    overlayPanel(host)->setProperty("contentItem", QVariant::fromValue<QQuickItem*>(g));
    return g;
}

void orderOverlayChildren(const NavState& s)
{
    QQuickItem* prev = nullptr;
    for (const auto& c : s.children) {
        if (prev)
            c->stackAfter(prev);
        prev = c;
    }
}

void attachOverlayChild(Elements& els, ElementEntry& host, ElementEntry& child, quint32 index)
{
    NavState& s = navState(host);
    GroupItem* content = overlayContent(host);
    const int pos = positionOf(s, child.item);
    if (pos >= 0) {
        const int to = clampIndex(index, int(s.children.size()) - 1);
        auto moved = s.children[size_t(pos)];
        s.children.erase(s.children.begin() + pos);
        s.children.insert(s.children.begin() + to, moved);
    } else {
        s.children.insert(s.children.begin() + clampIndex(index, int(s.children.size())), child.item);
        child.navHost = host.item;
        child.item->setParentItem(content);
        child.xf->inLayout = false;
        els.placeAfterReparent(child);
    }
    orderOverlayChildren(s);
}

void detachOverlayChild(Elements&, ElementEntry& host, ElementEntry& child)
{
    NavState& s = navState(host);
    const int pos = positionOf(s, child.item);
    if (pos < 0)
        return;
    s.children.erase(s.children.begin() + pos);
    child.item->setParentItem(nullptr);
}

// Closed and emptied before the item goes: the content is a child of the host and must not be left to the popup's cleanup.
void beforeDestroyOverlay(QQuickItem* item)
{
    QPointer<QQuickItem> content = contentOf(item);
    if (!content)
        return;
    if (QObject* panel = item->property("vlqtPanel").value<QObject*>())
        panel->setProperty("contentItem", QVariant::fromValue<QQuickItem*>(nullptr));
    delete content.data(); // null if the popup took it along
}

// ---------------------------------------------------------------------------------------------
// Drawer

namespace {

bool setDrawerOpen(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    callQml(n.item, "vlqtSetOpen", v.b);
    return true;
}

bool setDrawerEdge(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    if (!checkEnum<Qt::TopEdge, Qt::LeftEdge, Qt::RightEdge, Qt::BottomEdge>(v, err) || !writeQml(n.item, rp, v.i, err))
        return false;
    applySize(n); // the width counts for left and right, the height for top and bottom
    return true;
}

// SIZE and AUTO_SIZE go to the panel (the host item keeps no size, so it is no part of a Group frame).
void applyDrawerSize(ElementEntry& n)
{
    overlayContent(n);
    callQml(n.item, "vlqtApplySize", n.size[0], n.size[1], n.autoSize);
}

// ---------------------------------------------------------------------------------------------
// Property tables

std::vector<PropDef> tabBarProps()
{
    return {
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_I32, setIndexOfView, nullptr},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

std::vector<PropDef> tabButtonProps()
{
    return {
        {VLQT_PROPERTY_TEXT, VLQT_VALUE_TYPE_STRING, setQmlString, "text"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

std::vector<PropDef> swipeViewProps()
{
    return {
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_I32, setIndexOfView, nullptr},
        {VLQT_PROPERTY_INTERACTIVE, VLQT_VALUE_TYPE_BOOL, setQmlBool, "interactive"},
        {VLQT_PROPERTY_ORIENTATION, VLQT_VALUE_TYPE_I32, setQmlEnum<Qt::Horizontal, Qt::Vertical>, "orientation"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

std::vector<PropDef> stackViewProps()
{
    return {
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_I32, setStackIndex, nullptr},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

std::vector<PropDef> drawerProps()
{
    return {
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_BOOL, setDrawerOpen, nullptr},
        {VLQT_PROPERTY_EDGE, VLQT_VALUE_TYPE_I32, setDrawerEdge, "vlqtEdge"},
        {VLQT_PROPERTY_MODAL, VLQT_VALUE_TYPE_BOOL, setQmlBool, "vlqtModal"},
        {VLQT_PROPERTY_INTERACTIVE, VLQT_VALUE_TYPE_BOOL, setQmlBool, "vlqtInteractive"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

TypeDef navigation(quint16 id, const char* name, const char* qml, std::vector<PropDef> props)
{
    TypeDef t{id, name, qml, std::move(props)};
    t.autoSize = AutoSize::Always;
    t.styled = true;
    return t;
}

} // namespace

TypeDef tabBarType()
{
    TypeDef t = navigation(VLQT_ELEMENT_TYPE_TAB_BAR, "TAB_BAR", kTabBarQml, tabBarProps());
    t.container = true; // the debug overlay measures its children
    t.attachChild = attachTab;
    t.detachChild = detachTab;
    return t;
}

TypeDef tabButtonType()
{
    return navigation(VLQT_ELEMENT_TYPE_TAB_BUTTON, "TAB_BUTTON", kTabButtonQml, tabButtonProps());
}

TypeDef swipeViewType()
{
    TypeDef t = navigation(VLQT_ELEMENT_TYPE_SWIPE_VIEW, "SWIPE_VIEW", kSwipeViewQml, swipeViewProps());
    t.container = true;
    t.attachChild = attachPage;
    t.detachChild = detachPage;
    return t;
}

TypeDef stackViewType()
{
    TypeDef t = navigation(VLQT_ELEMENT_TYPE_STACK_VIEW, "STACK_VIEW", kStackViewQml, stackViewProps());
    t.container = true;
    t.attachChild = attachStackPage;
    t.detachChild = detachStackPage;
    return t;
}

TypeDef drawerType()
{
    TypeDef t = navigation(VLQT_ELEMENT_TYPE_DRAWER, "DRAWER", kDrawerQml, drawerProps());
    t.applySize = applyDrawerSize;
    t.container = true;
    t.attachChild = attachOverlayChild;
    t.detachChild = detachOverlayChild;
    t.beforeDestroy = beforeDestroyOverlay;
    t.styleOwner = overlayPanel;
    t.inputItem = overlayInputItem;
    return t;
}

} // namespace vlqt
