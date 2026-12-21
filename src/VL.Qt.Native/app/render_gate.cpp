#include "app/render_gate.h"
#include "app/log.h"
#include "platform/platform.h"

#include <QtCore/QCoreApplication>
#include <QtCore/QEvent>
#include <QtQuick/QQuickWindow>

#include <algorithm>

namespace vlqt {

RenderGate::RenderGate(QQuickWindow* window) : QObject(window), m_window(window)
{
    s_gates.push_back(this);
    // Every render inside the pump counts, also one started by an Expose (basic loop renders it directly).
    connect(window, &QQuickWindow::beforeSynchronizing, this, [this] {
        m_everRendered = true;
        if (!s_inPump)
            s_framesOutsidePump++;
        if (s_inPump && !m_blocked)
            m_rendered = true;
        applyVsyncRole();
    }, Qt::DirectConnection);
    // Test: the driver's interval right before the swap (endFrame follows afterRendering), after every makeCurrent of Qt.
    connect(window, &QQuickWindow::afterRendering, this, [this] {
        if (s_recordDriverInterval && m_swapInterval >= 0)
            m_driverSwapInterval = platform::swapInterval(*m_window);
    }, Qt::DirectConnection);
}

RenderGate::~RenderGate()
{
    s_gates.erase(std::remove(s_gates.begin(), s_gates.end(), this), s_gates.end());
    if (s_vsyncWaiter == this)
        s_vsyncWaiter = nullptr;
}

void RenderGate::applyVsyncRole()
{
    if (s_oneVsyncWaiter < 0)
        s_oneVsyncWaiter = platform::oneVsyncWaiterPerPump() ? 1 : 0;
    if (!s_oneVsyncWaiter || m_window->requestedFormat().swapInterval() <= 0)
        return;
    if (!s_vsyncWaiter || !s_vsyncWaiter->m_window->isExposed())
        s_vsyncWaiter = this;
    const int interval = s_vsyncWaiter == this ? 1 : 0;
    // Every frame: Qt sets the format's interval (1) again in each makeCurrent of the window's context (seen with
    // NVIDIA's GLX: once per frame and window), and beforeSynchronizing comes after that makeCurrent (beginFrame).
    if (!platform::setSwapInterval(*m_window, interval)) {
        // The first call is the waiter's, so nothing has changed yet: all VSync windows keep Qt's interval. Without GLX
        // swap control (WSLg: Mesa without DRI) Qt cannot set one either and no swap waits; with Qt's EGL integration
        // (xcb_egl) several VSync windows still divide the frame rate.
        s_oneVsyncWaiter = 0;
        s_vsyncWaiter = nullptr;
        log::emitLog(1, "vlqt.gpu", "X11: the swap interval of a window cannot be set (no GLX swap control), every VSync "
                                    "window keeps the driver's; with Qt's EGL integration (xcb_egl) several VSync windows "
                                    "divide the frame rate");
        return;
    }
    if (interval == 0 && m_swapInterval < 0) {
        static bool s_logged = false;
        if (!s_logged)
            log::emitLog(1, "vlqt.gpu", "X11: of several VSync windows one waits for the refresh, the others present "
                                        "without waiting (they may tear on a monitor with another refresh rate)");
        s_logged = true;
    }
    m_swapInterval = interval;
}

// The waiter did not render in this pump (nothing changed in its scene) while another VSync window did: no window waited.
// The window that rendered waits from its next frame on. Not when the waiter belongs to another app's pump (blocked):
// each vvvv app pumps once per vvvv frame, so one waiting window per vvvv frame is enough.
void RenderGate::handOverVsyncWait()
{
    RenderGate* waiter = s_vsyncWaiter;
    if (!waiter || waiter->m_blocked || waiter->m_rendered)
        return;
    for (RenderGate* g : s_gates) {
        if (g != waiter && !g->m_blocked && g->m_rendered && g->m_swapInterval >= 0) {
            s_vsyncWaiter = g;
            return;
        }
    }
}

void RenderGate::beginPump(bool all, RenderGate* const* active, int count)
{
    s_inPump = true;
    for (RenderGate* g : s_gates)
        g->m_blocked = !all;
    for (int i = 0; i < count; i++)
        active[i]->m_blocked = false;
    for (RenderGate* g : s_gates)
        if (!g->m_blocked)
            g->m_rendered = false;
}

void RenderGate::endPump()
{
    for (RenderGate* g : s_gates) {
        if (!g->m_blocked && g->m_pending && !g->m_rendered) {
            QEvent request(QEvent::UpdateRequest);
            QCoreApplication::sendEvent(g->m_window, &request);
        }
    }
    handOverVsyncWait();
    for (RenderGate* g : s_gates)
        g->m_blocked = false;
    s_inPump = false;
}

bool RenderGate::eventFilter(QObject* o, QEvent* e)
{
    if (e->type() == QEvent::UpdateRequest) {
        if (!s_inPump || m_blocked || m_rendered || holds()) {
            m_pending = true;
            return true;
        }
        m_pending = false;
    } else if (e->type() == QEvent::Expose && m_window->isExposed()
               && (s_inPump ? m_blocked || m_rendered || holds() : s_delivering || s_sizeMove || !m_everRendered)) {
        // Re-expose after this pump's render (XWayland sends two Expose on show), the initial Expose outside the pump
        // (Windows: on show) and an Expose during Windows' size/move loop (setSizeMove) render once in the pump
        // instead. Later Expose outside the pump still renders directly, except during the input delivery of the frame
        // start; un-expose always passes.
        m_pending = true;
        return true;
    }
    return QObject::eventFilter(o, e);
}

} // namespace vlqt
