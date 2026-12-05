// Windows part of platform/platform.h. Qt private API (list: elements/elements.h): QD3D11SwapChain
// (qrhid3d11_p.h) and QQuickWindowPrivate::swapchain (qquickwindow_p.h) in hookFrames.
#include "platform/platform.h"
#include "app/log.h"
#include "app/render_gate.h"
#include "diagnostics/sizemove_trace.h"

#include <QtCore/QAbstractNativeEventFilter>
#include <QtCore/QByteArray>
#include <QtCore/QFileInfo>
#include <QtCore/QString>
#include <QtGui/QGuiApplication>
#include <QtGui/QWindow>
#include <QtGui/private/qrhid3d11_p.h>
#include <QtQuick/QQuickWindow>
#include <QtQuick/QSGRendererInterface>
#include <QtQuick/private/qquickwindow_p.h>

#include <windows.h>

namespace {

bool isQtWindow(HWND hwnd)
{
    for (QWindow* w : QGuiApplication::topLevelWindows())
        if (w->handle() && reinterpret_cast<HWND>(w->winId()) == hwnd)
            return true;
    return false;
}

// vvvv's main thread runs a WinForms message loop. Its PreTranslateMessage hands every key message for a
// non-WinForms HWND (our Qt windows) to IsDialogMessage(root), which takes Enter, Tab, Escape and the arrow keys for
// dialog navigation unless the window asks for them via WM_GETDLGCODE. Qt answers 0 (DefWindowProc), so Enter never
// reached a TextField or SpinBox (commit only on focus loss). Qt does its own focus handling: want all keys.
class DialogCodeFilter : public QAbstractNativeEventFilter
{
public:
    bool nativeEventFilter(const QByteArray&, void* message, qintptr* result) override
    {
        const auto* msg = static_cast<const MSG*>(message);
        if (msg->message != WM_GETDLGCODE || !isQtWindow(msg->hwnd))
            return false;
        *result = DLGC_WANTALLKEYS | DLGC_WANTARROWS | DLGC_WANTTAB | DLGC_WANTCHARS;
        return true;
    }
};

// Windows' modal size/move loop (a drag on the frame or title bar) renders an Expose of a Qt window in the next pump
// instead of inside the window procedure (app/render_gate.h, setSizeMove).
class SizeMoveFilter : public QAbstractNativeEventFilter
{
public:
    bool nativeEventFilter(const QByteArray&, void* message, qintptr*) override
    {
        const UINT m = static_cast<const MSG*>(message)->message;
        if (m == WM_ENTERSIZEMOVE || m == WM_EXITSIZEMOVE)
            vlqt::RenderGate::setSizeMove(m == WM_ENTERSIZEMOVE);
        return false;
    }
};

// A press on the title bar or a border of a Qt window starts Windows' modal size/move loop in DefWindowProc, which
// returns only when the drag ends. Dispatched by processEvents, the drag ran inside the pump: vvvv stood still and the
// content kept its last frame, while the same press dispatched by vvvv's message loop lets vvvv's frames go on. Inside
// the pump the press is held back and posted again after it (platform::afterPump), so vvvv's loop dispatches it a few
// milliseconds later; a drag of a press released meanwhile ends at once. A host whose messages reach Qt only in the
// pump gets the posted press in the next pump, and there it passes.
class FrameDragFilter : public QAbstractNativeEventFilter
{
public:
    bool nativeEventFilter(const QByteArray&, void* message, qintptr*) override
    {
        const auto* msg = static_cast<const MSG*>(message);
        if (msg->message != WM_NCLBUTTONDOWN || !startsDrag(msg->wParam))
            return false;
        if (msg->hwnd == s_posted.hwnd && msg->wParam == s_posted.wParam && msg->lParam == s_posted.lParam) {
            s_posted = {};
            return false;
        }
        if (!vlqt::RenderGate::inPump() || !isQtWindow(msg->hwnd))
            return false;
        s_held = *msg;
        return true;
    }

    static void postHeld()
    {
        if (!s_held.hwnd)
            return;
        if (PostMessageW(s_held.hwnd, s_held.message, s_held.wParam, s_held.lParam))
            s_posted = s_held;
        s_held = {};
    }

private:
    static bool startsDrag(WPARAM hit) { return hit == HTCAPTION || (hit >= HTLEFT && hit <= HTBOTTOMRIGHT); }

    static inline MSG s_held = {};   // held back in this pump
    static inline MSG s_posted = {}; // posted after the pump, passes once
};

} // namespace

namespace vlqt::platform {

void prepareBeforeApp()
{
    QQuickWindow::setGraphicsApi(QSGRendererInterface::Direct3D11);
}

void initAfterApp(QGuiApplication& app)
{
    // A static: its destructor removes it from the app at DLL detach.
    static DialogCodeFilter dialogCodeFilter;
    app.installNativeEventFilter(&dialogCodeFilter);
    static SizeMoveFilter sizeMoveFilter;
    app.installNativeEventFilter(&sizeMoveFilter);
    static FrameDragFilter frameDragFilter;
    app.installNativeEventFilter(&frameDragFilter);
    vlqt::sizemove::install(app);
}

void afterPump()
{
    FrameDragFilter::postHeld();
}

// The Win32 process environment, not the CRT copy (qgetenv): the .NET host sets the variable at run time.
bool testSyntheticInputOnly()
{
    wchar_t v[4] = {};
    return GetEnvironmentVariableW(L"VLQT_TEST_SYNTHETIC_INPUT", v, 4) == 1 && v[0] == L'1';
}

// QRhiD3D11 waits up to 1 s for the frame latency waitable object in beginFrame, and always in the first frame after
// createOrResize (lastFrameLatencyWaitSlot = -1, qrhid3d11.cpp). While a border is dragged every step resizes; after
// one or two seconds of a drag that wait timed out at every resize (presumably ResizeBuffers drops queued frames whose
// releases of the object never come), so the pump stood 1 s per step and the window frame followed the mouse once a
// second. With QT_D3D_MAX_FRAME_LATENCY=0 (no object) the drag was smooth. The first frame after a resize therefore
// only takes a release that is there and renders without waiting; the next frames wait as usual, for the frame
// presented before them. The D3D11 swap chain presents every frame itself.
void hookFrames(QQuickWindow& window)
{
    // beforeFrameBegin comes after createOrResize and right before beginFrame (qsgrenderloop.cpp, basic loop).
    QObject::connect(&window, &QQuickWindow::beforeFrameBegin, &window, [w = &window] {
        QRhi* rhi = w->rhi();
        QRhiSwapChain* swapChain = QQuickWindowPrivate::get(w)->swapchain;
        if (!rhi || rhi->backend() != QRhi::D3D11 || !swapChain)
            return;
        auto* d3d = static_cast<QD3D11SwapChain*>(swapChain);
        if (!d3d->frameLatencyWaitableObject || d3d->lastFrameLatencyWaitSlot != -1)
            return;
        WaitForSingleObjectEx(d3d->frameLatencyWaitableObject, 0, TRUE);
        d3d->lastFrameLatencyWaitSlot = d3d->currentFrameSlot;
    }, Qt::DirectConnection);
}

// D3D11: each window waits in its own beginFrame for the same refresh (docs/design/timing.md), nothing divides.
bool oneVsyncWaiterPerPump()
{
    return false;
}

bool setSwapInterval(QQuickWindow&, int)
{
    return false;
}

int swapInterval(QQuickWindow&)
{
    return -1;
}

// QWindow::setGeometry does not work right after setFlags (Qt still has the old frame margins and a stale cached
// geometry; frame on: the new style only takes effect later, the outer rect stays = old client rect). So the outer
// rect for the unchanged client rect is computed from the new style (AdjustWindowRectExForDpi, includes the invisible
// resize borders) and set with SWP_FRAMECHANGED; Qt follows from WM_NCCALCSIZE/WM_MOVE/WM_SIZE.
void setFrameless(QQuickWindow& window, bool on, bool keepClientRect)
{
    const Qt::WindowFlags flags = on ? (window.flags() | Qt::FramelessWindowHint) : (window.flags() & ~Qt::FramelessWindowHint);
    if (!keepClientRect) {
        window.setFlags(flags);
        return;
    }
    const HWND hwnd = reinterpret_cast<HWND>(window.winId());
    RECT c {};
    GetClientRect(hwnd, &c);
    MapWindowPoints(hwnd, nullptr, reinterpret_cast<POINT*>(&c), 2);
    window.setFlags(flags);
    RECT r = c;
    const DWORD style = DWORD(GetWindowLongPtrW(hwnd, GWL_STYLE)), exStyle = DWORD(GetWindowLongPtrW(hwnd, GWL_EXSTYLE));
    AdjustWindowRectExForDpi(&r, style, FALSE, exStyle, GetDpiForWindow(hwnd));
    SetWindowPos(hwnd, nullptr, r.left, r.top, r.right - r.left, r.bottom - r.top,
        SWP_FRAMECHANGED | SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_NOACTIVATE);
}

// Qt moves and sizes the native window synchronously, so the order does not matter here.
void setFrameGeometry(QQuickWindow& window, const QPoint& framePos, const QSize& size)
{
    window.setFramePosition(framePos);
    window.resize(size);
}

// NTFS paths are case-insensitive.
QString pathKey(const QFileInfo& file)
{
    return file.canonicalFilePath().toLower();
}

} // namespace vlqt::platform

// Unload hook. At process exit (reserved != null) the CLR is already gone when Qt's static destructors log, and
// vlqt.dll detaches before Qt6Core (it depends on it): cut the managed callback, the message handler stays (the DLL
// stays mapped). FreeLibrary (reserved == null) also removes the message handler, which would point into unmapped code.
// Unloading QtNative is not supported otherwise (docs/contributing/architecture.md, Lifetime).
BOOL WINAPI DllMain(HINSTANCE, DWORD reason, LPVOID reserved)
{
    if (reason == DLL_PROCESS_DETACH)
        vlqt::log::detach(reserved == nullptr);
    return TRUE;
}
