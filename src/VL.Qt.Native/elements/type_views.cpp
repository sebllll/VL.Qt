#include "elements/type_views.h"

#include "elements/element_entry.h"
#include "elements/element_types.h"
#include "elements/elements.h"
#include "elements/geometry.h"

#include <algorithm>
#include <climits>
#include <cmath>
#include <cstring>

namespace vlqt {

// ListView (docs/design/item-views.md). The QML (qml/elements/ListViewElement.qml) is a ListView with reuseItems on and a
// plain delegate: an Item of height vlqtHeight with a holder item for the content. Every delegate Qt makes takes the lowest
// free slot number and keeps it until Qt destroys it; a pooled delegate keeps its slot (row -1). The content of slot i (child
// i of the element) sits in the holder and is shown only while the delegate shows the row the content was built for
// (SLOT_ROWS), so a reused delegate is empty for the frame until C# sends the new row's content, never wrong. A slot without
// delegate parks its content hidden under the view. The row model changes only through SET_MODEL (applyEdit), so Qt keeps
// the scroll position over inserts, removes and moves.

namespace {

constexpr const char* kListViewQml = "qrc:/vlqt/qml/elements/ListViewElement.qml";

bool setSlotRows(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    listViewModel(n, true)->setBuiltRows(v.ints, v.intCount);
    return true;
}

bool setRowHeight(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (!std::isfinite(v.f[0]) || v.f[0] < 0) {
        err = "row height must be >= 0";
        return false;
    }
    listViewModel(n, true)->setRowHeight(qreal(v.f[0]));
    return true;
}

void attachSlotContent(Elements& els, ElementEntry& host, ElementEntry& child, quint32 index)
{
    child.navHost = host.item;
    child.xf->inLayout = false;
    listViewModel(host, true)->attach(child.item, child.xf, index);
    els.placeAfterReparent(child); // x/y = -anchor, like in a Group
}

void detachSlotContent(Elements&, ElementEntry& host, ElementEntry& child)
{
    if (ListViewModel* m = listViewModel(host, false))
        m->detach(child.item);
    child.item->setParentItem(nullptr);
}

QQuickItem* holderOf(QQuickItem* delegate)
{
    return delegate ? delegate->property("vlqtHolder").value<QQuickItem*>() : nullptr;
}

} // namespace

ListViewModel::ListViewModel(QQuickItem* view, std::shared_ptr<TransformState> xf)
    : QAbstractListModel(view)
    , _view(view)
    , _xf(std::move(xf))
{
    // Scrolling moves the contentItem of the Flickable, not the slot contents: their scene bounds change without a signal
    // of their own (scene/measure.cpp).
    connect(view, SIGNAL(contentXChanged()), this, SLOT(viewMoved()));
    connect(view, SIGNAL(contentYChanged()), this, SLOT(viewMoved()));
}

int ListViewModel::rowCount(const QModelIndex& parent) const { return parent.isValid() ? 0 : _count; }

QVariant ListViewModel::data(const QModelIndex&, int) const { return {}; }

bool ListViewModel::applyEdit(quint32 kind, qint32 a, qint32 b, qint32 c, std::string& err)
{
    const qint64 at = a, n = b;
    switch (kind) {
    case VLQT_MODEL_EDIT_RESET:
        if (a < 0)
            break;
        beginResetModel();
        _count = a;
        endResetModel();
        return true;
    case VLQT_MODEL_EDIT_INSERT:
        if (at < 0 || at > _count || n <= 0 || _count + n > INT_MAX)
            break;
        beginInsertRows(QModelIndex(), a, a + b - 1);
        _count += b;
        endInsertRows();
        return true;
    case VLQT_MODEL_EDIT_REMOVE:
        if (at < 0 || n <= 0 || at + n > _count)
            break;
        beginRemoveRows(QModelIndex(), a, a + b - 1);
        _count -= b;
        endRemoveRows();
        return true;
    case VLQT_MODEL_EDIT_MOVE: {
        // b is the index of the first moved row after the move; Qt wants the row in front of which they go, before the move.
        const qint64 to = b, count = c;
        if (at < 0 || to < 0 || count <= 0 || at + count > _count || to + count > _count || to == at)
            break;
        const int destination = to > at ? b + c : b;
        if (!beginMoveRows(QModelIndex(), a, a + c - 1, QModelIndex(), destination))
            break;
        endMoveRows();
        return true;
    }
    default:
        err = "unknown kind " + std::to_string(kind);
        return false;
    }
    err = "kind " + std::to_string(kind) + " (" + std::to_string(a) + ", " + std::to_string(b) + ", " + std::to_string(c)
        + ") does not fit " + std::to_string(_count) + " rows";
    return false;
}

void ListViewModel::setBuiltRows(const unsigned char* ints, quint32 count)
{
    if (_slots.size() < count)
        _slots.resize(count);
    for (quint32 i = 0; i < _slots.size(); ++i) {
        Slot& s = _slots[i];
        qint32 built = -1;
        if (i < count)
            std::memcpy(&built, ints + size_t(i) * 4, sizeof built); // the buffer has no guaranteed alignment
        if (s.built == built)
            continue;
        s.built = built;
        if (s.delegate)
            s.delegate->setProperty("vlqtBuiltRow", built);
    }
    // The contents of this frame are set (SETs of the children come before SLOT_ROWS): Qt lays out with their heights.
    updateHeights();
}

void ListViewModel::setRowHeight(qreal height)
{
    if (_rowHeight == height)
        return;
    _rowHeight = height;
    for (Slot& s : _slots)
        updateHeight(s);
}

void ListViewModel::updateHeights()
{
    if (_rowHeight > 0)
        return; // fixed rows: set by setRowHeight and slotCreated
    for (Slot& s : _slots)
        updateHeight(s);
}

void ListViewModel::updateHeight(Slot& s)
{
    QQuickItem* holder = holderOf(s.delegate);
    if (!holder)
        return;
    qreal height = _rowHeight;
    if (height <= 0) {
        height = _estimate;
        // The content stays placed like in a Group (its translation is a margin above it); the slot reaches down to the bottom
        // of the content's own bounds (an auto-sized Group may start above its origin).
        if (s.content && s.contentXf && s.built >= 0 && s.built == s.row) {
            const QRectF r = s.content->mapRectToItem(holder, itemBounds(*s.contentXf, s.content));
            // At least one pixel: rows without height would make Qt create a delegate for every row.
            height = std::max<qreal>(1, r.bottom());
            _estimate = height;
        }
    }
    s.delegate->setProperty("vlqtHeight", height);
}

QQuickItem* ListViewModel::park()
{
    if (!_park) {
        _park = new QQuickItem(_view);
        _park->setParentItem(_view);
        _park->setVisible(false);
    }
    return _park;
}

void ListViewModel::place(Slot& s)
{
    if (!s.content)
        return;
    QQuickItem* holder = holderOf(s.delegate);
    s.content->setParentItem(holder ? holder : park());
}

void ListViewModel::attach(QQuickItem* content, std::shared_ptr<TransformState> xf, quint32 slot)
{
    for (Slot& s : _slots)
        if (s.content == content) {
            s.content = nullptr; // moved to another slot
            s.contentXf.reset();
        }
    if (_slots.size() <= slot)
        _slots.resize(size_t(slot) + 1);
    _slots[slot].content = content;
    _slots[slot].contentXf = std::move(xf);
    place(_slots[slot]);
}

void ListViewModel::detach(QQuickItem* content)
{
    for (Slot& s : _slots)
        if (s.content == content) {
            s.content = nullptr;
            s.contentXf.reset();
        }
}

int ListViewModel::slotCreated(QQuickItem* delegate, int row)
{
    size_t i = 0;
    while (i < _slots.size() && _slots[i].delegate)
        ++i;
    if (i == _slots.size())
        _slots.emplace_back();
    Slot& s = _slots[i];
    s.delegate = delegate;
    s.row = row;
    delegate->setProperty("vlqtBuiltRow", s.built);
    connect(delegate, &QQuickItem::yChanged, this, &ListViewModel::viewMoved); // reuse places the delegate at its new row
    place(s);
    updateHeight(s);
    return int(i);
}

void ListViewModel::slotRow(int slot, int row)
{
    if (slot >= 0 && size_t(slot) < _slots.size())
        _slots[size_t(slot)].row = row;
}

void ListViewModel::slotDestroyed(int slot)
{
    if (slot < 0 || size_t(slot) >= _slots.size())
        return;
    Slot& s = _slots[size_t(slot)];
    s.delegate = nullptr;
    s.row = -2;
    place(s); // parked before Qt deletes the delegate with its holder
}

void ListViewModel::viewMoved()
{
    if (_xf)
        markGeometry(*_xf);
}

bool ListViewModel::takeRecords(std::vector<qint32>& out)
{
    out.clear();
    for (size_t i = 0; i < _slots.size(); ++i) {
        Slot& s = _slots[i];
        // A slot only known from attach (no delegate yet) has nothing to report.
        if (s.row == s.reported || (s.reported == -3 && s.row == -2))
            continue;
        s.reported = s.row;
        out.push_back(qint32(i));
        out.push_back(qint32(s.row));
    }
    return !out.empty();
}

void ListViewModel::resetReported()
{
    for (Slot& s : _slots)
        s.reported = -3;
}

ListViewModel* listViewModel(const ElementEntry& n, bool make)
{
    if (n.type != VLQT_ELEMENT_TYPE_LIST_VIEW)
        return nullptr;
    auto* m = qobject_cast<ListViewModel*>(n.item->property("vlqtSlots").value<QObject*>());
    if (!m && make) {
        m = new ListViewModel(n.item, n.xf);
        n.item->setProperty("vlqtSlots", QVariant::fromValue<QObject*>(m));
        n.item->setProperty("model", QVariant::fromValue<QObject*>(m));
    }
    return m;
}

TypeDef listViewType()
{
    TypeDef t{VLQT_ELEMENT_TYPE_LIST_VIEW, "LIST_VIEW", kListViewQml,
        {
            {VLQT_PROPERTY_SLOT_ROWS, VLQT_VALUE_TYPE_LIST, setSlotRows, nullptr},
            {VLQT_PROPERTY_ROW_HEIGHT, VLQT_VALUE_TYPE_F32, setRowHeight, nullptr},
        }};
    t.container = true; // the debug overlay measures its children
    t.attachChild = attachSlotContent;
    t.detachChild = detachSlotContent;
    return t;
}

} // namespace vlqt
