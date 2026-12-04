#include "scene/measure.h"
#include "effects/effect_chain.h"
#include "elements/type_system_dialogs.h"
#include "elements/type_views.h"
#include "user_qml/qml_item.h"
#include "user_qml/qml_wire.h"
#include "scene/scene.h"
#include "wire.h"

#include <QtCore/QByteArray>
#include <QtCore/QStringList>
#include <QtCore/QUrl>
#include <QtGui/QFont>
#include <QtGui/QFontInfo>
#include <QtGui/QScreen>
#include <QtGui/QVector2D>
#include <QtQml/QJSValue>
#include <QtQuick/QQuickItem>
#include <QtQuick/QQuickWindow>

#include <vector>

namespace vlqt {
namespace {

/* EVENT_VALUE: u16 value type, u16 0, value encoded like SET (i32, f32, bool u8, string u32 len + UTF-8, vec2 2 x f32, f32 array u32 count + floats). The
 * value type follows the QML type of vlqtUserValue (int, real, bool, string, vector2d, var holding an array of numbers); others are not sent. Only on user
 * changes, so the string copy does not allocate per frame. */
void pushValue(Scene& scene, quint32 sink, const QVariant& v)
{
    quint16 vt = 0;
    switch (v.typeId()) {
    case QMetaType::Int: vt = VLQT_VALUE_TYPE_I32; break;
    case QMetaType::Double:
    case QMetaType::Float: vt = VLQT_VALUE_TYPE_F32; break;
    case QMetaType::Bool: vt = VLQT_VALUE_TYPE_BOOL; break;
    case QMetaType::QString: vt = VLQT_VALUE_TYPE_STRING; break;
    case QMetaType::QVector2D: vt = VLQT_VALUE_TYPE_VEC2; break;
    case QMetaType::QVariantList: vt = VLQT_VALUE_TYPE_F32_ARRAY; break;
    default: return;
    }
    QByteArray payload;
    WireWriter w(payload);
    w.u16(vt).u16(0);
    switch (vt) {
    case VLQT_VALUE_TYPE_I32: w.i32(v.toInt()); break;
    case VLQT_VALUE_TYPE_F32: w.f32(float(v.toDouble())); break;
    case VLQT_VALUE_TYPE_BOOL: w.u8(v.toBool() ? 1 : 0); break;
    case VLQT_VALUE_TYPE_VEC2: {
        const QVector2D vec = v.value<QVector2D>();
        w.f32(vec.x()).f32(vec.y());
        break;
    }
    case VLQT_VALUE_TYPE_F32_ARRAY: {
        const QVariantList list = v.toList();
        w.u32(quint32(list.size()));
        for (const QVariant& e : list)
            w.f32(e.toFloat());
        break;
    }
    default: {
        const QByteArray utf8 = v.toString().toUtf8();
        w.u32(quint32(utf8.size())).bytes(utf8);
        break;
    }
    }
    scene.events.push(VLQT_EVENT_VALUE, sink, payload.constData(), payload.size());
}

/* EVENT_DIALOG_SELECTION of a system dialog: u16 value type, u16 0, the value in wire form (QML values). What the dialog's QML hands over
 * (a url or a list of urls, a color, a font) goes out as local paths (LIST of STRING), COLOR or FONT; a font set in points gets the pixel size of
 * the window's screen (logical DPI). Only on an accepting close, so the allocations are no per-frame cost. */
void pushSelection(Scene& scene, const ElementEntry& n, QVariant v)
{
    if (v.metaType() == QMetaType::fromType<QJSValue>())
        v = v.value<QJSValue>().toVariant();
    const auto path = [](const QUrl& url) { return url.isLocalFile() ? url.toLocalFile() : url.toString(); };
    if (v.typeId() == QMetaType::QUrl) {
        v = QStringList{path(v.toUrl())};
    } else if (v.metaType().id() != QMetaType::QString && v.canConvert<QVariantList>()) {
        QStringList paths;
        for (const QVariant& e : v.toList())
            paths.push_back(e.typeId() == QMetaType::QUrl ? path(e.toUrl()) : e.toString());
        v = paths;
    } else if (v.typeId() == QMetaType::QFont) {
        QFont font = v.value<QFont>();
        if (font.pixelSize() <= 0) {
            const QScreen* screen = n.item->window() ? n.item->window()->screen() : nullptr;
            const qreal dpi = screen ? screen->logicalDotsPerInchY() : 96.0;
            font.setPixelSize(qMax(1, qRound(font.pointSizeF() * dpi / 72.0)));
        }
        v = font;
    }
    QmlWireValue w;
    if (!toWireValue(v, w))
        return;
    QByteArray payload;
    WireWriter ww(payload);
    ww.u16(w.type).u16(0).bytes(w.bytes);
    scene.events.push(VLQT_EVENT_DIALOG_SELECTION, n.feedbackId, payload.constData(), payload.size());
}

/* QmlElement (protocol.h "QmlElement"): the changes of the root since the last poll as EVENT_QML_PROPERTY (one per
 * changed property, its last value) and EVENT_QML_SIGNAL (every emitted signal, in order). Records are 4-byte aligned inside
 * (name, value, argument), the poll record is padded by EventQueue::push.
 * Taken (and dropped) also without a sink so that nothing piles up; "signals dropped" is shown by QmlItem::error. */
void collectQml(Scene& scene, ElementEntry& n)
{
    auto* item = static_cast<QmlItem*>(n.item);
    if (!item->hasEvents())
        return;
    std::vector<QmlPropertyEvent>& props = scene.measure.qmlProperties;
    std::vector<QmlSignalEvent>& signalEvents = scene.measure.qmlSignals;
    props.clear();
    signalEvents.clear();
    bool dropped = false;
    item->takeEvents(props, signalEvents, dropped);
    if (n.feedbackId == 0)
        return;
    if (dropped)
        item->noteDropped();
    QByteArray& payload = scene.measure.qmlPayload;
    WireWriter w(payload);
    for (const QmlPropertyEvent& e : props) {
        payload.resize(0);
        w.u16(quint16(e.name.size())).u16(e.value.type).bytes(e.name).align().bytes(e.value.bytes);
        scene.events.push(VLQT_EVENT_QML_PROPERTY, n.feedbackId, payload.constData(), payload.size());
    }
    for (const QmlSignalEvent& e : signalEvents) {
        payload.resize(0);
        w.u16(quint16(e.name.size())).u16(quint16(e.args.size())).bytes(e.name).align();
        for (const QmlWireValue& a : e.args)
            w.u16(a.type).u16(0).bytes(a.bytes).align();
        scene.events.push(VLQT_EVENT_QML_SIGNAL, n.feedbackId, payload.constData(), payload.size());
    }
}

/* EVENT_MEASURED / EVENT_SCENE_BOUNDS of one bound node, each only on change. */
void measureGeometry(Scene& scene, ElementEntry& n)
{
    SentState& s = n.sent;
    const QQuickItem* item = n.item;

    const float m[2] = {float(item->implicitWidth()), float(item->implicitHeight())};
    if (!s.hasMeasured || m[0] != s.measured[0] || m[1] != s.measured[1]) {
        s.measured[0] = m[0];
        s.measured[1] = m[1];
        s.hasMeasured = true;
        scene.events.push(VLQT_EVENT_MEASURED, n.feedbackId, m, sizeof m);
    }

    // Item geometry (frame: an auto-sized Group may start in negative coordinates), not boundingRect():
    // QQuickText overrides that with the painted text rect.
    // In the coordinates of the window root: its origin is the origin of the Space (the root may sit at the centre).
    const QRectF r = item->mapRectToItem(scene.root, itemBounds(*n.xf, item));
    const float b[4] = {float(r.x()), float(r.y()), float(r.width()), float(r.height())};
    if (!s.hasBounds || b[0] != s.bounds[0] || b[1] != s.bounds[1] || b[2] != s.bounds[2] || b[3] != s.bounds[3]) {
        for (int i = 0; i < 4; ++i)
            s.bounds[i] = b[i];
        s.hasBounds = true;
        scene.events.push(VLQT_EVENT_SCENE_BOUNDS, n.feedbackId, b, sizeof b);
    }
}

/* Visits the queued nodes and every item below them once per poll: an ancestor's change moves the whole subtree in the
 * scene. Attached masks (effect chain) lie in their element's coordinates without being its children (mask frame,
 * Elements::updateMaskFrame): they go with the element. */
void collectGeometry(Scene& scene)
{
    if (scene.measure.measureQueue.empty())
        return;
    if (++scene.measure.measureStamp == 0) // wrapped: 0 is the stamp of nodes never visited
        ++scene.measure.measureStamp;
    const quint32 stamp = scene.measure.measureStamp;
    std::vector<QQuickItem*>& stack = scene.measure.measureStack;
    for (const quint32 id : scene.measure.measureQueue) {
        const auto it = scene.nodes.find(id);
        if (it == scene.nodes.end())
            continue; // destroyed since
        it->second.xf->measureQueued = false;
        stack.push_back(it->second.item);
        while (!stack.empty()) {
            QQuickItem* item = stack.back();
            stack.pop_back();
            if (const auto idIt = scene.ids.find(item); idIt != scene.ids.end()) {
                ElementEntry& n = scene.nodes.find(idIt->second)->second;
                if (n.measuredStamp == stamp)
                    continue; // visited with its subtree already
                n.measuredStamp = stamp;
                if (n.feedbackId != 0)
                    measureGeometry(scene, n);
                if (const EffectChain* ec = n.effectChain)
                    for (size_t i = 0; i < ec->linkCount(); ++i)
                        if (QQuickItem* mask = ec->link(i).multi.mask)
                            stack.push_back(mask);
            }
            const QList<QQuickItem*> children = item->childItems(); // shared copy; const: no detach, no allocation
            for (QQuickItem* c : children)
                stack.push_back(c);
        }
    }
    scene.measure.measureQueue.clear();
}

} // namespace

void bindNode(Scene& scene, ElementEntry& node, quint32 handle)
{
    if (node.feedbackId != handle) {
        node.sent = SentState{}; // new sink (or unbind): the next poll sends the current values again
        markGeometry(*node.xf);  // ... measured once more, unchanged or not
        scene.elements.takeClicks(node); // Button clicks not yet polled belonged to the old sink
        QVariant dropped;
        scene.elements.takeUserValue(node, dropped); // same for a user change of a value input
        QVariantList droppedRecords;
        scene.elements.takeDialogRecords(node, droppedRecords); // and for the clicks of a dialog
        scene.elements.takeSelection(node, dropped); // and for what the user picked in a system dialog (no selection without its record)
        quint32 droppedLeft = 0, droppedRight = 0;
        scene.elements.takeSwipeActions(node, droppedLeft, droppedRight); // and for the swipes of a SwipeDelegate
        if (ItemViewModel* lv = itemViewModel(node, false))
            lv->resetReported(); // the new sink gets every slot
    }
    node.feedbackId = handle;
}

void markGeometry(TransformState& s)
{
    if (!s.scene || s.measureQueued)
        return;
    s.measureQueued = true;
    s.scene->measure.measureQueue.push_back(s.id);
}

void watchGeometry(Scene& scene, quint32 id, ElementEntry& node)
{
    TransformState& s = *node.xf;
    s.scene = &scene;
    s.id = id;
    // Width/height: the size connection of Elements::initGeometry marks. Context = the item: the connections end with it.
    auto mark = [xf = node.xf] { markGeometry(*xf); };
    QQuickItem* item = node.item;
    QObject::connect(item, &QQuickItem::xChanged, item, mark);
    QObject::connect(item, &QQuickItem::yChanged, item, mark);
    QObject::connect(item, &QQuickItem::implicitWidthChanged, item, mark);
    QObject::connect(item, &QQuickItem::implicitHeightChanged, item, mark);
    QObject::connect(item, &QQuickItem::parentChanged, item, mark); // REPARENT, parked (mask, texture), unparented
    markGeometry(s);
    listPolled(scene, node);
}

void listPolled(Scene& scene, ElementEntry& node)
{
    if (node.pollListed || (!node.polled && !node.effectChain))
        return;
    node.pollListed = true;
    scene.measure.pollIds.push_back(node.xf->id);
}

void collectMeasurements(Scene& scene)
{
    collectGeometry(scene);
    // Only the nodes with state to read (types with media/error/clicks/user value, effect chains): a scene of plain
    // elements costs nothing here. Entries of destroyed nodes, of a chain gone and second entries of a reused id go.
    if (++scene.measure.pollStamp == 0)
        ++scene.measure.pollStamp;
    std::vector<quint32>& ids = scene.measure.pollIds;
    for (size_t i = 0; i < ids.size();) {
        const auto it = scene.nodes.find(ids[i]);
        // A chain gone with its error still shown stays one more poll: it sends the cleared EVENT_ERROR.
        if (it == scene.nodes.end() || it->second.polledStamp == scene.measure.pollStamp
            || (!it->second.polled && !it->second.effectChain && it->second.sent.error.isEmpty())) {
            if (it != scene.nodes.end() && it->second.polledStamp != scene.measure.pollStamp)
                it->second.pollListed = false; // chain gone: listPolled adds it again with the next one
            ids[i] = ids.back();
            ids.pop_back();
            continue;
        }
        ++i;
        ElementEntry& n = it->second;
        n.polledStamp = scene.measure.pollStamp;
        if (n.type == VLQT_ELEMENT_TYPE_QML)
            collectQml(scene, n); // QML root changes and signals
        if (n.type >= VLQT_ELEMENT_TYPE_FILE_DIALOG && n.type <= VLQT_ELEMENT_TYPE_MESSAGE_DIALOG)
            pollSystemDialog(n); // a close that waits for the dialog window
        ItemViewModel* listView = itemViewModel(n, false);
        if (listView)
            listView->updateHeights(); // Row Height 0: a content that changed its size since SLOT_ROWS
        if (n.feedbackId == 0)
            continue;
        SentState& s = n.sent;
        float md[2];
        if (scene.elements.readMedia(n, md) && (!s.hasMedia || md[0] != s.media[0] || md[1] != s.media[1])) {
            s.media[0] = md[0];
            s.media[1] = md[1];
            s.hasMedia = true;
            scene.events.push(VLQT_EVENT_MEDIA, n.feedbackId, md, sizeof md);
        }

        // Error text: only on change; empty = cleared.
        const QString error = scene.elements.readError(n);
        if (error != s.error) {
            s.error = error;
            const QByteArray utf8 = error.toUtf8();
            scene.events.push(VLQT_EVENT_ERROR, n.feedbackId, utf8.constData(), utf8.size());
        }
        if (n.type == VLQT_ELEMENT_TYPE_QML)
            static_cast<QmlItem*>(n.item)->clearDropNotice(); // "signals dropped" is shown for one poll

        // Buttons: clicked (DelayButton: activated) signals, always on (Bang output).
        if (const quint32 bc = scene.elements.takeClicks(n))
            scene.events.push(VLQT_EVENT_CLICK, n.feedbackId, &bc, sizeof bc);

        // Value inputs: the value of the last user change, captured at the signal (protocol.h EVENT_VALUE).
        QVariant uv;
        // Dialog: the button clicks and closes in order (EVENT_DIALOG), before the EVENT_VALUE of the close they caused. A system dialog
        // reports what the user picked (EVENT_DIALOG_SELECTION) before its close.
        QVariant selection;
        if (scene.elements.takeSelection(n, selection))
            pushSelection(scene, n, selection);
        QVariantList records;
        if (scene.elements.takeDialogRecords(n, records))
            for (qsizetype i = 0; i + 1 < records.size(); i += 2) {
                const quint32 rec[2] = {records[i].toUInt(), records[i + 1].toUInt()};
                scene.events.push(VLQT_EVENT_DIALOG, n.feedbackId, rec, sizeof rec);
            }
        if (scene.elements.takeUserValue(n, uv))
            pushValue(scene, n.feedbackId, uv);

        // SwipeDelegate: the completed swipes per side, after the position they came with.
        quint32 swipeLeft = 0, swipeRight = 0;
        if (scene.elements.takeSwipeActions(n, swipeLeft, swipeRight)) {
            if (swipeLeft > 0)
                scene.events.push(VLQT_EVENT_LEFT_ACTION, n.feedbackId, &swipeLeft, sizeof swipeLeft);
            if (swipeRight > 0)
                scene.events.push(VLQT_EVENT_RIGHT_ACTION, n.feedbackId, &swipeRight, sizeof swipeRight);
        }

        // ListView: the delegate slots that show another row (EVENT_VIEW_SLOT, elements/type_views.cpp). One buffer for all
        // polls (they run on the Qt thread): no allocation per poll.
        static std::vector<qint32> slotRecords;
        // TableView: the column of each slot that changed, before its row (EVENT_VIEW_SLOT_COLUMN).
        if (listView && listView->takeColumnRecords(slotRecords))
            for (size_t i = 0; i + 1 < slotRecords.size(); i += 2)
                scene.events.push(VLQT_EVENT_VIEW_SLOT_COLUMN, n.feedbackId, &slotRecords[i], 2 * sizeof(qint32));
        if (listView && listView->takeRecords(slotRecords))
            for (size_t i = 0; i + 1 < slotRecords.size(); i += 2)
                scene.events.push(VLQT_EVENT_VIEW_SLOT, n.feedbackId, &slotRecords[i], 2 * sizeof(qint32));
        // The selection after a user change (one record), then the activations in order.
        if (listView && listView->takeSelection(slotRecords))
            scene.events.push(VLQT_EVENT_VIEW_SELECTION, n.feedbackId, slotRecords.data(), qsizetype(slotRecords.size() * sizeof(qint32)));
        if (listView && listView->takeActivated(slotRecords))
            for (qint32 row : slotRecords)
                scene.events.push(VLQT_EVENT_VIEW_ACTIVATED, n.feedbackId, &row, sizeof row);
        // TreeView: the expanded items after a user change (one record).
        if (listView && listView->takeExpanded(slotRecords))
            scene.events.push(VLQT_EVENT_VIEW_EXPANDED, n.feedbackId, slotRecords.data(), qsizetype(slotRecords.size() * sizeof(qint32)));
        qint32 column;
        if (listView && listView->takeCurrentColumn(column))
            scene.events.push(VLQT_EVENT_VIEW_CURRENT_COLUMN, n.feedbackId, &column, sizeof column);
    }
}

void watchWindowGeometry(Scene& scene)
{
    QQuickWindow* w = scene.window;
    QObject* ctx = &scene.measure.geometryWatch;
    auto dirty = [&scene] { scene.measure.geometryDirty = true; };
    QObject::connect(w, &QWindow::xChanged, ctx, dirty);
    QObject::connect(w, &QWindow::yChanged, ctx, dirty);
    QObject::connect(w, &QWindow::widthChanged, ctx, dirty);
    QObject::connect(w, &QWindow::heightChanged, ctx, dirty);
    QObject::connect(w, &QWindow::windowStateChanged, ctx, dirty);
    QObject::connect(w, &QWindow::screenChanged, ctx, dirty); // frame margins / DIP mapping may change
    QObject::connect(w, &QWindow::visibleChanged, ctx, dirty);
}

void collectWindowGeometry(Scene& scene)
{
    QQuickWindow* w = scene.window;
    // Same convention as vlqt_window_create: outer top-left (frame position), client size, DIP.
    // Fullscreen has no frame, but Qt (Windows) keeps reporting the old frame margins: client position.
    const Qt::WindowStates st = w->windowStates();
    const QPoint pos = st.testFlag(Qt::WindowFullScreen) ? w->position() : w->framePosition();
    if (!scene.measure.geometryDirty && pos == scene.measure.reportedFramePos)
        return;
    scene.measure.geometryDirty = false;
    scene.measure.reportedFramePos = pos;
    const QPoint client = w->position();
    struct { float x, y, w, h; quint32 flags; float cx, cy; } g{
        float(pos.x()), float(pos.y()), float(w->width()), float(w->height()),
        (st.testFlag(Qt::WindowMinimized) ? quint32(VLQT_WINDOW_STATE_MINIMIZED) : 0u)
            | (st.testFlag(Qt::WindowMaximized) ? quint32(VLQT_WINDOW_STATE_MAXIMIZED) : 0u)
            | (st.testFlag(Qt::WindowFullScreen) ? quint32(VLQT_WINDOW_STATE_FULLSCREEN) : 0u)
            | (w->isVisible() ? quint32(VLQT_WINDOW_STATE_VISIBLE) : 0u),
        float(client.x()), float(client.y())};
    static_assert(sizeof g == 28, "EVENT_WINDOW_GEOMETRY payload");
    scene.events.push(VLQT_EVENT_WINDOW_GEOMETRY, 0, &g, sizeof g);
}

} // namespace vlqt
