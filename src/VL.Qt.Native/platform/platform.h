// What differs between Windows and Linux at the start of Qt, in windows and in the process: one interface, one
// implementation per platform, platform_win.cpp (Windows) and platform_linux.cpp (Linux), selected in CMakeLists.txt.
// The unload hook (DllMain, ELF destructor) lives in the same two files. Qt GUI thread.
#pragma once

class QFileInfo;
class QGuiApplication;
class QPoint;
class QQuickWindow;
class QSize;
class QString;

namespace vlqt::platform {

// Before the QGuiApplication (vlqt_app_init). Windows: Qt Quick on Direct3D 11. Linux: Qt's default backend (OpenGL,
// QSG_RHI_BACKEND overrides); Mesa's D3D12 driver as the default under WSLg (checked by the helper vlqt-glprobe, with
// fallbacks), and a clear message when there is no display server.
void prepareBeforeApp();

// After the QGuiApplication. Windows: lets Enter, Tab, Esc and the arrow keys reach the Qt windows past vvvv's dialog
// navigation (WM_GETDLGCODE). Linux: registers the bundled DejaVu Sans as the app font when the system has no font.
void initAfterApp(QGuiApplication& app);

// After each pump (app/app.cpp). Windows: posts again a press on the title bar or a border of a Qt window that the pump
// held back, so the drag runs in the host's message loop and not inside the pump (platform_win.cpp). Linux: nothing.
void afterPump();

// True if VLQT_TEST_SYNTHETIC_INPUT=1 in the process environment (Windows: also when the .NET host set it at run time).
bool testSyntheticInputOnly();

// Turns the window frame on or off (Qt::FramelessWindowHint) without re-creating the window. keepClientRect: a shown
// window keeps its client rect, the frame grows or disappears around it; otherwise only the flag changes.
void setFrameless(QQuickWindow& window, bool on, bool keepClientRect);
// Moves and resizes a shown window to the outer top-left framePos (frame inclusive) and the client size, as on leaving
// fullscreen. Linux: resize first, then the position, so the last request to the window manager is frame inclusive.
void setFrameGeometry(QQuickWindow& window, const QPoint& framePos, const QSize& size);

// Hooks into the frames of an on-screen window, at creation and for the window swap. Linux: on Qt's offscreen platform
// with OpenGL a glFlush after each frame, since that platform's swapBuffers does nothing (see platform_linux.cpp).
// Windows: the first frame after a resize of the swap chain does not wait up to 1 s for the frame latency object
// (see platform_win.cpp).
void hookFrames(QQuickWindow& window);

// True if, of the windows with VSync, only one may wait for the refresh in a pump (app/render_gate.h). Linux: Qt's xcb
// platform with OpenGL, where each window's swap waits a whole refresh, one window after the other, so N VSync windows
// would run at refresh / N. Windows (D3D11) and Wayland wait for the refresh once for all windows: false.
bool oneVsyncWaiterPerPump();
// Sets the swap interval (0 or 1) of the window from its next swap on. Only during a frame of the window (between
// beforeSynchronizing and the swap). Returns false if not possible (no OpenGL, no GLX swap control; always on Windows).
bool setSwapInterval(QQuickWindow& window, int interval);
// The window's swap interval as the driver has it, read during a frame of the window like setSwapInterval; -1 = cannot
// be read (always on Windows).
int swapInterval(QQuickWindow& window);

// Identity of a file for a registry: the canonical path, case-folded where the file system ignores case (Windows).
QString pathKey(const QFileInfo& file);

} // namespace vlqt::platform
