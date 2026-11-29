// axis_bench.cpp - bench for animated variable-font axes with Qt's text (rich-text plan, package 01).
//
// Measures the path the rich-text element (package 06) will use: a QQuickItem that owns a QTextDocument and draws it with
// QSGTextNode::addTextDocument, in Qt's `basic` render loop on the real GPU. The axis `wght` of Roboto Flex is animated per
// frame as a triangle wave; the value is quantized, and a new value (= a new font instance) is applied to the document only
// when the quantized value changes. Not part of vlqt.dll, not packed. Build and switches: bench/README.md.
//
// Per run: layout time (apply the format + force the document layout), node time (updatePaintNode: clear + addTextDocument,
// where the glyph cache is filled), render time (beforeRendering to afterRendering), frame time (frameSwapped to frameSwapped),
// glyph-cache proxies (font engines in QFontCache, process memory). One JSON record on stdout, optional CSV row / JSON file /
// per-frame CSV.

#include <QtCore/QCommandLineParser>
#include <QtCore/QDateTime>
#include <QtCore/QElapsedTimer>
#include <QtCore/QFile>
#include <QtCore/QFileInfo>
#include <QtCore/QJsonDocument>
#include <QtCore/QJsonObject>
#include <QtCore/QSysInfo>
#include <QtCore/QTextStream>
#include <QtCore/QTimer>
#include <QtGui/QFontDatabase>
#include <QtGui/QGuiApplication>
#include <QtGui/QSurfaceFormat>
#include <QtGui/QTextCursor>
#include <QtGui/QTextDocument>
#include <QtGui/QTextCharFormat>
#include <QtGui/qabstracttextdocumentlayout.h>
#include <QtGui/rhi/qrhi.h>
#include <QtQuick/QQuickItem>
#include <QtQuick/QQuickWindow>
#include <QtQuick/QSGRendererInterface>
#include <QtQuick/QSGTextNode>

#include <private/qfont_p.h>

#include <algorithm>
#include <cmath>
#include <cstdio>
#include <vector>

#ifdef _WIN32
#define NOMINMAX
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <psapi.h>
#endif

namespace
{
// wght range of Roboto Flex.
constexpr double wghtMin = 100.0;
constexpr double wghtMax = 1000.0;

struct Options
{
    QString mode = "whole";          // whole | span
    double quant = 5.0;
    QString render = "distance";     // distance | curve
    double durationSeconds = 30.0;
    int words = 2000;
    int spans = 20;
    int animatedSpan = 7;
    int sweepFrames = 240;           // frames of one full wght sweep (min to max to min)
    int fontPixelSize = 22;
    int width = 1280;
    int height = 720;
    QString font;
    QString csv;
    QString json;
    QString framesCsv;
    bool vsync = false;
    bool visible = false;
    bool allowSoftware = false;
    bool isStatic = false;
    double rangeMin = 100.0;
    double rangeMax = 1000.0;
};

double percentile(std::vector<double> v, double p)
{
    if (v.empty())
        return 0.0;
    std::sort(v.begin(), v.end());
    const double rank = p * double(v.size() - 1);
    const size_t lo = size_t(std::floor(rank));
    const size_t hi = size_t(std::ceil(rank));
    return v[lo] + (v[hi] - v[lo]) * (rank - double(lo));
}

double mean(const std::vector<double> &v)
{
    if (v.empty())
        return 0.0;
    double sum = 0.0;
    for (double x : v)
        sum += x;
    return sum / double(v.size());
}

double round3(double v)
{
    return std::round(v * 1000.0) / 1000.0;
}

// Private bytes of the process in MB: the proxy for glyph atlas + glyph geometry + font data growth (CPU side; on integrated
// GPUs such as the Adreno of the arm64 notebook the texture memory is system memory and shows up here too).
double privateMegabytes()
{
#ifdef _WIN32
    PROCESS_MEMORY_COUNTERS_EX pmc{};
    pmc.cb = sizeof(pmc);
    if (GetProcessMemoryInfo(GetCurrentProcess(), reinterpret_cast<PROCESS_MEMORY_COUNTERS *>(&pmc), sizeof(pmc)))
        return double(pmc.PrivateUsage) / (1024.0 * 1024.0);
    return 0.0;
#else
    QFile f("/proc/self/statm");
    if (f.open(QIODevice::ReadOnly)) {
        const QList<QByteArray> parts = f.readAll().split(' ');
        if (parts.size() > 2)
            return double(parts[2].toLongLong()) * 4096.0 / (1024.0 * 1024.0); // resident pages
    }
    return 0.0;
#endif
}

// Number of font engines the font cache of the GUI thread holds: one per font instance (family, size, axis values).
// With the basic render loop the GUI thread is also the render thread, so this is the cache the text node uses.
int fontEngineCount()
{
    QFontCache *cache = QFontCache::instance();
    return cache ? int(cache->engineCache.size()) : 0;
}

QString wordFor(int index)
{
    static const char *const words[] = {
        "typography", "motion", "variable", "weight", "layout", "glyph", "axis", "render", "scenography", "media",
        "light", "space", "time", "image", "colour", "curve", "outline", "stroke", "kerning", "baseline",
        "paragraph", "justify", "ligature", "contrast", "width", "optical", "slant", "grade", "counter", "ascender"};
    constexpr int count = int(sizeof(words) / sizeof(words[0]));
    // Deterministic, not periodic with the word list.
    return QString::fromLatin1(words[(index * 7 + index / count * 3) % count]);
}

// Width of one unwrapped line at one wght value; proves that the axis changes the glyphs.
double probeWidth(const Options &o, double wght)
{
    QTextDocument doc;
    QFont font("Roboto Flex");
    font.setPixelSize(o.fontPixelSize);
    font.setVariableAxis(QFont::Tag("wght"), float(wght));
    doc.setDefaultFont(font);
    doc.setPlainText("Hamburgefonstiv");
    return doc.idealWidth();
}

class DocumentItem final : public QQuickItem
{
public:
    DocumentItem(const Options &o, QQuickItem *parent)
        : QQuickItem(parent), _options(o), _document(new QTextDocument(this))
    {
        setFlag(ItemHasContents, true);
        buildDocument();
    }

    QTextDocument *document() const { return _document; }
    int glyphCount() const { return _glyphCount; }
    int animatedGlyphCount() const { return _animatedGlyphs; }

    // Applies one wght value to the animated range, then forces the layout. Returns the time in ms.
    double applyAxis(double wght)
    {
        QElapsedTimer t;
        t.start();
        QTextCursor cursor(_document);
        cursor.setPosition(_animatedStart);
        cursor.setPosition(_animatedEnd, QTextCursor::KeepAnchor);
        QTextCharFormat format;
        format.setFontVariableAxes({{QFont::Tag("wght"), float(wght)}});
        cursor.mergeCharFormat(format);
        // Document size forces the layout of the whole document, which is lazy otherwise.
        const QSizeF size = _document->size();
        const double ms = double(t.nsecsElapsed()) / 1e6;
        if (size.height() != _height) {
            _height = size.height();
            setImplicitHeight(_height);
        }
        _dirty = true;
        return ms;
    }

    double takeNodeMs()
    {
        const double ms = _nodeMs;
        _nodeMs = 0.0;
        return ms;
    }

protected:
    QSGNode *updatePaintNode(QSGNode *old, UpdatePaintNodeData *) override
    {
        auto *node = static_cast<QSGTextNode *>(old);
        if (!node) {
            node = window()->createTextNode();
            node->setColor(QColor(235, 235, 235));
            node->setRenderType(_options.render == "curve" ? QSGTextNode::CurveRendering : QSGTextNode::QtRendering);
            _dirty = true;
        }
        if (_dirty) {
            QElapsedTimer t;
            t.start();
            node->clear();
            node->addTextDocument(QPointF(0, 0), _document);
            _nodeMs = double(t.nsecsElapsed()) / 1e6;
            _dirty = false;
        }
        return node;
    }

private:
    void buildDocument()
    {
        QFont font("Roboto Flex");
        font.setPixelSize(_options.fontPixelSize);
        font.setVariableAxis(QFont::Tag("wght"), 400.0f);
        _document->setDefaultFont(font);
        _document->setTextWidth(_options.width);
        _document->setDocumentMargin(0);

        QTextCursor cursor(_document);
        const int wordsPerSpan = std::max(1, _options.words / _options.spans);
        int wordIndex = 0;
        int animatedFirstBlock = std::clamp(_options.animatedSpan, 0, _options.spans - 1);
        for (int s = 0; s < _options.spans; ++s) {
            if (s > 0)
                cursor.insertBlock();
            const int start = cursor.position();
            QString text;
            for (int w = 0; w < wordsPerSpan; ++w, ++wordIndex) {
                if (w > 0)
                    text += ' ';
                text += wordFor(wordIndex);
            }
            cursor.insertText(text);
            const int end = cursor.position();
            for (const QChar c : text)
                _glyphCount += c.isSpace() ? 0 : 1;
            if (s == animatedFirstBlock) {
                _spanStart = start;
                _spanEnd = end;
                for (const QChar c : text)
                    _spanGlyphs += c.isSpace() ? 0 : 1;
            }
        }
        const bool whole = _options.mode == "whole";
        _animatedStart = whole ? 0 : _spanStart;
        _animatedEnd = whole ? cursor.position() : _spanEnd;
        _animatedGlyphs = whole ? _glyphCount : _spanGlyphs;
        setSize(QSizeF(_options.width, _document->size().height()));
    }

    Options _options;
    QTextDocument *_document;
    int _glyphCount = 0;
    int _spanGlyphs = 0;
    int _animatedGlyphs = 0;
    int _spanStart = 0;
    int _spanEnd = 0;
    int _animatedStart = 0;
    int _animatedEnd = 0;
    double _height = 0.0;
    double _nodeMs = 0.0;
    bool _dirty = true;
};

struct FrameSample
{
    double frameMs = 0.0;
    double layoutMs = 0.0;   // 0 if the quantized value did not change
    double nodeMs = 0.0;
    double renderMs = 0.0;
    int fontEngines = 0;
    double privateMb = 0.0;
    bool changed = false;
    bool fresh = false;      // changed, and the quantized value was never used before in this run (cold: new font instance)
};

// Summary of the samples of one run (all frames, or only those after the first sweep).
QJsonObject summarize(const std::vector<FrameSample> &samples, size_t from)
{
    std::vector<double> frame, layout, node, render;
    int engineMax = 0;
    for (size_t i = from; i < samples.size(); ++i) {
        const FrameSample &s = samples[i];
        frame.push_back(s.frameMs);
        render.push_back(s.renderMs);
        if (s.changed) {
            layout.push_back(s.layoutMs);
            node.push_back(s.nodeMs);
        }
        engineMax = std::max(engineMax, s.fontEngines);
    }
    QJsonObject o;
    o["frames"] = int(frame.size());
    o["changed_frames"] = int(layout.size());
    o["frame_ms_median"] = round3(percentile(frame, 0.5));
    o["frame_ms_p99"] = round3(percentile(frame, 0.99));
    o["frame_ms_max"] = round3(frame.empty() ? 0.0 : *std::max_element(frame.begin(), frame.end()));
    o["layout_ms_mean"] = round3(mean(layout));
    o["layout_ms_median"] = round3(percentile(layout, 0.5));
    o["layout_ms_p99"] = round3(percentile(layout, 0.99));
    o["node_ms_mean"] = round3(mean(node));
    o["node_ms_median"] = round3(percentile(node, 0.5));
    o["node_ms_p99"] = round3(percentile(node, 0.99));
    o["render_ms_median"] = round3(percentile(render, 0.5));
    o["render_ms_p99"] = round3(percentile(render, 0.99));
    o["font_engines_max"] = engineMax;
    return o;
}

Options parse(QGuiApplication &app)
{
    QCommandLineParser p;
    p.setApplicationDescription("Bench for animated variable-font axes (wght) with QTextDocument and QSGTextNode.");
    p.addHelpOption();
    Options d;
    p.addOption({"mode", "Animated range: whole (all words) or span (1 of --spans). Default whole.", "whole|span", d.mode});
    p.addOption({"quant", "Quantization of wght in units (1, 5, 25 ...). Default 5.", "units", QString::number(d.quant)});
    p.addOption({"render", "Render type: distance (QtRendering, distance field) or curve (CurveRendering). Default distance.",
                 "distance|curve", d.render});
    p.addOption({"duration", "Seconds to run. Default 30.", "seconds", QString::number(d.durationSeconds)});
    p.addOption({"words", "Words of the document. Default 2000.", "n", QString::number(d.words)});
    p.addOption({"spans", "Number of spans (paragraphs). Default 20.", "n", QString::number(d.spans)});
    p.addOption({"animated-span", "Index of the span animated in mode span. Default 7.", "i", QString::number(d.animatedSpan)});
    p.addOption({"sweep-frames", "Frames of one full wght sweep. Default 240 (4 s at 60 fps).", "n", QString::number(d.sweepFrames)});
    p.addOption({"font-size", "Pixel size of the text. Default 22.", "px", QString::number(d.fontPixelSize)});
    p.addOption({"size", "Window size. Default 1280x720.", "WxH", "1280x720"});
    p.addOption({"font", "Path of the variable font. Default: assets/RobotoFlex-VF.ttf of the source tree.", "file"});
    p.addOption({"csv", "Append one row to this CSV file (header is written if the file is new).", "file"});
    p.addOption({"json", "Write the result record to this file.", "file"});
    p.addOption({"frames-csv", "Write one row per frame to this file.", "file"});
    p.addOption({"vsync", "Swap interval 1 (default 0: frame time is the work, not the display)."});
    p.addOption({"visible", "Put the window on screen (default: far outside the desktop)."});
    p.addOption({"range", "Range of the wght sweep. Default 100,1000.", "min,max", "100,1000"});
    p.addOption({"static", "Never change the axis: reference run of the static document (distinct_instances 0)."});
    p.addOption({"allow-software", "Run on a software rasterizer too (default: refuse, the numbers would mean nothing)."});
    p.process(app);

    Options o;
    o.mode = p.value("mode");
    o.quant = p.value("quant").toDouble();
    o.render = p.value("render");
    o.durationSeconds = p.value("duration").toDouble();
    o.words = p.value("words").toInt();
    o.spans = p.value("spans").toInt();
    o.animatedSpan = p.value("animated-span").toInt();
    o.sweepFrames = p.value("sweep-frames").toInt();
    o.fontPixelSize = p.value("font-size").toInt();
    const QStringList wh = p.value("size").split('x');
    if (wh.size() == 2) {
        o.width = wh[0].toInt();
        o.height = wh[1].toInt();
    }
    o.font = p.isSet("font") ? p.value("font") : QString(VLQT_BENCH_ASSETS) + "/RobotoFlex-VF.ttf";
    o.csv = p.value("csv");
    o.json = p.value("json");
    o.framesCsv = p.value("frames-csv");
    o.vsync = p.isSet("vsync");
    o.visible = p.isSet("visible");
    o.allowSoftware = p.isSet("allow-software");
    o.isStatic = p.isSet("static");
    const QStringList range = p.value("range").split(',');
    if (range.size() == 2) {
        o.rangeMin = range[0].toDouble();
        o.rangeMax = range[1].toDouble();
    }
    return o;
}

[[noreturn]] void fail(const QString &message, int code = 2)
{
    QTextStream(stderr) << "axis_bench: " << message << "\n";
    std::exit(code);
}

void writeCsvRow(const QString &path, const QJsonObject &record)
{
    const bool isNew = !QFileInfo::exists(path) || QFileInfo(path).size() == 0;
    QFile f(path);
    if (!f.open(QIODevice::Append | QIODevice::Text))
        fail("cannot write " + path);
    QTextStream out(&f);
    const QStringList keys = record.keys();
    // QJsonObject sorts its keys; the order is stable between runs of this program.
    if (isNew)
        out << keys.join(',') << "\n";
    QStringList cells;
    for (const QString &k : keys) {
        const QJsonValue v = record[k];
        cells << (v.isString() ? v.toString() : v.isDouble() ? QString::number(v.toDouble(), 'g', 10) : v.toVariant().toString());
    }
    out << cells.join(',') << "\n";
}

} // namespace

int main(int argc, char **argv)
{
    // Qt's basic render loop: GUI thread = render thread, so the text document is read in the sync step without a lock.
    qputenv("QSG_RENDER_LOOP", "basic");
    QGuiApplication app(argc, argv);
    app.setApplicationName("vlqt-axis-bench");
    const Options o = parse(app);
    if (o.mode != "whole" && o.mode != "span")
        fail("--mode must be whole or span");
    if (o.render != "distance" && o.render != "curve")
        fail("--render must be distance or curve");
    if (o.quant < 1.0 || o.durationSeconds <= 0.0 || o.words < 1 || o.spans < 1 || o.sweepFrames < 2)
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
    auto *item = new DocumentItem(o, window.contentItem());

    // Sanity: the axis must change the glyphs, otherwise the numbers measure nothing.
    const double widthLight = probeWidth(o, wghtMin);
    const double widthHeavy = probeWidth(o, wghtMax);
    if (std::abs(widthHeavy - widthLight) < 1.0)
        fail("wght does not change the width of a probe line (axis not applied?)");

    std::vector<FrameSample> samples;
    QElapsedTimer runClock;
    QElapsedTimer frameClock;
    QElapsedTimer stageClock;
    double renderMs = 0.0;
    double firstNodeMs = 0.0;
    double firstFrameMs = 0.0;
    double privateAfterFirst = 0.0;
    QElapsedTimer startupClock;
    bool started = false;
    bool finished = false;
    int step = 0;
    double currentQuantized = 400.0;
    int distinctValues = 0;
    std::vector<double> seen;
    FrameSample pending;
    QJsonObject gpuInfo;
    // The lambdas use locals that die before the window does: cut them off when the run is over.
    QList<QMetaObject::Connection> connections;
    const double privateStart = privateMegabytes();
    const int enginesStart = fontEngineCount();

    auto stepAnimation = [&]() {
        // Triangle wave through [rangeMin, rangeMax], sweepFrames per full period; frame based so that runs stay comparable
        // whatever the frame rate.
        const double phase = std::fmod(double(step) / double(o.sweepFrames), 1.0);
        const double tri = phase < 0.5 ? phase * 2.0 : 2.0 - phase * 2.0;
        const double raw = o.rangeMin + (o.rangeMax - o.rangeMin) * tri;
        const double quantized = std::clamp(std::round(raw / o.quant) * o.quant, o.rangeMin, o.rangeMax);
        pending = FrameSample();
        if (!o.isStatic && quantized != currentQuantized) {
            const bool isNew = std::find(seen.begin(), seen.end(), quantized) == seen.end();
            pending.layoutMs = item->applyAxis(quantized);
            pending.changed = true;
            currentQuantized = quantized;
            pending.fresh = isNew;
            if (isNew) {
                seen.push_back(quantized);
                ++distinctValues;
            }
        }
        ++step;
        item->update();
    };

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
        const size_t warmFrom = std::min(samples.size(), size_t(o.sweepFrames) + 1);
        QJsonObject r;
        r["date"] = QDateTime::currentDateTime().toString(Qt::ISODate);
        r["arch"] = QSysInfo::currentCpuArchitecture();
        r["qt"] = QString::fromLatin1(qVersion());
        r["mode"] = o.mode;
        r["quant"] = o.quant;
        r["render"] = o.render;
        r["duration_s"] = round3(double(runClock.nsecsElapsed()) / 1e9);
        r["words"] = o.words;
        r["spans"] = o.spans;
        r["font_px"] = o.fontPixelSize;
        r["glyphs"] = item->glyphCount();
        r["animated_glyphs"] = item->animatedGlyphCount();
        r["sweep_frames"] = o.sweepFrames;
        r["vsync"] = o.vsync;
        r["static"] = o.isStatic;
        r["first_node_ms"] = round3(firstNodeMs);
        r["first_frame_ms"] = round3(firstFrameMs);
        r["private_mb_first_frame"] = round3(privateAfterFirst);
        r["distinct_instances"] = distinctValues;
        r["probe_width_wght100"] = round3(widthLight);
        r["probe_width_wght1000"] = round3(widthHeavy);
        for (auto it = gpuInfo.begin(); it != gpuInfo.end(); ++it)
            r[it.key()] = it.value();
        // Glyph cache proxies: font engines in the font cache (one per font instance) and the private bytes of the process.
        r["font_engines_start"] = enginesStart;
        r["font_engines_end"] = fontEngineCount();
        r["private_mb_start"] = round3(privateStart);
        r["private_mb_end"] = round3(privateMegabytes());
        const QJsonObject all = summarize(samples, 0);
        const QJsonObject warm = summarize(samples, warmFrom);
        for (auto it = all.begin(); it != all.end(); ++it)
            r[it.key()] = it.value();
        for (auto it = warm.begin(); it != warm.end(); ++it)
            r["warm_" + it.key()] = it.value();
        // Cold frames: the quantized value is new, so the font instance is created. Recurring frames: the value was used before
        // (a ping-pong sweep revisits values), so the font instance is in the cache. Both only over frames that changed the axis.
        std::vector<FrameSample> cold, recurring;
        for (const FrameSample &fs : samples) {
            if (fs.fresh)
                cold.push_back(fs);
            else if (fs.changed)
                recurring.push_back(fs);
        }
        const QJsonObject coldSummary = summarize(cold, 0);
        const QJsonObject recurSummary = summarize(recurring, 0);
        for (auto it = coldSummary.begin(); it != coldSummary.end(); ++it)
            r["cold_" + it.key()] = it.value();
        for (auto it = recurSummary.begin(); it != recurSummary.end(); ++it)
            r["recur_" + it.key()] = it.value();
        r["range_min"] = o.rangeMin;
        r["range_max"] = o.rangeMax;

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
        if (!o.framesCsv.isEmpty()) {
            QFile f(o.framesCsv);
            if (f.open(QIODevice::WriteOnly | QIODevice::Text)) {
                QTextStream out(&f);
                out << "frame,frame_ms,layout_ms,node_ms,render_ms,changed,fresh,font_engines,private_mb\n";
                for (size_t i = 0; i < samples.size(); ++i) {
                    const FrameSample &s = samples[i];
                    out << i << ',' << s.frameMs << ',' << s.layoutMs << ',' << s.nodeMs << ',' << s.renderMs << ',' << int(s.changed) << ',' << int(s.fresh)
                        << ',' << s.fontEngines << ',' << s.privateMb << '\n';
                }
            }
        }
        // Not inside the frame: closing the window during its own render would tear the scene graph down under it.
        QTimer::singleShot(0, &app, [&app]() { app.quit(); });
    };

    connections << QObject::connect(&window, &QQuickWindow::frameSwapped, &window, [&]() {
        if (finished)
            return;
        if (!started) {
            started = true;
            // The first frame builds the nodes of the whole document and fills the glyph caches: reported on its own.
            firstNodeMs = item->takeNodeMs();
            firstFrameMs = double(startupClock.nsecsElapsed()) / 1e6;
            privateAfterFirst = privateMegabytes();
            runClock.start();
            frameClock.start();
            stepAnimation();
            return;
        }
        FrameSample s = pending;
        s.frameMs = double(frameClock.nsecsElapsed()) / 1e6;
        frameClock.restart();
        s.nodeMs = item->takeNodeMs();
        s.renderMs = renderMs;
        s.fontEngines = fontEngineCount();
        // Reading the process memory costs about as much as a frame of a small scene: every 10th frame is enough.
        s.privateMb = (samples.size() % 10 == 0) ? privateMegabytes() : (samples.empty() ? 0.0 : samples.back().privateMb);
        samples.push_back(s);
        if (double(runClock.nsecsElapsed()) / 1e9 >= o.durationSeconds) {
            finish();
            return;
        }
        stepAnimation();
    });

    // A window that is never exposed (occluded, minimized) renders nothing: stop instead of hanging.
    QTimer::singleShot(15000, &app, [&]() {
        if (!started)
            fail("no frame within 15 s (window not exposed?)", 4);
    });

    startupClock.start();
    window.show();
    const int rc = app.exec();
    return rc;
}
