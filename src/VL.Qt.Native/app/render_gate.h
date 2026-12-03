// The render gate of the pump: at most one render per window and pump, and only inside it. Qt GUI thread, windows
// only: an offscreen scene renders when offscreen/offscreen_render.cpp drives it. The change count of a scene is in
// app/scene_change.h.
#pragma once

#include <QtCore/QObject>

#include <functional>
#include <utility>
#include <vector>

class QQuickWindow;

namespace vlqt {

// At most one render per pump, and only inside the pump. With the basic loop Qt renders on UpdateRequest,
// which vvvv's Win32 message loop also delivers between two pumps. A MultiEffect source (layer) requests a second,
// redundant render right after each one (frame interval ~0.9 ms, "1100 fps"). Requests outside the pump or after
// this pump's render are swallowed and delivered once at the end of the next pump. The pump never waits for VSync.
// several vvvv apps (entry points) pump the one QGuiApplication, each once per vvvv frame. Only the windows of the
// pumping app may render (the others are blocked and keep their request for their own app's pump), so each window
// still renders at most once per vvvv frame instead of once per app.
class RenderGate : public QObject
{
public:
    // Child of the window; the caller installs it as the window's event filter.
    explicit RenderGate(QQuickWindow* window);
    ~RenderGate() override;

    // Qt rendered this window in the last pump (and so polished its items). Valid until the next pump starts.
    bool rendered() const { return m_rendered; }

    // The render of this window waits inside a pump while hold returns true (the scene's size or dpr changed after C#
    // read it: window/window.cpp). It stays pending and renders in the pump after C# has read the new values.
    void setHold(std::function<bool()> hold) { m_hold = std::move(hold); }

    // all = every window may render; else only the given gates (the windows of the pumping app).
    static void beginPump(bool all, RenderGate* const* active, int count);
    static void endPump();
    static bool inPump() { return s_inPump; }
    // Frames of all windows rendered outside the pump since the start (test: vlqt_test_frames_outside_pump).
    static unsigned framesOutsidePump() { return s_framesOutsidePump; }

    // One VSync waiter (platform::oneVsyncWaiterPerPump, X11): of the windows with VSync only the waiter swaps with
    // interval 1, the others with 0, so one pump waits for one refresh instead of one per window. The interval is set
    // at the window's frame (its context current). The waiter keeps the role while it renders; a window that renders
    // while there is no waiter or the waiter is not exposed (hidden, minimized, destroyed) takes it at once, and at the
    // end of a pump in which the waiter did not render but another VSync window did, that window takes it for its next
    // frame. Qt sets the format's interval again at every makeCurrent, so the role's interval is set at every frame.
    // The role's interval of this window: -1 = none (Qt's from the format: VSync off, or not X11), else 0 or 1.
    int swapInterval() const { return m_swapInterval; }
    // Test: the driver's swap interval of the window read right before its last swap (-1 = not read: no role, no
    // read-back in the driver, or no frame since startDriverIntervalRecording).
    int driverSwapInterval() const { return m_driverSwapInterval; }
    static void startDriverIntervalRecording() { s_recordDriverInterval = true; }

    // Windows' modal size/move loop of a window runs (WM_ENTERSIZEMOVE to WM_EXITSIZEMOVE, platform/platform_win.cpp).
    // An Expose outside the pump then waits for the next pump: rendered inside the window procedure of the size loop,
    // QRhi D3D11 waited up to its 1 s timeout for the frame latency object in beginFrame, and the frame stood still.
    static void setSizeMove(bool on) { s_sizeMove = on; }

    // Input delivered at the host frame start (vlqt_app_deliver_input) renders nothing: update requests are
    // swallowed as outside every pump, and an Expose is deferred to the next pump as well.
    class DeliveryScope
    {
    public:
        DeliveryScope() { s_delivering = true; }
        ~DeliveryScope() { s_delivering = false; }
        DeliveryScope(const DeliveryScope&) = delete;
        DeliveryScope& operator=(const DeliveryScope&) = delete;
    };

protected:
    bool eventFilter(QObject* o, QEvent* e) override;

private:
    QQuickWindow* m_window;
    bool m_pending = false, m_rendered = false, m_everRendered = false;
    bool m_blocked = false; // this pump belongs to another app
    std::function<bool()> m_hold;
    int m_swapInterval = -1;
    int m_driverSwapInterval = -1;
    bool holds() const { return m_hold && m_hold(); }
    void applyVsyncRole();
    static void handOverVsyncWait();
    static inline RenderGate* s_vsyncWaiter = nullptr;
    static inline int s_oneVsyncWaiter = -1; // platform::oneVsyncWaiterPerPump, -1 = not asked yet
    static inline bool s_recordDriverInterval = false; // test only: a read-back per frame costs a driver call
    static inline bool s_inPump = false;
    static inline bool s_delivering = false; // vlqt_app_deliver_input
    static inline bool s_sizeMove = false;   // setSizeMove
    static inline unsigned s_framesOutsidePump = 0;
    static inline std::vector<RenderGate*> s_gates;
};

} // namespace vlqt
