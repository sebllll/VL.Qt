#include "elements/element_types.h"
#include "elements/elements.h"
#include "elements/geometry.h"
#include "elements/group_item.h"

#include <QtCore/QMetaObject>
#include <QtCore/QPointer>
#include <QtCore/QVariant>
#include <QtQuick/QQuickItem>

#include <algorithm>
#include <cstring>
#include <memory>
#include <string>
#include <utility>
#include <vector>

namespace vlqt {

// The layout containers Frame, Pane, GroupBox, Page, ScrollView and SplitView (protocol.md "Layout containers").
//
// All six are hosts like the navigation widgets (type_navigation.cpp): their children are elements that Scene::reparent hands to the host type
// (TypeDef::attachChild / detachChild). LayoutState keeps the children in order; what Qt needs around them is made here:
//   Frame, Pane, GroupBox   the children lie in a Group frame item (GroupItem) that is the control's contentItem, so the content's implicit size
//                           is the children's frame.
//   Page                    the same, but the children at the HEADER and FOOTER indices sit in a slot item each (made by the QML, handed to
//                           Qt's header and footer): the slot's implicit size is the child's frame, Qt makes it as wide as the page.
//   ScrollView              the Group frame item is a child of the Flickable's content; its extent (GroupItem::extentChanged) is the
//                           content size (vlqtSetContent). The QML (qml/elements/ScrollViewElement.qml) clamps and reports the offset.
//   SplitView               each child sits in a pane slot (made by the QML, inserted with insertItem); the slot's implicit size is the
//                           child's frame, SIZES are the preferred sizes of the slots; the z of a slot is its index
//                           (a later pane over an earlier one).
// Like in a Group a child is not inLayout (x/y = -anchor, then Transform). User changes (scroll offset, pane sizes) reach the poll through
// the user-value channel of the QML (vlqtUserCount / vlqtUserValue, see "Value inputs" in type_controls.cpp); SET VALUE and SET SIZES
// never echo.

struct LayoutState {
    struct Child {
        QPointer<QQuickItem> item;
        ElementEntry* entry = nullptr; // stable: the Scene's table is node based, and detachChild runs before the entry goes
    };
    // Page: header and footer. The slot is made on first use and kept for the life of the page (Qt deletes a replaced header).
    struct Role {
        QPointer<QQuickItem> slot;
        QPointer<QQuickItem> child;
        QMetaObject::Connection width, height;
    };

    std::vector<Child> children;      // the element children in order
    QPointer<GroupItem> content;      // Frame, Pane, GroupBox, Page, ScrollView
    int header = -1, footer = -1;     // Page: indices among the children
    Role headerRole, footerRole;
    std::vector<float> sizes;         // SplitView: the last SET SIZES
};

namespace {

constexpr const char* kFrameQml = "qrc:/vlqt/qml/elements/FrameElement.qml";
constexpr const char* kPaneQml = "qrc:/vlqt/qml/elements/PaneElement.qml";
constexpr const char* kGroupBoxQml = "qrc:/vlqt/qml/elements/GroupBoxElement.qml";
constexpr const char* kPageQml = "qrc:/vlqt/qml/elements/PageElement.qml";
constexpr const char* kScrollViewQml = "qrc:/vlqt/qml/elements/ScrollViewElement.qml";
constexpr const char* kSplitViewQml = "qrc:/vlqt/qml/elements/SplitViewElement.qml";

LayoutState& layoutState(ElementEntry& host)
{
    if (!host.container)
        host.container = std::make_shared<LayoutState>();
    return *host.container;
}

QVariant object(QObject* o) { return QVariant::fromValue<QObject*>(o); }

int positionOf(const LayoutState& s, const QQuickItem* item)
{
    for (size_t i = 0; i < s.children.size(); ++i)
        if (s.children[i].item == item)
            return int(i);
    return -1;
}

// The index a child goes to: its REPARENT index, at most the end of the list (`count` = children without it when it is a move).
int clampIndex(quint32 index, int count) { return int(std::min<quint32>(index, quint32(count))); }

// Puts the child in the list at `index` (a child that is in it moves). Returns the old position (-1 = new).
int insertChild(LayoutState& s, ElementEntry& host, ElementEntry& child, quint32 index, int& to)
{
    const int pos = positionOf(s, child.item);
    if (pos >= 0) {
        to = clampIndex(index, int(s.children.size()) - 1);
        LayoutState::Child moved = s.children[size_t(pos)];
        s.children.erase(s.children.begin() + pos);
        s.children.insert(s.children.begin() + to, moved);
    } else {
        to = clampIndex(index, int(s.children.size()));
        s.children.insert(s.children.begin() + to, {child.item, &child});
        child.navHost = host.item;
    }
    return pos;
}

// ---------------------------------------------------------------------------------------------
// The content of Frame, Pane, GroupBox, Page and ScrollView

// The Group frame item that holds the children, made on first use: the contentItem of the control, or (ScrollView) a child of the Flickable's content.
GroupItem* ensureContent(ElementEntry& host)
{
    LayoutState& s = layoutState(host);
    if (s.content)
        return s.content;
    auto* g = new GroupItem();
    g->setParent(host.item); // deleted with the host
    s.content = g;
    if (host.type == VLQT_ELEMENT_TYPE_SCROLL_VIEW) {
        g->setParentItem(host.item->property("vlqtContentParent").value<QQuickItem*>());
        QPointer<QQuickItem> view = host.item;
        g->extentChanged = [g, view] {
            if (view)
                callQml(view, "vlqtSetContent", g->extent().width(), g->extent().height());
        };
        callQml(host.item, "vlqtSetContent", 0, 0);
    } else {
        host.item->setProperty("contentItem", QVariant::fromValue<QQuickItem*>(g));
    }
    return g;
}

// A slot is a plain item: its implicit size is the frame of its child.
void setImplicitFrame(QQuickItem* slot, qreal w, qreal h)
{
    slot->setProperty("implicitWidth", w);
    slot->setProperty("implicitHeight", h);
}

// Page: the slot of a role takes the child's frame as its implicit size; the child is its only content.
void fillRole(Elements& els, ElementEntry& host, LayoutState::Role& role, const char* setter, const LayoutState::Child* want)
{
    QQuickItem* wanted = want ? want->item.data() : nullptr;
    if (wanted == role.child.data())
        return;
    if (role.child) {
        QObject::disconnect(role.width);
        QObject::disconnect(role.height);
        if (role.child->parentItem() == role.slot)
            role.child->setParentItem(nullptr);
        role.child = nullptr;
    }
    if (!wanted) {
        if (role.slot)
            setImplicitFrame(role.slot, 0, 0);
        return;
    }
    if (!role.slot) {
        QVariant made;
        QMetaObject::invokeMethod(host.item, "vlqtMakeSlot", Q_RETURN_ARG(QVariant, made));
        role.slot = qobject_cast<QQuickItem*>(made.value<QObject*>());
        Q_ASSERT(role.slot);
        callQml(host.item, setter, object(role.slot));
    }
    QQuickItem* slot = role.slot;
    QQuickItem* item = wanted;
    auto frame = [slot, item] { setImplicitFrame(slot, item->width(), item->height()); };
    role.width = QObject::connect(item, &QQuickItem::widthChanged, slot, frame);
    role.height = QObject::connect(item, &QQuickItem::heightChanged, slot, frame);
    frame();
    item->setParentItem(slot);
    role.child = item;
    want->entry->xf->inLayout = false;
    els.placeAfterReparent(*want->entry);
}

// Puts every child where it belongs (the content, or the header or footer of a Page) and in order. Called after every attach, detach, move
// and SET HEADER / FOOTER.
void placeChildren(Elements& els, ElementEntry& host)
{
    LayoutState& s = layoutState(host);
    GroupItem* content = ensureContent(host);
    const auto at = [&s](int index) -> const LayoutState::Child* {
        return index >= 0 && size_t(index) < s.children.size() && s.children[size_t(index)].item ? &s.children[size_t(index)] : nullptr;
    };
    const LayoutState::Child* header = nullptr;
    const LayoutState::Child* footer = nullptr;
    if (host.type == VLQT_ELEMENT_TYPE_PAGE) {
        header = at(s.header);
        footer = s.footer == s.header ? nullptr : at(s.footer); // the same index: the header
        fillRole(els, host, s.headerRole, "vlqtSetHeader", header);
        fillRole(els, host, s.footerRole, "vlqtSetFooter", footer);
    }
    QQuickItem* prev = nullptr;
    for (const LayoutState::Child& c : s.children) {
        if (!c.item || &c == header || &c == footer)
            continue;
        if (c.item->parentItem() != content) {
            c.item->setParentItem(content);
            c.entry->xf->inLayout = false;
            els.placeAfterReparent(*c.entry);
        }
        if (prev)
            c.item->stackAfter(prev);
        prev = c.item;
    }
}

void attachContent(Elements& els, ElementEntry& host, ElementEntry& child, quint32 index)
{
    int to;
    insertChild(layoutState(host), host, child, index, to);
    placeChildren(els, host);
}

void detachContent(Elements& els, ElementEntry& host, ElementEntry& child)
{
    LayoutState& s = layoutState(host);
    const int pos = positionOf(s, child.item);
    if (pos < 0)
        return;
    s.children.erase(s.children.begin() + pos);
    child.item->setParentItem(nullptr);
    placeChildren(els, host); // the roles of a Page follow their indices
}

bool setRoleIndex(Elements& els, ElementEntry& n, int LayoutState::*member, const Value& v)
{
    LayoutState& s = layoutState(n);
    s.*member = int(v.i);
    if (!s.children.empty())
        placeChildren(els, n);
    return true;
}

bool setHeader(Elements& els, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    return setRoleIndex(els, n, &LayoutState::header, v);
}

bool setFooter(Elements& els, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    return setRoleIndex(els, n, &LayoutState::footer, v);
}

// ScrollView: the offset in logical pixels, clamped by the QML to the content.
bool setScrollPosition(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    callQml(n.item, "vlqtSetPosition", double(v.f[0]), double(v.f[1]));
    return true;
}

// ---------------------------------------------------------------------------------------------
// SplitView

// Puts the preferred sizes of SIZES on the pane slots (an entry <= 0, a missing one: Qt's own size).
void applySizes(ElementEntry& host)
{
    const LayoutState& s = layoutState(host);
    for (size_t i = 0; i < s.children.size(); ++i) {
        const float size = i < s.sizes.size() && s.sizes[i] > 0 ? s.sizes[i] : -1.f;
        if (QQuickItem* slot = s.children[i].item ? s.children[i].item->parentItem() : nullptr)
            callQml(host.item, "vlqtSetPreferred", object(slot), double(size));
    }
}

// A later pane is drawn over an earlier one (an element wider than its slot reaches into the next pane): the z of a slot is its index. Qt's
// own stacking follows insertItem / moveItem in no order we rely on, so every attach, move and detach sets it again.
void stackPanes(ElementEntry& host)
{
    const LayoutState& s = layoutState(host);
    for (size_t i = 0; i < s.children.size(); ++i)
        if (QQuickItem* slot = s.children[i].item ? s.children[i].item->parentItem() : nullptr)
            slot->setZ(qreal(i));
}

// Wraps the child's item in a pane slot (made by the QML, which owns it); the slot's implicit size is the child's frame.
QQuickItem* makeSlot(Elements& els, ElementEntry& host, ElementEntry& child)
{
    QVariant made;
    QMetaObject::invokeMethod(host.item, "vlqtMakeSlot", Q_RETURN_ARG(QVariant, made));
    auto* slot = qobject_cast<QQuickItem*>(made.value<QObject*>());
    Q_ASSERT(slot);
    QQuickItem* item = child.item;
    auto frame = [slot, item] { setImplicitFrame(slot, item->width(), item->height()); };
    QObject::connect(item, &QQuickItem::widthChanged, slot, frame);
    QObject::connect(item, &QQuickItem::heightChanged, slot, frame);
    frame();
    item->setParentItem(slot);
    child.xf->inLayout = false;
    els.placeAfterReparent(child); // x/y = -anchor, like in a Group
    return slot;
}

void attachPane(Elements& els, ElementEntry& host, ElementEntry& child, quint32 index)
{
    LayoutState& s = layoutState(host);
    int to;
    const int pos = insertChild(s, host, child, index, to);
    if (pos >= 0) {
        if (pos != to)
            callQml(host.item, "vlqtMove", pos, to);
    } else {
        QQuickItem* slot = makeSlot(els, host, child);
        callQml(host.item, "vlqtInsert", to, object(slot));
    }
    stackPanes(host);
    applySizes(host);
}

void detachPane(Elements&, ElementEntry& host, ElementEntry& child)
{
    LayoutState& s = layoutState(host);
    const int pos = positionOf(s, child.item);
    if (pos < 0)
        return;
    QQuickItem* slot = child.item->parentItem();
    s.children.erase(s.children.begin() + pos);
    callQml(host.item, "vlqtTake", pos);
    child.item->setParentItem(nullptr);
    slot->deleteLater();
    stackPanes(host);
    applySizes(host);
}

bool setSizes(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    LayoutState& s = layoutState(n);
    s.sizes.resize(v.floatCount);
    if (v.floatCount)
        std::memcpy(s.sizes.data(), v.floats, size_t(v.floatCount) * sizeof(float)); // the buffer is not aligned for float
    applySizes(n);
    return true;
}

bool setSplitOrientation(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    if (!checkEnum<Qt::Horizontal, Qt::Vertical>(v, err) || !writeQml(n.item, rp, v.i, err))
        return false;
    applySizes(n); // the sizes count along the new orientation
    return true;
}

// ---------------------------------------------------------------------------------------------
// Property tables

PropDef enabled() { return {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"}; }
PropDef padding() { return {VLQT_PROPERTY_PADDING, VLQT_VALUE_TYPE_F32, setQmlReal, "vlqtPadding"}; }

TypeDef container(quint16 id, const char* name, const char* qml, std::vector<PropDef> props)
{
    TypeDef t{id, name, qml, std::move(props)};
    t.autoSize = AutoSize::Always;
    t.styled = true;
    t.container = true; // the debug overlay measures its children
    t.attachChild = attachContent;
    t.detachChild = detachContent;
    return t;
}

} // namespace

TypeDef frameType()
{
    return container(VLQT_ELEMENT_TYPE_FRAME, "FRAME", kFrameQml, {padding(), enabled()});
}

TypeDef paneType()
{
    return container(VLQT_ELEMENT_TYPE_PANE, "PANE", kPaneQml, {padding(), enabled()});
}

TypeDef groupBoxType()
{
    return container(VLQT_ELEMENT_TYPE_GROUP_BOX, "GROUP_BOX", kGroupBoxQml,
        {{VLQT_PROPERTY_TITLE, VLQT_VALUE_TYPE_STRING, setQmlString, "title"}, padding(), enabled()});
}

TypeDef pageType()
{
    return container(VLQT_ELEMENT_TYPE_PAGE, "PAGE", kPageQml,
        {{VLQT_PROPERTY_TITLE, VLQT_VALUE_TYPE_STRING, setQmlString, "title"},
         {VLQT_PROPERTY_HEADER, VLQT_VALUE_TYPE_I32, setHeader, nullptr},
         {VLQT_PROPERTY_FOOTER, VLQT_VALUE_TYPE_I32, setFooter, nullptr},
         padding(), enabled()});
}

TypeDef scrollViewType()
{
    return container(VLQT_ELEMENT_TYPE_SCROLL_VIEW, "SCROLL_VIEW", kScrollViewQml,
        {{VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_VEC2, setScrollPosition, nullptr},
         {VLQT_PROPERTY_HORIZONTAL_SCROLL_BAR, VLQT_VALUE_TYPE_I32, setQmlEnum<0, 1, 2>, "vlqtHorizontalPolicy"},
         {VLQT_PROPERTY_VERTICAL_SCROLL_BAR, VLQT_VALUE_TYPE_I32, setQmlEnum<0, 1, 2>, "vlqtVerticalPolicy"},
         {VLQT_PROPERTY_SCROLL_BAR_KIND, VLQT_VALUE_TYPE_I32, setQmlEnum<0, 1>, "vlqtKind"},
         padding(), enabled()});
}

TypeDef splitViewType()
{
    TypeDef t = container(VLQT_ELEMENT_TYPE_SPLIT_VIEW, "SPLIT_VIEW", kSplitViewQml,
        {{VLQT_PROPERTY_ORIENTATION, VLQT_VALUE_TYPE_I32, setSplitOrientation, "orientation"},
         {VLQT_PROPERTY_SIZES, VLQT_VALUE_TYPE_F32_ARRAY, setSizes, nullptr},
         enabled()});
    t.attachChild = attachPane;
    t.detachChild = detachPane;
    return t;
}

} // namespace vlqt
