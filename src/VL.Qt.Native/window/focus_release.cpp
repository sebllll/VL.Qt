#include "window/focus_release.h"
#include "elements/element_types.h"
#include "offscreen/offscreen.h"
#include "scene/key_handler.h"
#include "user_qml/qml_item.h"

#include <QtCore/QEvent>
#include <QtGui/QEventPoint>
#include <QtGui/QKeyEvent> // also QPointerEvent
#include <QtQuick/QQuickItem>
#include <QtQuick/QQuickWindow>

#include <algorithm>
#include <vector>

namespace vlqt {

namespace {

// The innermost visible item at or below item that takes the focus on a press at scenePos, of siblings the one on top
// (z order, later siblings first); children come before the item itself.
QQuickItem* keyElementAt(QQuickItem* item, const QPointF& scenePos)
{
    if (!item->isVisible())
        return nullptr;
    const QPointF local = item->mapFromScene(scenePos);
    const bool inside = item->contains(local);
    if (item->clip() && !inside)
        return nullptr;
    std::vector<QQuickItem*> children;
    for (QQuickItem* child : item->childItems())
        children.push_back(child);
    std::stable_sort(children.begin(), children.end(), [](const QQuickItem* a, const QQuickItem* b) { return a->z() < b->z(); });
    for (auto it = children.rbegin(); it != children.rend(); ++it)
        if (QQuickItem* hit = keyElementAt(*it, scenePos))
            return hit;
    return inside && KeyHandler::takesFocusOnPress(item) ? item : nullptr;
}

} // namespace

FocusRelease::FocusRelease(QQuickWindow* window) : QObject(window), m_window(window) {}

bool FocusRelease::eventFilter(QObject* o, QEvent* e)
{
    switch (e->type()) {
    case QEvent::FocusIn:
        if (o == m_window) {
            m_focused = true;
            QQuickItem* item = m_restore;
            m_restore = nullptr;
            if (item && item->window() == m_window && KeyHandler::isKeyElement(item))
                item->forceActiveFocus(Qt::ActiveWindowFocusReason);
        }
        break;
    case QEvent::FocusOut:
        if (o == m_window)
            m_focused = false;
        break;
    case QEvent::KeyPress: {
        auto* ke = static_cast<QKeyEvent*>(e);
        if (ke->key() == Qt::Key_Escape && (ke->modifiers() & ~Qt::KeypadModifier) == Qt::NoModifier) {
            if (QQuickItem* owner = focusOwner(); owner && discardEdit(owner)) {
                release();
                return true;
            }
        }
        break;
    }
    case QEvent::MouseButtonPress:
    case QEvent::MouseButtonDblClick:
    case QEvent::TouchBegin:
    case QEvent::TouchUpdate:
    case QEvent::TabletPress: {
        QQuickItem* owner = focusOwner();
        m_restore = nullptr; // a press decides the focus
        const auto* pe = static_cast<QPointerEvent*>(e);
        for (const QEventPoint& p : pe->points()) {
            if (p.state() != QEventPoint::State::Pressed)
                continue;
            if (owner && !owner->contains(owner->mapFromScene(p.scenePosition()))) {
                release();
                owner = nullptr;
            }
            focusKeyElement(p.scenePosition());
        }
        break;
    }
    default:
        break;
    }
    return QObject::eventFilter(o, e);
}

bool FocusRelease::windowHasFocus(const QQuickWindow* window)
{
    const FocusRelease* filter = of(window);
    return filter && filter->m_focused;
}

FocusRelease* FocusRelease::of(const QQuickWindow* window)
{
    for (QObject* child : window->children())
        if (auto* filter = dynamic_cast<FocusRelease*>(child))
            return filter;
    return nullptr;
}

// Press rule of the Key handler (focus_release.h).
void FocusRelease::focusKeyElement(const QPointF& scenePos)
{
    if (!KeyHandler::any())
        return;
    QQuickItem* target = keyElementAt(m_window->contentItem(), scenePos);
    if (!target)
        return;
    QQuickItem* f = m_window->activeFocusItem();
    if (f && (f == target || target->isAncestorOf(f)))
        return;
    target->forceActiveFocus(Qt::MouseFocusReason);
}

// The element that holds the active focus: the user QML element around it, else its innermost Control / TextField
// ancestor (a SpinBox gives the focus to its contentItem), else the item itself. nullptr if nothing below the root has
// the focus. A user QML element is one owner as a whole, so a press on another part of the same widget keeps the focus.
QQuickItem* FocusRelease::focusOwner() const
{
    QQuickItem* f = m_window->activeFocusItem();
    if (!f || f == m_window->contentItem())
        return nullptr;
    QQuickItem* control = nullptr;
    for (QQuickItem* i = f; i && i != m_window->contentItem(); i = i->parentItem()) {
        if (qobject_cast<QmlItem*>(i))
            return i;
        if (!control && (i->inherits("QQuickControl") || i->inherits("QQuickTextField")))
            control = i;
    }
    return control ? control : f;
}

void FocusRelease::release()
{
    vlqt::offscreen::releaseFocus(m_window);
    m_restore = nullptr; // released on purpose: nothing comes back with the window
}

} // namespace vlqt

namespace vlqt::offscreen {

void releaseFocus(QQuickWindow* window)
{
    QQuickItem* root = window->contentItem();
    QQuickItem* f = window->activeFocusItem();
    if (!f || f == root)
        return;
    // A Control is a focus scope (SpinBox: the focus sits on its contentItem), clearing only the inner item keeps it
    // inside.
    QQuickItem* top = f;
    for (QQuickItem* i = f; i && i != root; i = i->parentItem()) {
        if (i->hasFocus())
            top = i;
    }
    // The Key element around the focus item comes back when a scene gets its focus back (focus_release.h).
    QQuickItem* keyItem = nullptr;
    for (QQuickItem* i = f; i && i != root && !keyItem; i = i->parentItem())
        if (vlqt::KeyHandler::isKeyElement(i))
            keyItem = i;
    if (vlqt::FocusRelease* filter = vlqt::FocusRelease::of(window))
        filter->rememberKeyFocus(keyItem);
    top->setFocus(false, Qt::OtherFocusReason);
    if (window->activeFocusItem() != root)
        root->forceActiveFocus(Qt::OtherFocusReason);
}

} // namespace vlqt::offscreen
