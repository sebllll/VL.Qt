# Timing

How time and the frame loop are shared between vvvv and Qt, and how the perf monitor measures one pump. Code: `src/VL.Qt.Native/app/animation_clock.cpp` (the animation driver), `src/VL.Qt/Runtime/QtPump.cs` and `QtApp.cs` (the pump), `src/VL.Qt.Native/diagnostics/` (`perf_monitor.cpp` for the hooks, `perf_stats.h` for the sample, `perf_items.cpp` for the timeline). Animation behaviour for users is on [QML elements](../user-qml.md); the numbers of the perf monitor as a user reads them are on [Diagnostics](../diagnostics.md).

## Context

vvvv runs the frame loop and Qt wants to run its own: it ticks animations from a timer and renders when a window asks for it. For deterministic animation, pause and fixed time steps, vvvv must stay the only clock and the only pace. A pump is one call of `vlqt_app_process_events_for`: it delivers events and lets the windows of one vvvv app render. Qt Quick has signals around the phases of a frame but none for the wait for the display, and the perf numbers must be cheap enough to stay on in every window, also with the overlays off.

## Design

### Clock and driver

- **A custom `QAnimationDriver`** (`VlqtAnimationDriver`), one per thread that runs animations: the main thread and each render thread ([Render threads](#render-threads)). `elapsed()` is the vvvv time counted from the start of the driver; vvvv calls `vlqt_app_advance_animations` once per frame before the events are processed. Qt animations run through the driver, so pause and fixed time steps stay consistent. A keep-alive animation timer keeps Qt from stopping the driver when no animation runs, because Qt takes the wall clock for a stopped driver.
- **`IFrameClock` is the only time source.** Qt has no clock of its own; the driver passes vvvv's time through. All scenes share this one clock. A pause or time offset per scene is done with values from vvvv.
- **The driver never runs backwards.** QtNative ignores a time below the current one, whoever advances it (a pump, or the offscreen render of `QtTexture`). QML animations follow the clock forward; a backward jump does not rewind them, they hold until the clock passes the old time again.
- **Division of labour for animation.** vvvv supplies all choreographed and scrubbable values (a deterministic function of time). Qt-native animations (`Behavior`, transitions, states) are for polish such as easing on value changes: they run forward and pause but cannot scrub backwards, so scrubbing is only guaranteed for values from vvvv.
- **No real-time elements.** QML `Timer`, JS `Date` and video run on system time, not on the clock, so the built-in elements do not offer them. Timing comes from vvvv, and video arrives as a texture from vvvv.

### Pump

- **One pump per app host.** `QtPump` is a service of the `AppHost`, bound to that app's `IFrameClock` and run on `GetFrameFinished()`; an F8/F5 restart replaces the host, the pump and the clock, while `QtApp` and the Qt application stay. Each renderer only writes its commands (reconciler) in `Update()`; the pump then calls `QtApp.PumpFrame` once per vvvv frame, and only the windows of that app render. This is independent of the number of nodes and fixes the order.
- **Order per vvvv frame:** (1) apply the vvvv values to the scene (reconciler), (2) advance the driver with the clock time, (3) render. Qt animations react to new values in the same frame, with no frame of offset to vvvv.
- **Offset and resync.** A new app clock may start below the driver time (restart) or fall behind another app's clock. `QtPump` then adds an offset to the clock time (resynced when the clock falls more than `ResyncSeconds` behind), so the driver keeps moving forward at the frame step of the app that pumps.
- **`QT_QPA_UPDATE_IDLE_TIME=0`** is set by QtNative. On Windows `requestUpdate()` goes through a timer (default 5 ms); without the setting only about 22 % of the pumps render (about 20 fps at 60 Hz). With it, exactly one swap happens per pump, deterministically.
- **Pause:** while vvvv is paused nothing fires, so there is neither pump nor advance. A Qt window freezes completely (no repaint, resize or input).
- **Dragging a plain `QQuickWindow`:** the content may stand still or lag, the window frame must follow the mouse. Windows' modal move/size loop delivers irregular vvvv frames, and a pause has no pump. During the loop (`WM_ENTERSIZEMOVE` to `WM_EXITSIZEMOVE`) the render gate renders an Expose in the next pump instead of inside the window procedure: rendered there, `QRhiD3D11::beginFrame` waited up to its 1 s timeout for the frame latency object, and the frame stood still for that long. Inside the pump the same wait stood 1 s in the first frame after each resize of the swap chain once a drag had run a second or two (Qt waits there always, and the object stayed unsignaled), so the frame followed the mouse once a second; that first frame takes only a release that is there and does not wait (`platform::hookFrames`, `platform/platform_win.cpp`). The window keeps drawing during the drag on purpose. A press on the title bar or a border that `processEvents` would dispatch inside a pump is held back and posted again after the pump (`platform::afterPump`), so the loop runs in vvvv's message loop and vvvv's frames go on; dispatched inside the pump, the whole drag ran in that pump and vvvv stood still. A host that dispatches Win32 messages only through the pump gets the press in the next pump, and there it passes. The yardstick is the behaviour of the Skia/Stride windows. `QT_LOGGING_RULES=vlqt.sizemove.info=true` logs the steps of each drag ([diagnostics](../diagnostics.md#logging-and-errors)); SmokeTest `size-move`.

### Render threads

QtNative runs Qt's `basic` render loop on purpose ([render-loop.md](render-loop.md)): windows render inside the pump on the vvvv thread. Offscreen scenes (`QtTexture`) render on a pool of render threads, sized by the pin `Render Threads` (default 1, 0 = main-thread mode, the largest value of all nodes counts, at runtime the pool only grows; see [render-thread.md](render-thread.md)). Items are touched only in `sync` while the main thread waits.

The clock stays with the main thread, and animations follow it on every thread. The `Animator` types of QML (`OpacityAnimator`, `XAnimator`, …; in user QML files and in `BusyIndicator`, `ProgressBar` and `StackView`) run on the thread that renders their scene, and Qt times them with that thread's animation driver. Each render thread therefore has a driver of its own, and `render_batch` advances it to the time of the main thread's driver, after the sync and in the same blocking job, as Qt's threaded render loop does. Like every animation, an animator then moves forward with the clock and holds with it. A render thread's animators advance only with a `render_batch` that renders a scene of that thread; a running animator asks for the next frame itself. In windows and in main-thread mode animators run on the main thread.

### VSync and the wait for the display

vvvv sets the pace; VSync only prevents tearing. The Renderer's `VSync` pin is on by default (swap interval 1), so a frame waits for the refresh and the pump can take up to one refresh interval. `VSync` off is the opt-out: swap interval 0, the present never blocks and tearing is allowed (with the `basic` loop and D3D11, `swapInterval(0)` becomes `Present(0)` with allow-tearing).

With D3D11 the wait is at the start of the frame, in `QRhi::beginFrame` (frame latency waitable object, maximum frame latency 2), not in Present: `Present(1)` itself hardly blocks. With VSync off the same wait shows that the GPU is behind. Qt emits `beforeFrameBegin` right before `beginFrame` and `beforeSynchronizing` right after it and has no signal at its end, so the perf monitor takes the vsync wait as `beforeFrameBegin` to `beforeSynchronizing`. The segment also holds the rest of `beginFrame` (reading back the timestamps of the previous frame), `prepareSync` and the `beforeSynchronizing` slots connected before the monitor's (the dirty check of the scene change counter, which is short). The software backend has no `beforeFrameBegin`, so the segment is 0 there. The wait is never counted as Qt work (no slow-frame warning for it) and shows in the F5 overlay as its own segment "vsync wait".

Several VSync windows do not halve the frame rate on Windows: Qt runs one VBlank thread per monitor that posts the update requests of its windows, and each window waits only in its own `beginFrame` for the next refresh. This needs the host to dispatch the Win32 messages of its thread between the pumps, as vvvv's main loop does; a host that only calls the pump renders such a request one pump later.

### Several VSync windows on Linux

On X11 (xcb, OpenGL through GLX) the swap of each VSync window waits a whole refresh, one window after the other: one pump with N VSync windows takes N refresh intervals, so 2 and 3 windows ran at 30 and 20 fps and vvvv's main loop dropped with them. Under Wayland at most one window per pump waits for the compositor's frame callback, and the rate is not divided. WSLg does not divide either: it is xcb, but its GLX (Mesa without DRI, XWayland) has no swap control extension, so no swap waits.

On xcb with OpenGL QtNative therefore lets only one VSync window per pump wait. The render gate of the pump (`app/render_gate.h`) gives one VSync window the role of the waiter; at each frame of a VSync window it sets the swap interval of that window's drawable, 1 for the waiter and 0 for the others (`glXSwapIntervalEXT`, else `glXSwapIntervalMESA`, `platform/glx.h`). It does so at every frame, in `beforeSynchronizing`: Qt sets the interval of the format (1) again at each `makeCurrent` of the window's context, with NVIDIA's GLX once per frame and window, and `beforeSynchronizing` comes after that `makeCurrent` (in `QRhi::beginFrame`) and before the swap. The role moves without a gap of more than one pump:

- a VSync window that renders while there is no waiter, or while the waiter is not exposed (hidden, minimized, destroyed), takes it at once;
- at the end of a pump in which the waiter did not render (its scene did not change) but another VSync window did, that window takes it for its next frame; not when the waiter belongs to another vvvv app's pump, since each app pumps once per vvvv frame.

All windows then run at the refresh rate. On NVIDIA the wait for the refresh then shows in the host pump, not in the present of any window. The windows that do not wait present as soon as they are rendered: they may tear on a monitor with another refresh rate than the waiter's, and without a compositing window manager; this is not judged yet (grabs on a headless X server cannot show it). Where GLX has no swap control (WSLg) or Qt uses its EGL integration on xcb (`QT_XCB_GL_INTEGRATION=xcb_egl`), the interval cannot be set; QtNative logs it once and leaves the intervals to the driver, so under xcb_egl the rate stays divided. Windows, Wayland and offscreen scenes are unchanged.

### Perf monitor: phases

Each phase is the time between two `QQuickWindow` signals, taken with a monotonic clock: sync is `beforeSynchronizing` to `afterSynchronizing`, render is `beforeRendering` to `afterRendering` (command recording on the CPU), present is `afterRendering` to `frameSwapped`. Events are the rest of the pump (pump minus vsync wait, sync, render and present): posted events, input, polish, animation ticks and, with several windows, the frames of the other windows.

### Perf monitor: frame hand-off

Frame signals arrive on the GUI thread for a window and on the scene's render thread for an offscreen scene, concurrently with the end of a pump. The hooks fill a pending sample that only the signal thread touches; `afterFrameEnd` adds the finished frame to a second sample under a mutex, and the end of the pump takes it. A sample therefore holds whole frames only: those finished before the pump ended, for a threaded scene usually the previous host frame's. Sampling and the hand-off allocate nothing and format no text; the pages are built at 4 Hz while visible.

### Timeline geometry

With QRhi the timeline is four geometry nodes drawn in this order: over-budget highlights, bars with peak markers, budget and GPU lines, max-hold line. An update rewrites bars and lines; the highlights and the max-hold line are marked dirty only when they change, because every dirty node makes the batch renderer re-batch. The Qt Quick software backend has no custom geometry and is slow with many rectangle nodes, so the primitives are painted into one image shown by one image node.

## Consequences

- Scrubbing and fixed time steps are exact for values from vvvv only; a Qt animation that has run past a point does not come back.
- The vsync segment depends on where the platform waits. With VSync on and a scene that changes every frame, the wait fills most of the pump.
- A scene on a render thread shows `sync` and `render` as the segments between Qt's signals, not the whole render job.
- Sampling must not allocate or format text, and a new page must not run per frame.
- `PerfOverlayTest` and `PerfStatsTest` in the SmokeTest protect the attribution of phases and the statistics.

## Alternatives considered

- **Keeping Qt animations in sync while scrubbing by seeking:** the state lives inside every running animation; fiddly and error-prone.
- **Qt VSync as the clock source:** vvvv stays the clock. Qt's swap does not drive the frame loop; with VSync on it only prevents tearing, at the price that the pump can wait up to one refresh interval inside the present.
- **A timer-based substitute pump for dragging or pausing a plain window:** a second path into Qt events outside the order reconciler → advance → render, for a case that Skia windows share.
- **A ring of chunk nodes moved by transforms (timeline):** uploads only the new samples, but each extra node costs time per frame, also without updates.
- **Opaque materials for the bars:** a cheaper render phase, but a higher pump median.
- **One rectangle node per primitive on the software backend:** its dirty-region pass took more than 100 ms per update with about 1400 nodes.

## Open questions

- **Monitors with different refresh rates** are not measured, on any platform; on X11 the windows that do not wait may tear there. A real Wayland desktop (drm weston, mutter, kwin) was not measured either.

## Evidence

- The behaviour of `QRhi::beginFrame` was read in qtbase v6.12.0 (`qrhid3d11.cpp`, `QRhiD3D11::beginFrame`).
- Animators on a render thread (Windows, Qt 6.12.0, SmokeTest `animator-clock`): without a driver on the render thread, an `OpacityAnimator` in an offscreen scene faded during 1 s of real time with the clock held and did not move when the clock advanced by 5 s. With the driver it holds and follows the clock, as on the main thread.
- Several VSync windows were measured on Windows with 2 and 3 windows: each at the refresh rate, host pump within one refresh interval.
- Linux before the one waiting window (GTX 1080, NVIDIA 580, Ubuntu 24.04, Xorg with a virtual 60 Hz monitor, openbox, no compositor; SmokeTest `tearing`): X11 with interval 1 gave 60, 30 and 20 fps per window with 1, 2 and 3 windows, host pump p50 16.7, 33.3 and 50 ms; nested weston 13 (Wayland, NVIDIA EGL) about 60 fps with 1 to 3 windows. Qt's handling of the GLX swap interval was read in qtbase v6.10.0 (`qglxintegration.cpp`, `QGLXContext::makeCurrent`), where it looks like once per native window; on the same machine an `LD_PRELOAD` trace with Qt 6.12.0 showed `glXSwapIntervalEXT(drawable, 1)` from Qt at every frame of every window (240 calls per window in 8 s), so an interval set once was back at 1 in 479 of 480 swaps and the rate stayed divided. With a shim that kept the 0, 2 and 3 windows each ran at 59.9 fps at pump rates 0 and 60, host pump p50 16.66 ms.
- Linux with the interval set at every frame (same machine, SmokeTest `tearing`, interval 1, pump rate 0 / 60): 1 window 60.0 / 60.1 fps; 2 windows 60.0 fps each, present 0.15 and 0.24 ms, host pump p50 16.65 / 15.42 ms (p99 17–20 ms); 3 windows 59.6–59.7 fps each, present 0.15–0.23 ms, host pump p50 16.65 / 16.33 ms (p99 21–24 ms). Interval 0 unchanged at 60 fps, nested weston unchanged (60 fps per window). A trace of the swaps showed interval 1 on the waiter and 0 on the other window in 477 of 477 swaps each, while Qt still set 1 at every frame (954 calls); `vsync-waiter` passed (driver intervals 0, 0, 1). The `vsync-waiter` scenario of the SmokeTest reads the driver's interval right before each swap (`glXQueryDrawable`) and checks the roles under xcb; WSLg has no swap control, so there it only checks that nothing is set.
- The two timeline alternatives were measured on a Snapdragon notebook with D3D11; the Qt version and the date were not recorded, and x64 was not measured. Rerun with the SmokeTest scenario `perfoverlay` and the F5 Timeline page.
