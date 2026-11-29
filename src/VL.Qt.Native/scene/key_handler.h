/* scene/key_handler.h - the Key handler (VLQT_ELEMENT_TYPE_KEY_HANDLER): an own handler, no QML type. It makes the owner
 * item focusable, records the key presses and releases the item receives while it (or an item inside it) has the
 * keyboard focus, and reports the focus state. Records and focus go out as EVENT_KEY and EVENT_FOCUS in
 * collectHandlers (scene/handlers.cpp). Focus rules (press, TAKE_FOCUS, release, Esc, user QML): docs/design/input.md,
 * "Keyboard and focus". GUI thread.
 */
#pragma once

#include <QtCore/QObject>
#include <QtCore/QPointer>
#include <QtCore/QVector>
#include <QtCore/QtTypes>

class QKeyEvent;
class QQuickItem;

namespace vlqt {

class KeyHandler : public QObject
{
public:
    /* One EVENT_KEY payload: i32 key (Qt::Key), u32 modifiers (Qt::KeyboardModifiers), u32 flags (vlqt_key_record). */
    struct Record {
        qint32 key = 0;
        quint32 modifiers = 0;
        quint32 flags = 0;
    };
    static_assert(sizeof(Record) == 12, "EVENT_KEY payload is 12 bytes");

    /* Most records kept between two polls; further ones are dropped. */
    static constexpr int kMaxRecords = 256;

    /* QObject child of item (the item deletes it). */
    explicit KeyHandler(QQuickItem* item);
    ~KeyHandler() override;

    QQuickItem* item() const { return item_; }

    /* True while any Key handler exists. */
    static bool any();
    /* True if item has a Key handler. */
    static bool isKeyElement(const QQuickItem* item);
    /* True if item has a Key handler with FOCUS_ON_PRESS on. */
    static bool takesFocusOnPress(const QQuickItem* item);

    /* VLQT_PROPERTY_FOCUS_ON_PRESS: read by the press rule of FocusRelease (window/focus_release.h). */
    bool focusOnPress = true;

    /* TAKE_FOCUS changed from false to true: gives the item the active focus. */
    void takeFocus();
    /* EVENT_FOCUS state: the item or an item inside it has the active focus, and its window or scene has the focus. */
    bool focused() const;
    /* The records since the last call, in order; clears them. */
    QVector<Record> takeRecords();
    /* Sink change: drops the records not polled. */
    void cancel();

protected:
    bool eventFilter(QObject* o, QEvent* e) override;

private:
    void record(const QKeyEvent& e);

    QPointer<QQuickItem> item_;
    QVector<Record> records_;
};

} // namespace vlqt
