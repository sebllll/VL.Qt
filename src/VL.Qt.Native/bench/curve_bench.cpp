// curve_bench.cpp - bench of the per-glyph cost of Render Type = Curve against Distance (rich-text plan, package 10).
//
// Package 01 (axis_bench.cpp) found that a Curve node costs about 26-35 us and 60 KB per glyph on every rebuild. This bench
// measures that for the two text elements of QtNative the way they are built there, at a few glyph counts:
//   --element text   a QQuickText, built as elements/type_text.cpp builds it (TEXT element)
//   --element rich   the RichTextItem of elements/rich_text_item.cpp (RICH_TEXT element), compiled into this program unchanged
// and three cases (--change):
//   text   the text changes on every frame (a new text of the same glyph count)
//   axis   the font axis wght changes on every frame (QQuickText::font, RichTextItem pin font), a font instance per value
//   none   nothing changes: the static text (its cost is the first frame and the memory, then the floor frame time)
// Every run measures, in this order: the first frame (the node of the whole text is built once), --floor-frames unchanged
// frames (the floor of the loop), then --frames changing frames. Not part of vlqt.dll, not packed. Build and switches: bench/README.md.

#include <QtCore/QCommandLineParser>
#include <QtCore/QDateTime>
#include <QtCore/QElapsedTimer>
#include <QtCore/QJsonDocument>
#include <QtCore/QJsonObject>
#include <QtCore/QSysInfo>
#include <QtCore/QTextStream>
#include <QtCore/QTimer>
#include <QtGui/QFontDatabase>
#include <QtGui/QGuiApplication>
#include <QtGui/QSurfaceFormat>
#include <QtGui/rhi/qrhi.h>
#include <QtQuick/QQuickItem>
#include <QtQuick/QQuickWindow>
#include <QtQuick/QSGRendererInterface>
#include <QtQuick/QSGTextNode>
#include <QtQuick/private/qquicktext_p.h>

#include "bench_common.h"
#include "elements/rich_text_item.h"

#include <algorithm>
#include <cmath>
#include <cstdio>
#include <memory>
#include <vector>

namespace vlqt
{
// rich_text_item.cpp calls these to compose the font of a style slot. The bench never sets a style, so stubs stand in for
// text_style.cpp (which needs the wire reader and the app's font handling).
void applyTextStyleToFont(const TextStyleSlot &, QFont &) {}
QString resolveFontFamily(const QString &family) { return family; }
} // namespace vlqt

namespace
{
using namespace vlqtbench;

constexpr int textVariants = 8; // texts of the same glyph count, cycled by --change text so that every frame differs from the last

struct Options
{
    QString element = "text";     // text | rich
    QString render = "curve";     // distance | curve
    QString change = "text";      // text | axis | none
    QString format = "html";      // rich only: html | plain (Html is the default of RICH_TEXT)
    int glyphs = 1000;            // non-space characters of the text
    int frames = 240;             // changing frames
    int floorFrames = 60;         // unchanged frames before them
    double maxSeconds = 90.0;     // cap of the changing phase (the run ends early, the record says how many frames it got)
    int fontPixelSize = 22;
    int width = 1280;
    int height = 720;
    double quant = 5.0;           // axis step in wght units, one step per frame
    double rangeMin = 100.0;
    double rangeMax = 400.0;
    QString font;
    QString csv;
    QString json;
    bool vsync = false;
    bool visible = false;
    bool allowSoftware = false;
};

// The text of variant k with exactly `glyphs` non-space characters (words from the list of the axis bench, other offsets per variant).
QString makeText(int glyphs, int variant)
{
    QString text;
    int count = 0;
    for (int w = variant * 37; count < glyphs; ++w) {
        const QString word = wordFor(w);
        if (!text.isEmpty())
            text += ' ';
        const int take = std::min(int(word.size()), glyphs - count);
        text += word.left(take);
        count += take;
    }
    return text;
}

// Steps of one up sweep of the axis (the first sweep creates a font instance per frame, the later ones reuse them).
int axisSteps(const Options &o)
{
    return std::max(1, int(std::round((o.rangeMax - o.rangeMin) / o.quant)));
}

// One text element behind a common face for the bench.
class Subject
{
public:
    virtual ~Subject() = default;
    virtual void setText(const QString &text) = 0;
    virtual void setAxis(double wght) = 0;
    virtual double implicitHeight() = 0;
};

QFont baseFont(const Options &o)
{
    QFont font("Roboto Flex");
    font.setPixelSize(o.fontPixelSize);
    return font;
}

class TextSubject final : public Subject
{
public:
    TextSubject(const Options &o, QQuickItem *parent) : _font(baseFont(o))
    {
        // The creation order of elements/type_text.cpp (classBegin, setters, componentComplete).
        _text = new QQuickText();
        QQmlParserStatus *status = _text;
        status->classBegin();
        _text->setTextFormat(QQuickText::PlainText);
        _text->setMinimumPixelSize(1);
        _text->setLineHeightMode(QQuickText::ProportionalHeight);
        status->componentComplete();
        _text->setParentItem(parent);
        _text->setFont(_font);
        _text->setColor(QColor(235, 235, 235));
        _text->setWrapMode(QQuickText::Wrap);
        _text->setRenderType(o.render == "curve" ? QQuickText::CurveRendering : QQuickText::QtRendering);
        _text->setSize(QSizeF(o.width, o.height));
    }
    void setText(const QString &text) override { _text->setText(text); }
    void setAxis(double wght) override
    {
        _font.setVariableAxis(QFont::Tag("wght"), float(wght));
        _text->setFont(_font);
    }
    double implicitHeight() override { return _text->implicitHeight(); }

private:
    QQuickText *_text;
    QFont _font;
};

class RichSubject final : public Subject
{
public:
    RichSubject(const Options &o, QQuickItem *parent) : _font(baseFont(o))
    {
        _rich = new vlqt::RichTextItem(parent);
        _rich->setFormat(o.format == "plain" ? vlqt::RichTextItem::Format::PlainText : vlqt::RichTextItem::Format::Html);
        _rich->setPinFont(_font);
        _rich->setPinColor(QColor(235, 235, 235));
        _rich->setWrapMode(QTextOption::WordWrap);
        _rich->setRenderType(o.render == "curve" ? QSGTextNode::CurveRendering : QSGTextNode::QtRendering);
        _rich->setSize(QSizeF(o.width, o.height));
    }
    void setText(const QString &text) override { _rich->setText(text); }
    void setAxis(double wght) override
    {
        _font.setVariableAxis(QFont::Tag("wght"), float(wght));
        _rich->setPinFont(_font);
    }
    double implicitHeight() override { return _rich->implicitHeight(); }

private:
    vlqt::RichTextItem *_rich;
    QFont _font;
};

struct FrameSample
{
    double frameMs = 0.0;   // frameSwapped to frameSwapped
    double setMs = 0.0;     // the setter call(s) of the change
    double preMs = 0.0;     // end of the setters to beforeSynchronizing: polish (layout) and the loop's own work
    double syncMs = 0.0;    // beforeSynchronizing to afterSynchronizing: updatePaintNode (the node build)
    double renderMs = 0.0;  // beforeRendering to afterRendering: GPU command recording, glyph upload
};

struct Summary
{
    double frame = 0, frameP99 = 0, frameMax = 0, set = 0, pre = 0, sync = 0, render = 0;
    int frames = 0;
};

Summary summarize(const std::vector<FrameSample> &samples, size_t from)
{
    std::vector<double> frame, set, pre, sync, render;
    for (size_t i = from; i < samples.size(); ++i) {
        frame.push_back(samples[i].frameMs);
        set.push_back(samples[i].setMs);
        pre.push_back(samples[i].preMs);
        sync.push_back(samples[i].syncMs);
        render.push_back(samples[i].renderMs);
    }
    Summary s;
    s.frames = int(frame.size());
    s.frame = percentile(frame, 0.5);
    s.frameP99 = percentile(frame, 0.99);
    s.frameMax = frame.empty() ? 0.0 : *std::max_element(frame.begin(), frame.end());
    s.set = percentile(set, 0.5);
    s.pre = percentile(pre, 0.5);
    s.sync = percentile(sync, 0.5);
    s.render = percentile(render, 0.5);
    return s;
}

void put(QJsonObject &r, const QString &prefix, const Summary &s)
{
    r[prefix + "frames"] = s.frames;
    r[prefix + "frame_ms_median"] = round3(s.frame);
    r[prefix + "frame_ms_p99"] = round3(s.frameP99);
    r[prefix + "frame_ms_max"] = round3(s.frameMax);
    r[prefix + "set_ms_median"] = round3(s.set);
    r[prefix + "pre_ms_median"] = round3(s.pre);
    r[prefix + "sync_ms_median"] = round3(s.sync);
    r[prefix + "render_ms_median"] = round3(s.render);
}

Options parse(QGuiApplication &app)
{
    QCommandLineParser p;
    p.setApplicationDescription("Bench of the per-glyph cost of Render Type = Curve against Distance (QQuickText and RichTextItem).");
    p.addHelpOption();
    Options d;
    p.addOption({"element", "text (QQuickText, the TEXT element) or rich (RichTextItem, the RICH_TEXT element). Default text.", "text|rich", d.element});
    p.addOption({"render", "Render type: distance or curve. Default curve.", "distance|curve", d.render});
    p.addOption({"change", "What changes on every frame: text, axis (wght) or none (static text). Default text.", "text|axis|none", d.change});
    p.addOption({"format", "rich only: html (default of RICH_TEXT) or plain.", "html|plain", d.format});
    p.addOption({"glyphs", "Non-space characters of the text. Default 1000.", "n", QString::number(d.glyphs)});
    p.addOption({"frames", "Changing frames to measure. Default 240.", "n", QString::number(d.frames)});
    p.addOption({"floor-frames", "Unchanged frames before them (the floor of the loop). Default 60.", "n", QString::number(d.floorFrames)});
    p.addOption({"max-seconds", "Cap of the changing phase in seconds. Default 90.", "s", QString::number(d.maxSeconds)});
    p.addOption({"font-size", "Pixel size of the text. Default 22.", "px", QString::number(d.fontPixelSize)});
    p.addOption({"size", "Window size. Default 1280x720.", "WxH", "1280x720"});
    p.addOption({"quant", "Step of wght per frame for --change axis. Default 5.", "units", QString::number(d.quant)});
    p.addOption({"range", "Range of the wght sweep for --change axis. Default 100,400.", "min,max", "100,400"});
    p.addOption({"font", "Path of the variable font. Default: assets/RobotoFlex-VF.ttf of the source tree.", "file"});
    p.addOption({"csv", "Append one row to this CSV file (header is written if the file is new).", "file"});
    p.addOption({"json", "Write the result record to this file.", "file"});
    p.addOption({"vsync", "Swap interval 1 (default 0: frame time is the work, not the display)."});
    p.addOption({"visible", "Put the window on screen (default: far outside the desktop)."});
    p.addOption({"allow-software", "Run on a software rasterizer too (default: refuse, the numbers would mean nothing)."});
    p.process(app);

    Options o;
    o.element = p.value("element");
    o.render = p.value("render");
    o.change = p.value("change");
    o.format = p.value("format");
    o.glyphs = p.value("glyphs").toInt();
    o.frames = p.value("frames").toInt();
    o.floorFrames = p.value("floor-frames").toInt();
    o.maxSeconds = p.value("max-seconds").toDouble();
    o.fontPixelSize = p.value("font-size").toInt();
    const QStringList wh = p.value("size").split('x');
    if (wh.size() == 2) {
        o.width = wh[0].toInt();
        o.height = wh[1].toInt();
    }
    o.quant = p.value("quant").toDouble();
    const QStringList range = p.value("range").split(',');
    if (range.size() == 2) {
        o.rangeMin = range[0].toDouble();
        o.rangeMax = range[1].toDouble();
    }
    o.font = p.isSet("font") ? p.value("font") : QString(VLQT_BENCH_ASSETS) + "/RobotoFlex-VF.ttf";
    o.csv = p.value("csv");
    o.json = p.value("json");
    o.vsync = p.isSet("vsync");
    o.visible = p.isSet("visible");
    o.allowSoftware = p.isSet("allow-software");
    return o;
}

} // namespace

int main(int argc, char **argv)
{
    // Qt's basic render loop: GUI thread = render thread (as QtNative runs it).
    qputenv("QSG_RENDER_LOOP", "basic");
    QGuiApplication app(argc, argv);
    app.setApplicationName("vlqt-curve-bench");
    const Options o = parse(app);
    if (o.element != "text" && o.element != "rich")
        fail("--element must be text or rich");
    if (o.render != "distance" && o.render != "curve")
        fail("--render must be distance or curve");
    if (o.change != "text" && o.change != "axis" && o.change != "none")
        fail("--change must be text, axis or none");
    if (o.format != "html" && o.format != "plain")
        fail("--format must be html or plain");
    if (o.glyphs < 1 || o.frames < 2 || o.floorFrames < 1 || o.maxSeconds <= 0.0 || o.quant <= 0.0 || o.rangeMax <= o.rangeMin)
        fail("invalid numeric option");
    if (QFontDatabase::addApplicationFont(o.font) < 0)
        fail("cannot load font " + o.font);

#ifdef _WIN32
    QQuickWindow::setGraphicsApi(QSGRendererInterface::Direct3D11);
#endif
    QSurfaceFormat format;
    format.setSwapInterval(o.vsync ? 1 : 0);
    QSurfaceFormat::setDefaultFormat(format);

    QQuickWindow window;
    window.setColor(Qt::black);
    window.resize(o.width, o.height);
    window.setFlags(Qt::Tool | Qt::WindowDoesNotAcceptFocus | Qt::WindowTransparentForInput);
    window.setPosition(o.visible ? QPoint(0, 0) : QPoint(-30000, -30000));

    std::unique_ptr<Subject> subject;
    if (o.element == "text")
        subject = std::make_unique<TextSubject>(o, window.contentItem());
    else
        subject = std::make_unique<RichSubject>(o, window.contentItem());
    std::vector<QString> texts;
    for (int k = 0; k < textVariants; ++k)
        texts.push_back(makeText(o.glyphs, k));
    subject->setText(texts[0]);

    enum class Phase { First, Floor, Change };
    Phase phase = Phase::First;
    std::vector<FrameSample> floorSamples, changeSamples;
    QElapsedTimer runClock, frameClock, stageClock, preClock, startupClock;
    double setMs = 0.0, preMs = 0.0, syncMs = 0.0, renderMs = 0.0;
    double firstFrameMs = 0.0, firstSyncMs = 0.0, firstRenderMs = 0.0, firstPreMs = 0.0;
    double privateFirst = 0.0, privateFloorEnd = 0.0;
    int changeIndex = 0;
    bool finished = false;
    QJsonObject gpuInfo;
    // The lambdas use locals that die before the window does: cut them off when the run is over.
    QList<QMetaObject::Connection> connections;
    const double privateStart = privateMegabytes();

    // Applies the change of the next changing frame and times the setter.
    auto applyChange = [&]() {
        QElapsedTimer t;
        t.start();
        if (o.change == "text") {
            subject->setText(texts[size_t(changeIndex + 1) % texts.size()]);
        } else if (o.change == "axis") {
            // Triangle over [min, max], one step of quant per frame: every frame is a new value in the first sweep, then they recur.
            const int idx = changeIndex % (2 * axisSteps(o));
            const int up = idx <= axisSteps(o) ? idx : 2 * axisSteps(o) - idx;
            subject->setAxis(o.rangeMin + o.quant * double(up));
        }
        setMs = double(t.nsecsElapsed()) / 1e6;
        ++changeIndex;
    };

    connections << QObject::connect(&window, &QQuickWindow::beforeSynchronizing, &window, [&]() {
        preMs = double(preClock.nsecsElapsed()) / 1e6;
        stageClock.start();
    }, Qt::DirectConnection);
    connections << QObject::connect(&window, &QQuickWindow::afterSynchronizing, &window, [&]() { syncMs = double(stageClock.nsecsElapsed()) / 1e6; },
                                    Qt::DirectConnection);
    connections << QObject::connect(&window, &QQuickWindow::beforeRendering, &window, [&]() { stageClock.start(); }, Qt::DirectConnection);
    connections << QObject::connect(&window, &QQuickWindow::afterRendering, &window, [&]() { renderMs = double(stageClock.nsecsElapsed()) / 1e6; },
                                    Qt::DirectConnection);
    connections << QObject::connect(&window, &QQuickWindow::sceneGraphInitialized, &window, [&]() {
        QRhi *rhi = static_cast<QRhi *>(window.rendererInterface()->getResource(&window, QSGRendererInterface::RhiResource));
        if (!rhi)
            fail("no RHI: the scene graph runs without a GPU path");
        const QRhiDriverInfo info = rhi->driverInfo();
        gpuInfo["gpu"] = QString::fromUtf8(info.deviceName);
        gpuInfo["gpu_type"] = int(info.deviceType);
        gpuInfo["backend"] = QString::fromUtf8(rhi->backendName());
        if (info.deviceType == QRhiDriverInfo::CpuDevice && !o.allowSoftware)
            fail("software rasterizer (" + QString::fromUtf8(info.deviceName) + "); use --allow-software to run anyway", 3);
    }, Qt::DirectConnection);

    auto finish = [&]() {
        finished = true;
        for (const QMetaObject::Connection &c : connections)
            QObject::disconnect(c);
        const double privateEnd = privateMegabytes();
        const Summary floor = summarize(floorSamples, 0);
        const Summary all = summarize(changeSamples, 0);
        // Warm: the second half of the changing frames (values and glyphs have been seen once; Qt's caches are filled).
        const Summary warm = summarize(changeSamples, changeSamples.size() / 2);
        // Cold: the first frames of the changing phase. Axis: the up sweep, every value is new (a font instance is created per frame);
        // text: the cycle of texts, once.
        const size_t coldCount = std::min(changeSamples.size(), size_t(o.change == "axis" ? axisSteps(o) + 1 : textVariants));
        const Summary cold = summarize(std::vector<FrameSample>(changeSamples.begin(), changeSamples.begin() + coldCount), 0);
        QJsonObject r;
        r["date"] = QDateTime::currentDateTime().toString(Qt::ISODate);
        r["arch"] = QSysInfo::currentCpuArchitecture();
        r["qt"] = QString::fromLatin1(qVersion());
        r["element"] = o.element;
        r["render"] = o.render;
        r["change"] = o.change;
        r["format"] = o.element == "rich" ? o.format : QString();
        r["glyphs"] = o.glyphs;
        r["font_px"] = o.fontPixelSize;
        r["implicit_height"] = round3(subject->implicitHeight());
        r["first_frame_ms"] = round3(firstFrameMs);
        r["first_pre_ms"] = round3(firstPreMs);
        r["first_sync_ms"] = round3(firstSyncMs);
        r["first_render_ms"] = round3(firstRenderMs);
        r["private_mb_start"] = round3(privateStart);
        r["private_mb_first_frame"] = round3(privateFirst);
        r["private_mb_floor_end"] = round3(privateFloorEnd);
        r["private_mb_end"] = round3(privateEnd);
        put(r, "floor_", floor);
        put(r, "", all);
        put(r, "warm_", warm);
        put(r, "cold_", cold);
        // Derived: the cost per glyph of a changing frame above the floor (warm), and the memory per glyph.
        r["us_per_glyph"] = round3(std::max(0.0, warm.frame - floor.frame) * 1000.0 / o.glyphs);
        r["cold_us_per_glyph"] = round3(std::max(0.0, cold.frame - floor.frame) * 1000.0 / o.glyphs);
        r["first_frame_us_per_glyph"] = round3((firstFrameMs - floor.frame) * 1000.0 / o.glyphs);
        r["kb_per_glyph_first"] = round3((privateFirst - privateStart) * 1024.0 / o.glyphs);
        r["kb_per_glyph_end"] = round3((privateEnd - privateStart) * 1024.0 / o.glyphs);
        r["duration_s"] = round3(double(runClock.nsecsElapsed()) / 1e9);
        for (auto it = gpuInfo.begin(); it != gpuInfo.end(); ++it)
            r[it.key()] = it.value();

        const QByteArray json = QJsonDocument(r).toJson(QJsonDocument::Compact);
        std::fwrite(json.constData(), 1, size_t(json.size()), stdout);
        std::fputc('\n', stdout);
        std::fflush(stdout);
        if (!o.csv.isEmpty())
            writeCsvRow(o.csv, r);
        if (!o.json.isEmpty()) {
            QFile f(o.json);
            if (f.open(QIODevice::WriteOnly))
                f.write(QJsonDocument(r).toJson(QJsonDocument::Indented));
        }
        // Not inside the frame: closing the window during its own render would tear the scene graph down under it.
        QTimer::singleShot(0, &app, [&app]() { app.quit(); });
    };

    connections << QObject::connect(&window, &QQuickWindow::frameSwapped, &window, [&]() {
        if (finished)
            return;
        if (phase == Phase::First) {
            // The first frame builds the node of the whole text and fills the glyph caches: reported on its own.
            firstFrameMs = double(startupClock.nsecsElapsed()) / 1e6;
            firstPreMs = preMs;
            firstSyncMs = syncMs;
            firstRenderMs = renderMs;
            privateFirst = privateMegabytes();
            phase = Phase::Floor;
            frameClock.start();
            runClock.start();
            setMs = 0.0;
            preClock.start();
            window.update();
            return;
        }
        FrameSample s;
        s.frameMs = double(frameClock.nsecsElapsed()) / 1e6;
        frameClock.restart();
        s.setMs = setMs;
        s.preMs = preMs;
        s.syncMs = syncMs;
        s.renderMs = renderMs;
        if (phase == Phase::Floor) {
            floorSamples.push_back(s);
            if (int(floorSamples.size()) >= o.floorFrames) {
                privateFloorEnd = privateMegabytes();
                phase = Phase::Change;
                runClock.start();
            }
        } else {
            changeSamples.push_back(s);
            if (int(changeSamples.size()) >= o.frames || double(runClock.nsecsElapsed()) / 1e9 >= o.maxSeconds) {
                finish();
                return;
            }
        }
        setMs = 0.0;
        if (phase == Phase::Change && o.change != "none")
            applyChange();
        preClock.start();
        // window.update() draws a frame also when no item changed (the floor frames and --change none).
        window.update();
    });

    // A window that is never exposed (occluded, minimized) renders nothing: stop instead of hanging.
    QTimer::singleShot(15000, &app, [&]() {
        if (phase == Phase::First)
            fail("no frame within 15 s (window not exposed?)", 4);
    });

    startupClock.start();
    preClock.start();
    window.show();
    return app.exec();
}
