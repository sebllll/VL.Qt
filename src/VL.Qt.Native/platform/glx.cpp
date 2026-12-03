#include "platform/glx.h"

#include <dlfcn.h>
#include <X11/Xlib.h>

#include <cstring>

namespace {

// libX11 and libGL are loaded by Qt's platform plugin (offscreen, xcb; RTLD_LOCAL, so not in the global scope): look
// them up in the loaded libraries without loading anything, and without a link dependency of QtNative on X11/GL.
void* loaded(const char* const* names)
{
    for (const char* const* n = names; *n; n++)
        if (void* h = dlopen(*n, RTLD_NOW | RTLD_NOLOAD))
            return h;
    return nullptr;
}

template <class F>
F symbol(void* lib, const char* name)
{
    return lib ? reinterpret_cast<F>(dlsym(lib, name)) : nullptr;
}

struct Api
{
    Api()
    {
        static const char* const x11Names[] = { "libX11.so.6", "libX11.so", nullptr };
        static const char* const glNames[] = { "libGLX.so.0", "libGL.so.1", "libGL.so", nullptr };
        void* const x11 = loaded(x11Names);
        void* const gl = loaded(glNames);
        getDisplay = symbol<Display* (*)()>(gl, "glXGetCurrentDisplay");
        getDrawable = symbol<XID (*)()>(gl, "glXGetCurrentDrawable");
        swapBuffers = symbol<void (*)(Display*, XID)>(gl, "glXSwapBuffers");
        getGeometry = symbol<decltype(&XGetGeometry)>(x11, "XGetGeometry");
        queryExtensions = symbol<const char* (*)(Display*, int)>(gl, "glXQueryExtensionsString");
        getProcAddress = symbol<void* (*)(const unsigned char*)>(gl, "glXGetProcAddressARB");
        queryDrawable = symbol<void (*)(Display*, XID, int, unsigned*)>(gl, "glXQueryDrawable");
    }
    Display* (*getDisplay)() = nullptr;
    XID (*getDrawable)() = nullptr;
    void (*swapBuffers)(Display*, XID) = nullptr;
    decltype(&XGetGeometry) getGeometry = nullptr;
    const char* (*queryExtensions)(Display*, int) = nullptr;
    void* (*getProcAddress)(const unsigned char*) = nullptr;
    void (*queryDrawable)(Display*, XID, int, unsigned*) = nullptr;
};

// GLX_EXT_swap_control: attribute of glXQueryDrawable (glxext.h).
constexpr int swapIntervalAttribute = 0x20F1;

// True if the space-separated list holds the name as a whole word.
bool hasExtension(const char* list, const char* name)
{
    const size_t n = std::strlen(name);
    for (const char* p = list; p && (p = std::strstr(p, name)); p += n)
        if ((p == list || p[-1] == ' ') && (p[n] == ' ' || p[n] == '\0'))
            return true;
    return false;
}

// The swap control functions of a display, resolved once per display as Qt does (QGLXContext::makeCurrent).
struct SwapControl
{
    Display* display = nullptr;
    void (*ext)(Display*, XID, int) = nullptr;
    int (*mesa)(unsigned) = nullptr;
};


const Api& api()
{
    static const Api s_api;
    return s_api;
}
// Qt GUI thread only (windows render there with the basic loop).
const SwapControl& swapControl(Display* display)
{
    static SwapControl s_control;
    const Api& x = api();
    if (s_control.display != display) {
        s_control = SwapControl{display};
        const char* extensions = x.queryExtensions(display, DefaultScreen(display));
        if (hasExtension(extensions, "GLX_EXT_swap_control"))
            s_control.ext = reinterpret_cast<void (*)(Display*, XID, int)>(
                x.getProcAddress(reinterpret_cast<const unsigned char*>("glXSwapIntervalEXT")));
        if (hasExtension(extensions, "GLX_MESA_swap_control"))
            s_control.mesa = reinterpret_cast<int (*)(unsigned)>(
                x.getProcAddress(reinterpret_cast<const unsigned char*>("glXSwapIntervalMESA")));
    }
    return s_control;
}

} // namespace

namespace vlqt::glx {

bool invalidateCurrentDrawable()
{
    const Api& x = api();
    if (!x.getDisplay || !x.getDrawable || !x.swapBuffers)
        return false;
    Display* display = x.getDisplay();
    const XID drawable = x.getDrawable();
    if (!display || !drawable)
        return false;
    x.swapBuffers(display, drawable);
    return true;
}

void currentDrawableSize(int* width, int* height)
{
    *width = *height = -1;
    const Api& x = api();
    if (!x.getDisplay || !x.getDrawable || !x.getGeometry)
        return;
    Display* display = x.getDisplay();
    const XID drawable = x.getDrawable();
    if (!display || !drawable)
        return;
    Window root;
    int px, py;
    unsigned w, h, border, depth;
    if (x.getGeometry(display, drawable, &root, &px, &py, &w, &h, &border, &depth)) {
        *width = int(w);
        *height = int(h);
    }
}

bool setCurrentSwapInterval(int interval)
{
    const Api& x = api();
    if (!x.getDisplay || !x.getDrawable || !x.queryExtensions || !x.getProcAddress)
        return false;
    Display* display = x.getDisplay();
    const XID drawable = x.getDrawable();
    if (!display || !drawable)
        return false;
    const SwapControl& control = swapControl(display);
    if (control.ext) {
        control.ext(display, drawable, interval);
        return true;
    }
    return control.mesa && control.mesa(unsigned(interval)) == 0;
}

int currentSwapInterval()
{
    const Api& x = api();
    if (!x.getDisplay || !x.getDrawable || !x.queryExtensions || !x.getProcAddress || !x.queryDrawable)
        return -1;
    Display* display = x.getDisplay();
    const XID drawable = x.getDrawable();
    if (!display || !drawable || !swapControl(display).ext)
        return -1;
    unsigned value = 0;
    x.queryDrawable(display, drawable, swapIntervalAttribute, &value);
    return int(value);
}

} // namespace vlqt::glx
