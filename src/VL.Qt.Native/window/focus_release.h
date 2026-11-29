// Focus release of windows and offscreen scenes: a press outside the focused element releases the focus, Esc in a
// TextField or SpinBox element too. Qt GUI thread.
#pragma once

#include <QtCore/QObject>
#include <QtCore/QPointF>
#include <QtCore/QPointer>

class QQuickItem;
class QQuickWindow;

namespace vlqt {

// Qt Quick never takes the focus away by itself, so an input element kept it until another one was clicked.
// The focused element is the user QML element around the focus item (one owner as a whole), else its Control.
//   Esc        in a TextField or SpinBox element: discardEdit (elements/element_types.h) discards the running edit and
//              the focus is released, the key is consumed. Every other element, user QML included, receives Esc.
//   Press      (mouse, touch, tablet) outside the focused element releases the focus *before* the press is delivered:
//              a running edit is committed like on any focus loss, the press itself is delivered unchanged (a Click
//              handler still clicks, another input takes the focus on its press as before). Nothing is consumed and
//              no grab is taken, so the input handlers see the same event sequence as without the filter.
//   Enter      is not touched: the control commits and keeps the focus.
// The same filter gives the focus to an element with a Key handler (scene/key_handler.h) on a press inside it with
// FOCUS_ON_PRESS on: the innermost such element under the point, of siblings the one on top, after the release above
// and still before the press is delivered, so Click sees the press as before and an item that takes the focus on its own
// press (TextInput) gets it after that. An element that already has the focus inside keeps it.
// A scene that loses the host focus releases the focus item (offscreen::releaseFocus, so a running edit commits). If
// that item was a Key element, the filter gives it the active focus again when the scene gets the focus back, as a window
// keeps its active focus item; a press and the release by a press outside forget it.
// Deciding before delivery (hit test against the focused element) instead of after it needs no second pass and no
// queued check; a passive TapHandler on the root would only see presses that reach the root and not those taken by an
// element's handler, and it would add a handler to every pointer grab.
class FocusRelease : public QObject
{
public:
    FocusRelease(QQuickWindow* window);
    // The filter of window, nullptr if it has none (no Q_OBJECT, so no findChild).
    static FocusRelease* of(const QQuickWindow* window);
    // True while window is the focus window, an offscreen scene while it has the scene focus (FocusIn sent): Qt keeps
    // the active focus item of a window that went to the background, so that item alone does not say it.
    static bool windowHasFocus(const QQuickWindow* window);
    // Called by offscreen::releaseFocus with the Key element that held the focus (nullptr if none).
    void rememberKeyFocus(QQuickItem* item) { m_restore = item; }
protected:
    bool eventFilter(QObject* o, QEvent* e) override;
private:
    QQuickItem* focusOwner() const;
    void release();
    void focusKeyElement(const QPointF& scenePos);
    QQuickWindow* m_window;
    bool m_focused = false;
    QPointer<QQuickItem> m_restore;
};

} // namespace vlqt
