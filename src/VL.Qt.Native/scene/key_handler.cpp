#include "scene/key_handler.h"

#include <QtCore/QEvent>
#include <QtQuick/QQuickItem>

namespace vlqt {

KeyHandler::KeyHandler(QQuickItem* item) : QObject(item), item_(item)
{
    // TODO: Make the item focusable and install the event filter for KeyPress, KeyRelease, FocusIn and FocusOut.
}

KeyHandler::~KeyHandler() = default;

void KeyHandler::takeFocus()
{
    // TODO: Call forceActiveFocus on the item.
}

bool KeyHandler::focused() const
{
    // TODO: Return the active focus of the item or an item inside it, and the focus of its window or scene.
    return false;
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

bool KeyHandler::eventFilter(QObject* o, QEvent* e)
{
    // TODO: Record KeyPress and KeyRelease and accept them, so they do not reach the parent items.
    return QObject::eventFilter(o, e);
}

} // namespace vlqt
