#include "elements/type_views.h"

#include "elements/element_entry.h"
#include "elements/element_types.h"
#include "elements/elements.h"
#include "elements/geometry.h"

#include <cmath>
#include <cstring>

namespace vlqt {

// ListView (spike, docs/design/item-views.md). The QML (qml/elements/ListViewElement.qml) is a ListView with
// reuseItems on and a plain delegate: an Item of ROW_HEIGHT with a holder item for the content. Every delegate Qt makes
// takes the lowest free slot number and keeps it until Qt destroys it; a pooled delegate keeps its slot (row -1). The
// content of slot i (child i of the element) sits in the holder and is shown only while the delegate shows the row the
// content was built for (SLOT_ROWS), so a reused delegate is empty for the frame until C# sends the new row's content, never
// wrong. A slot without delegate parks its content hidden under the view.

namespace {

constexpr const char* kListViewQml = "qrc:/vlqt/qml/elements/ListViewElement.qml";

int intAt(const unsigned char* floats, quint32 i)
{
    float f;
    std::memcpy(&f, floats + size_t(i) * 4, sizeof f); // the buffer has no guaranteed alignment
    return std::isfinite(f) ? int(f) : -1;
}

bool setModelEdits(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    return listViewModel(n, true)->applyEdits(v.floats, v.floatCount, err);
}

bool setSlotRows(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    listViewModel(n, true)->setBuiltRows(v.floats, v.floatCount);
    return true;
}

bool setRowHeight(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    if (!std::isfinite(v.f[0]) || v.f[0] <= 0) {
        err = "row height must be > 0";
        return false;
    }
    return writeQml(n.item, rp, qreal(v.f[0]), err);
}

void attachSlotContent(Elements& els, ElementEntry& host, ElementEntry& child, quint32 index)
{
    child.navHost = host.item;
    child.xf->inLayout = false;
    listViewModel(host, true)->attach(child.item, index);
    els.placeAfterReparent(child); // x/y = -anchor, like in a Group
}

void detachSlotContent(Elements&, ElementEntry& host, ElementEntry& child)
{
    if (ListViewModel* m = listViewModel(host, false))
        m->detach(child.item);
    child.item->setParentItem(nullptr);
}

} // namespace

ListViewModel::ListViewModel(QQuickItem* view)
    : QAbstractListModel(view)
    , _view(view)
{
}

int ListViewModel::rowCount(const QModelIndex& parent) const { return parent.isValid() ? 0 : _count; }

QVariant ListViewModel::data(const QModelIndex&, int) const { return {}; }

bool ListViewModel::applyEdits(const unsigned char* floats, quint32 count, std::string& err)
{
    if (count % 3 != 0) {
        err = "model edits must be (op, at, count) triples";
        return false;
    }
    for (quint32 i = 0; i < count; i += 3) {
        const int op = intAt(floats, i), at = intAt(floats, i + 1), n = intAt(floats, i + 2);
        if (op == 0 && n >= 0) {
            beginResetModel();
            _count = n;
            endResetModel();
        } else if (op == 1 && at >= 0 && at <= _count && n > 0) {
            beginInsertRows(QModelIndex(), at, at + n - 1);
            _count += n;
            endInsertRows();
        } else if (op == 2 && at >= 0 && n > 0 && at + n <= _count) {
            beginRemoveRows(QModelIndex(), at, at + n - 1);
            _count -= n;
            endRemoveRows();
        } else {
            err = "bad model edit (" + std::to_string(op) + ", " + std::to_string(at) + ", " + std::to_string(n) + ") at "
                + std::to_string(_count) + " rows";
            return false;
        }
    }
    return true;
}

void ListViewModel::setBuiltRows(const unsigned char* floats, quint32 count)
{
    if (_slots.size() < count)
        _slots.resize(count);
    for (quint32 i = 0; i < _slots.size(); ++i) {
        Slot& s = _slots[i];
        const int built = i < count ? intAt(floats, i) : -1;
        if (s.built == built)
            continue;
        s.built = built;
        if (s.delegate)
            s.delegate->setProperty("vlqtBuiltRow", built);
    }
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
    QQuickItem* holder = s.delegate ? s.delegate->property("vlqtHolder").value<QQuickItem*>() : nullptr;
    s.content->setParentItem(holder ? holder : park());
}

void ListViewModel::attach(QQuickItem* content, quint32 slot)
{
    for (Slot& s : _slots)
        if (s.content == content)
            s.content = nullptr; // moved to another slot
    if (_slots.size() <= slot)
        _slots.resize(size_t(slot) + 1);
    _slots[slot].content = content;
    place(_slots[slot]);
}

void ListViewModel::detach(QQuickItem* content)
{
    for (Slot& s : _slots)
        if (s.content == content)
            s.content = nullptr;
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
    place(s);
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
        m = new ListViewModel(n.item);
        n.item->setProperty("vlqtSlots", QVariant::fromValue<QObject*>(m));
        n.item->setProperty("model", QVariant::fromValue<QObject*>(m));
    }
    return m;
}

TypeDef listViewType()
{
    TypeDef t{VLQT_ELEMENT_TYPE_LIST_VIEW, "LIST_VIEW", kListViewQml,
        {
            {VLQT_PROPERTY_MODEL_EDITS, VLQT_VALUE_TYPE_F32_ARRAY, setModelEdits, nullptr},
            {VLQT_PROPERTY_SLOT_ROWS, VLQT_VALUE_TYPE_F32_ARRAY, setSlotRows, nullptr},
            {VLQT_PROPERTY_ROW_HEIGHT, VLQT_VALUE_TYPE_F32, setRowHeight, "vlqtRowHeight"},
        }};
    t.container = true; // the debug overlay measures its children
    t.attachChild = attachSlotContent;
    t.detachChild = detachSlotContent;
    return t;
}

} // namespace vlqt
