#include "scene/key_handler.h"
#include "offscreen/offscreen.h"
#include "protocol.h"
#include "window/focus_release.h"

#include <QtCore/QEvent>
#include <QtGui/QKeyEvent>
#include <QtQuick/QQuickItem>
#include <QtQuick/QQuickWindow>

namespace vlqt {

namespace {

// Live handlers, so the press rule of FocusRelease skips its search in a scene without a Key node.
int s_instances = 0;

// The Key handlers of item: its QObject children (the class has no Q_OBJECT, so no findChildren).
QList<KeyHandler*> handlersOf(const QQuickItem* item)
{
    QList<KeyHandler*> out;
    for (QObject* child : item->children())
        if (auto* h = dynamic_cast<KeyHandler*>(child))
            out.append(h);
    return out;
}

} // namespace

KeyHandler::KeyHandler(QQuickItem* item) : QObject(item), item_(item)
{
    ++s_instances;
    // The key events of the item itself and of the items inside it that leave them (Qt delivers a key event to the
    // item with the active focus, then to its parents).
    item->installEventFilter(this);
}

KeyHandler::~KeyHandler()
{
    --s_instances;
    // An item that is deleted with its handler is gone before this runs (item_ is null) and Qt moves the focus itself.
    QQuickItem* item = item_;
    if (!item || !item->window())
        return;
    // Another Key handler on the item keeps the focus where it is.
    for (KeyHandler* h : handlersOf(item))
        if (h != this)
            return;
    QQuickItem* f = item->window()->activeFocusItem();
    if (f && (f == item || item->isAncestorOf(f)))
        offscreen::releaseFocus(item->window());
}

bool KeyHandler::any()
{
    return s_instances > 0;
}

bool KeyHandler::isKeyElement(const QQuickItem* item)
{
    return !handlersOf(item).isEmpty();
}

bool KeyHandler::takesFocusOnPress(const QQuickItem* item)
{
    for (const KeyHandler* h : handlersOf(item))
        if (h->focusOnPress)
            return true;
    return false;
}

void KeyHandler::takeFocus()
{
    if (item_)
        item_->forceActiveFocus(Qt::OtherFocusReason);
}

bool KeyHandler::focused() const
{
    QQuickItem* item = item_;
    QQuickWindow* window = item ? item->window() : nullptr;
    if (!window)
        return false;
    QQuickItem* f = window->activeFocusItem();
    if (!f || (f != item && !item->isAncestorOf(f)))
        return false;
    // Qt keeps the active focus item of a window that went to the background.
    return FocusRelease::windowHasFocus(window);
}

QVector<KeyHandler::Record> KeyHandler::takeRecords()
{
    QVector<Record> out;
    out.swap(records_);
    return out;
}

void KeyHandler::cancel()
{
    records_.clear();
}

void KeyHandler::record(const QKeyEvent& e)
{
    if (records_.size() >= kMaxRecords)
        return;
    Record r;
    r.key = e.key();
    r.modifiers = quint32(e.modifiers());
    r.flags = (e.type() == QEvent::KeyRelease ? quint32(VLQT_KEY_RECORD_RELEASE) : 0u) | (e.isAutoRepeat() ? quint32(VLQT_KEY_RECORD_AUTO_REPEAT) : 0u);
    records_.append(r);
}

bool KeyHandler::eventFilter(QObject* o, QEvent* e)
{
    if (o == item_ && (e->type() == QEvent::KeyPress || e->type() == QEvent::KeyRelease)) {
        auto* ke = static_cast<QKeyEvent*>(e);
        // This filter runs first of the filters of the item and stops the event, so it records for every Key handler of
        // the item.
        for (KeyHandler* h : handlersOf(item_))
            h->record(*ke);
        ke->accept();
        return true;
    }
    return QObject::eventFilter(o, e);
}

} // namespace vlqt
