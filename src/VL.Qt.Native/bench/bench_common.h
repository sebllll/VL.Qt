// bench_common.h - helpers shared by the benches of this folder (axis_bench.cpp, curve_bench.cpp): statistics, process memory,
// the word list of the test text, CSV output. Header only, not part of vlqt.dll.
#pragma once

#include <QtCore/QFile>
#include <QtCore/QFileInfo>
#include <QtCore/QJsonObject>
#include <QtCore/QString>
#include <QtCore/QStringList>
#include <QtCore/QTextStream>

#include <algorithm>
#include <cmath>
#include <cstdlib>
#include <vector>

#ifdef _WIN32
#define NOMINMAX
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <psapi.h>
#endif

namespace vlqtbench
{

inline double percentile(std::vector<double> v, double p)
{
    if (v.empty())
        return 0.0;
    std::sort(v.begin(), v.end());
    const double rank = p * double(v.size() - 1);
    const size_t lo = size_t(std::floor(rank));
    const size_t hi = size_t(std::ceil(rank));
    return v[lo] + (v[hi] - v[lo]) * (rank - double(lo));
}

inline double mean(const std::vector<double> &v)
{
    if (v.empty())
        return 0.0;
    double sum = 0.0;
    for (double x : v)
        sum += x;
    return sum / double(v.size());
}

inline double round3(double v)
{
    return std::round(v * 1000.0) / 1000.0;
}

// Private bytes of the process in MB: the proxy for glyph atlas + glyph geometry + font data growth (CPU side; on integrated
// GPUs such as the Adreno of the arm64 notebook the texture memory is system memory and shows up here too).
inline double privateMegabytes()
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

inline QString wordFor(int index)
{
    static const char *const words[] = {
        "typography", "motion", "variable", "weight", "layout", "glyph", "axis", "render", "scenography", "media",
        "light", "space", "time", "image", "colour", "curve", "outline", "stroke", "kerning", "baseline",
        "paragraph", "justify", "ligature", "contrast", "width", "optical", "slant", "grade", "counter", "ascender"};
    constexpr int count = int(sizeof(words) / sizeof(words[0]));
    // Deterministic, not periodic with the word list.
    return QString::fromLatin1(words[(index * 7 + index / count * 3) % count]);
}

[[noreturn]] inline void fail(const QString &message, int code = 2)
{
    QTextStream(stderr) << "vlqt-bench: " << message << "\n";
    std::exit(code);
}

inline void writeCsvRow(const QString &path, const QJsonObject &record)
{
    const bool isNew = !QFileInfo::exists(path) || QFileInfo(path).size() == 0;
    QFile f(path);
    if (!f.open(QIODevice::Append | QIODevice::Text))
        fail("cannot write " + path);
    QTextStream out(&f);
    const QStringList keys = record.keys();
    // QJsonObject sorts its keys; the order is stable between runs of the same program.
    if (isNew)
        out << keys.join(',') << "\n";
    QStringList cells;
    for (const QString &k : keys) {
        const QJsonValue v = record[k];
        cells << (v.isString() ? v.toString() : v.isDouble() ? QString::number(v.toDouble(), 'g', 10) : v.toVariant().toString());
    }
    out << cells.join(',') << "\n";
}

} // namespace vlqtbench
