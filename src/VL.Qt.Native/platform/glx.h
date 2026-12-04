#pragma once

// Linux, OpenGL through GLX: calls on the current GLX drawable for the offscreen platform (window grabs) and for windows
// on xcb (swap interval). libX11 and libGL are looked up in the loaded libraries at run time, not linked. Separate from
// the Qt sources: X11 headers define macros (None, Bool, Status, ...) that clash with Qt's headers.
namespace vlqt::glx {

// Qt's offscreen platform renders every surface of a GL context into one hidden X window of the context (created
// 100 x 100) and resizes that window in makeCurrent (QOffscreenX11GLXContext::makeCurrent); its swapBuffers does
// nothing. Mesa's software winsys (drisw: llvmpipe under WSL, no DRM device) reads the X window's size when the drawable
// is first validated and again only after it is invalidated, which a bind does not do (dri_bind_context invalidates for
// DRI3 and zink only) but a glXSwapBuffers does (drisw_copy_to_front). The default framebuffer can so keep an old size,
// e.g. 100 x 100, and a window grab reads one corner of the frame plus memory that was never written. This swaps the
// buffers of the current GLX drawable, so Mesa takes the window's present X size at the next validation (the next
// frame). The back buffer is undefined afterwards: render a complete frame next. Returns false if there is no current
// GLX drawable or libGL is not loaded.
// NVIDIA's GLX driver takes a new size of an X window only while the window is mapped, and the hidden window never is:
// its default framebuffer keeps 100 x 100 whatever is swapped or bound, so grabs there read black, noise or an old
// frame. Mapping it would show it on the screen and clip it by other windows. Offscreen with OpenGL therefore needs Mesa
// (tools/test-linux.sh selects Mesa's GLX with llvmpipe); the GPU of such a machine is tested with xcb.
bool invalidateCurrentDrawable();

// X geometry of the current GLX drawable (width, height), or -1, -1.
void currentDrawableSize(int* width, int* height);

// Sets the swap interval of the current GLX drawable (0 = the swap does not wait, 1 = it waits for the refresh) from its
// next swap on: glXSwapIntervalEXT on the drawable, else glXSwapIntervalMESA (current drawable), as Qt's GLX context
// does in makeCurrent (QGLXContext::makeCurrent). Qt sets the format's interval again at the window's makeCurrent
// (seen with NVIDIA's GLX: every frame), so a value set here holds only until then. Returns false if there is no current
// GLX drawable or the driver has neither extension (Qt on EGL: xcb_egl).
bool setCurrentSwapInterval(int interval);

// The swap interval of the current GLX drawable as the driver has it (glXQueryDrawable, GLX_SWAP_INTERVAL_EXT), or -1
// without a current GLX drawable or GLX_EXT_swap_control.
int currentSwapInterval();

} // namespace vlqt::glx
