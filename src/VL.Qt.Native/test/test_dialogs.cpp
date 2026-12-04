// Test exports of vlqt_test.h for the system dialogs (elements/type_system_dialogs.cpp; SmokeTest system-dialogs): the user's click on a
// button of a dialog that Qt Quick draws in a window of its own. Qt GUI thread.
#include "../vlqt_test.h"
#include "scene/scene.h"
#include "../app/exports.h"
#include "../device/context_lock.h"
#include "../protocol.h"

#include <QtGui/QGuiApplication>
#include <QtGui/QColor>
#include <QtGui/QImage>
#include <QtGui/QMouseEvent>
#include <QtQml/QJSEngine>
#include <QtQml/QQmlEngine>
#include <QtQuick/QQuickItem>
#include <QtQuick/QQuickWindow>

#include <string>

using vlqt::fail;
using vlqt::SceneHandle;
using vlqt::withWindow;

namespace {

// The button of a standard button (QPlatformDialogHelper::StandardButton) in a DialogButtonBox under item, through the box's
// invokable standardButton(), called from JavaScript so that no private header is needed.
QQuickItem* standardButton(QQuickItem* item, int button)
{
    if (item->inherits("QQuickDialogButtonBox")) {
        if (QQmlEngine* engine = qmlEngine(item)) {
            const QJSValue box = engine->newQObject(item);
            const QJSValue found = box.property(QStringLiteral("standardButton")).callWithInstance(box, {QJSValue(button)});
            if (auto* b = qobject_cast<QQuickItem*>(found.toQObject()))
                return b;
        }
    }
    for (QQuickItem* c : item->childItems())
        if (QQuickItem* b = standardButton(c, button))
            return b;
    return nullptr;
}

// The first visible Qt Quick window other than owner: the window of a dialog that Qt Quick draws itself.
QQuickWindow* dialogWindow(QQuickWindow* owner)
{
    for (QWindow* w : QGuiApplication::topLevelWindows()) {
        auto* q = qobject_cast<QQuickWindow*>(w);
        if (q && q != owner && q->isVisible())
            return q;
    }
    return nullptr;
}

} // namespace

extern "C" {

VLQT_API int vlqt_test_dialog_grab(vlqt_scene* p, const char* pngPath, int* width, int* height, int* frameTop, float* dpr)
{
    return withWindow(p, "vlqt_test_dialog_grab", VLQT_ERR_UNSUPPORTED, [&](SceneHandle& h) -> int {
        QQuickWindow* w = dialogWindow(h.window.get());
        if (!w)
            return fail(VLQT_ERR_NO_DATA, "test_dialog_grab: no dialog window");
        *width = w->width();
        *height = w->height();
        *frameTop = w->frameMargins().top();
        *dpr = float(w->devicePixelRatio());
        QImage img;
        {
            // As vlqt_test_window_grab: the frame of grabWindow ends without afterFrameEnd.
            vlqt::device::ContextLock lock;
            img = w->grabWindow();
            vlqt::device::releaseFrameLocks();
        }
        if (img.isNull())
            return fail(VLQT_ERR_NO_DATA, "test_dialog_grab: no image");
        if (!img.save(QString::fromUtf8(pngPath)))
            return fail(VLQT_ERR_IO, std::string("test_dialog_grab: cannot save ") + pngPath);
        return 0;
    });
}

VLQT_API int vlqt_test_dialog_click(vlqt_scene* p, int button)
{
    return withWindow(p, "vlqt_test_dialog_click", VLQT_ERR_UNSUPPORTED, [&](SceneHandle& h) -> int {
        QQuickWindow* owner = h.window.get();
        for (QWindow* w : QGuiApplication::topLevelWindows()) {
            auto* dialogWindow = qobject_cast<QQuickWindow*>(w);
            if (!dialogWindow || dialogWindow == owner || !dialogWindow->isVisible())
                continue;
            QQuickItem* b = standardButton(dialogWindow->contentItem(), button);
            if (!b || !b->isVisible() || !b->isEnabled())
                continue;
            // The user sees it: a size, inside the window, and a background and text that are not transparent (the VLQt style without
            // a style draws transparent, vl_style.h).
            const QRectF rect = b->mapRectToScene(QRectF(0, 0, b->width(), b->height()));
            if (rect.isEmpty() || !QRectF(0, 0, dialogWindow->width(), dialogWindow->height()).contains(rect))
                return fail(VLQT_ERR_NO_DATA, "test_dialog_click: button " + std::to_string(button) + " outside the dialog window");
            const auto* background = b->property("background").value<QQuickItem*>();
            const auto* label = b->property("contentItem").value<QQuickItem*>();
            if (!background || background->property("color").value<QColor>().alpha() == 0 || !label
                || label->property("color").value<QColor>().alpha() == 0)
                return fail(VLQT_ERR_NO_DATA, "test_dialog_click: button " + std::to_string(button) + " is drawn transparent");
            const QPointF local = b->mapToScene(QPointF(b->width() / 2, b->height() / 2));
            const QPointF global = dialogWindow->mapToGlobal(local);
            QMouseEvent press(QEvent::MouseButtonPress, local, local, global, Qt::LeftButton, Qt::LeftButton, Qt::NoModifier);
            QCoreApplication::sendEvent(dialogWindow, &press);
            QMouseEvent release(QEvent::MouseButtonRelease, local, local, global, Qt::LeftButton, Qt::NoButton, Qt::NoModifier);
            QCoreApplication::sendEvent(dialogWindow, &release);
            return 0;
        }
        return fail(VLQT_ERR_NO_DATA, "test_dialog_click: no dialog window with button " + std::to_string(button));
    });
}

} // extern "C"