#include "diagnostics/sizemove_trace.h"

#include <QtCore/QAbstractNativeEventFilter>
#include <QtCore/QElapsedTimer>
#include <QtCore/QLoggingCategory>
#include <QtCore/QMetaObject>
#include <QtCore/QThread>
#include <QtGui/QGuiApplication>
#include <QtQuick/QQuickWindow>

#include <algorithm>
#include <vector>

#ifdef Q_OS_WIN
#include <windows.h>
#endif

// Info off by default: one line per drag only when asked for.
Q_LOGGING_CATEGORY(lcSizeMove, "vlqt.sizemove", QtWarningMsg)

namespace {

// One mouse step of the drag: time since the previous step, split into Qt renders outside the pump and pumps.
struct Step
{
    double gapMs, renderMs, pumpMs;
};

struct Trace
{
    bool active = false;
    bool sizing = false; // at least one step changed the size (else a move)
    QElapsedTimer clock;
    qint64 lastStep = -1;
    qint64 renderStart = -1, pumpStart = -1;
    double renderMs = 0, pumpMs = 0; // since the last step
    int pumps = 0, renders = 0;
    std::vector<Step> steps;
    std::vector<QMetaObject::Connection> connections;

    double nowMs() const { return clock.nsecsElapsed() / 1e6; }
};

Trace s_trace;

bool onGuiThread()
{
    return QThread::currentThread() == QCoreApplication::instance()->thread();
}

void begin()
{
    Trace& t = s_trace;
    t.active = true;
    t.sizing = false;
    t.clock.start();
    t.lastStep = -1;
    t.renderStart = t.pumpStart = -1;
    t.renderMs = t.pumpMs = 0;
    t.pumps = t.renders = 0;
    t.steps.clear();
    t.steps.reserve(1024);
    // Renders outside the pump: the basic loop renders an Expose directly, inside the window procedure.
    for (QWindow* w : QGuiApplication::topLevelWindows()) {
        auto* quick = qobject_cast<QQuickWindow*>(w);
        if (!quick || !quick->handle())
            continue;
        t.connections.push_back(QObject::connect(quick, &QQuickWindow::beforeFrameBegin, quick, [] {
            if (s_trace.active && s_trace.pumpStart < 0 && onGuiThread())
                s_trace.renderStart = s_trace.clock.nsecsElapsed();
        }, Qt::DirectConnection));
        t.connections.push_back(QObject::connect(quick, &QQuickWindow::afterFrameEnd, quick, [] {
            if (s_trace.active && s_trace.renderStart >= 0 && onGuiThread()) {
                s_trace.renderMs += (s_trace.clock.nsecsElapsed() - s_trace.renderStart) / 1e6;
                s_trace.renderStart = -1;
                s_trace.renders++;
            }
        }, Qt::DirectConnection));
    }
}

void step()
{
    Trace& t = s_trace;
    const qint64 now = t.clock.nsecsElapsed();
    if (t.lastStep >= 0)
        t.steps.push_back({(now - t.lastStep) / 1e6, t.renderMs, t.pumpMs});
    t.lastStep = now;
    t.renderMs = t.pumpMs = 0;
}

double quantile(std::vector<double>& v, double q)
{
    if (v.empty())
        return 0;
    std::sort(v.begin(), v.end());
    return v[std::min(v.size() - 1, size_t(q * v.size()))];
}

void end()
{
    Trace& t = s_trace;
    t.active = false;
    for (const auto& c : t.connections)
        QObject::disconnect(c);
    t.connections.clear();
    if (t.steps.empty())
        return;
    std::vector<double> gaps;
    gaps.reserve(t.steps.size());
    double sumGap = 0, sumRender = 0, sumPump = 0;
    for (const Step& s : t.steps) {
        gaps.push_back(s.gapMs);
        sumGap += s.gapMs;
        sumRender += s.renderMs;
        sumPump += s.pumpMs;
    }
    const int slow = int(std::count_if(gaps.begin(), gaps.end(), [](double g) { return g > 33.4; }));
    const double median = quantile(gaps, 0.5), p90 = quantile(gaps, 0.9), max = gaps.back();
    // The three longest steps with their split.
    std::vector<Step> worst = t.steps;
    std::partial_sort(worst.begin(), worst.begin() + std::min<size_t>(3, worst.size()), worst.end(),
                      [](const Step& a, const Step& b) { return a.gapMs > b.gapMs; });
    QString detail;
    for (size_t i = 0; i < std::min<size_t>(3, worst.size()); i++) {
        const Step& s = worst[i];
        detail += QStringLiteral(" [%1 ms: render %2, pump %3, rest %4]")
                      .arg(s.gapMs, 0, 'f', 1).arg(s.renderMs, 0, 'f', 1).arg(s.pumpMs, 0, 'f', 1)
                      .arg(std::max(0.0, s.gapMs - s.renderMs - s.pumpMs), 0, 'f', 1);
    }
    qCInfo(lcSizeMove).noquote()
        << QStringLiteral("%1: %2 steps in %3 ms, step median %4 ms, p90 %5 ms, max %6 ms, %7 over 33 ms; "
                          "of the time: render outside the pump %8 % (%9 frames), pump %10 % (%11 pumps), rest %12 %; longest:%13")
               .arg(t.sizing ? QStringLiteral("resize") : QStringLiteral("move"))
               .arg(t.steps.size()).arg(t.nowMs(), 0, 'f', 0)
               .arg(median, 0, 'f', 1).arg(p90, 0, 'f', 1).arg(max, 0, 'f', 1).arg(slow)
               .arg(100 * sumRender / sumGap, 0, 'f', 0).arg(t.renders)
               .arg(100 * sumPump / sumGap, 0, 'f', 0).arg(t.pumps)
               .arg(std::max(0.0, 100 * (sumGap - sumRender - sumPump) / sumGap), 0, 'f', 0)
               .arg(detail);
}

#ifdef Q_OS_WIN
class SizeMoveFilter : public QAbstractNativeEventFilter
{
public:
    bool nativeEventFilter(const QByteArray&, void* message, qintptr*) override
    {
        const auto* msg = static_cast<const MSG*>(message);
        switch (msg->message) {
        case WM_ENTERSIZEMOVE:
            if (lcSizeMove().isInfoEnabled() && !s_trace.active)
                begin();
            break;
        // A step of the drag. WM_SIZING and WM_MOVING never reach an application filter (Qt counts them as input).
        case WM_WINDOWPOSCHANGED:
            if (s_trace.active) {
                if (!(reinterpret_cast<const WINDOWPOS*>(msg->lParam)->flags & SWP_NOSIZE))
                    s_trace.sizing = true;
                step();
            }
            break;
        case WM_EXITSIZEMOVE:
            if (s_trace.active)
                end();
            break;
        default:
            break;
        }
        return false; // only watches
    }
};
#endif

} // namespace

namespace vlqt::sizemove {

void install(QGuiApplication& app)
{
#ifdef Q_OS_WIN
    // A static: its destructor removes it from the app at DLL detach.
    static SizeMoveFilter filter;
    app.installNativeEventFilter(&filter);
#else
    Q_UNUSED(app);
#endif
}

void pumpBegin()
{
    if (s_trace.active)
        s_trace.pumpStart = s_trace.clock.nsecsElapsed();
}

void pumpEnd()
{
    if (s_trace.active && s_trace.pumpStart >= 0) {
        s_trace.pumpMs += (s_trace.clock.nsecsElapsed() - s_trace.pumpStart) / 1e6;
        s_trace.pumpStart = -1;
        s_trace.pumps++;
    }
}

} // namespace vlqt::sizemove
