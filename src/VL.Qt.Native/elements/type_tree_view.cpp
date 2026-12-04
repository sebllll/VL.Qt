#include "elements/type_tree_view.h"

#include "elements/element_entry.h"
#include "elements/element_types.h"
#include "elements/elements.h"

#include <algorithm>
#include <climits>
#include <cmath>
#include <cstring>

namespace vlqt {

// TreeView (docs/design/item-views.md). The QML (qml/elements/TreeViewElement.qml) is a TreeView with reuseItems on whose delegate
// is a TreeViewDelegate (style VLQt: indentation, indicator) with an ItemViewSlot as its contentItem, so slots, SLOT_ROWS, taps and
// Row Height work as in a ListView; the slot's row is the item of the delegate's row (itemOfRow), an index into the outline.
//
// The model: a QAbstractItemModel whose index carries its item as internalId. A SET_MODEL command edits the outline (depths, and
// by item the current row, the selection and the expanded items) and rebuilds the tree in one model reset at its end: an edit in
// an outline can give kept items other parents, which Qt's row signals cannot say. The state goes back to Qt after the reset;
// TableView keeps its scroll position. Expanded items are QtNative's (_expanded, by item, also hidden ones and those without
// children); syncExpanded makes Qt's TreeView show them, and Qt's expanded/collapsed signals outside of it are the user's
// (EVENT_VIEW_EXPANDED). Up and Down move by the rows shown, Right and Left expand and collapse.

namespace {

constexpr const char* kTreeViewQml = "qrc:/vlqt/qml/elements/TreeViewElement.qml";

TreeViewModel* treeModel(ElementEntry& n) { return static_cast<TreeViewModel*>(itemViewModel(n, true)); }

bool setTreeRowHeight(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (!std::isfinite(v.f[0]) || v.f[0] < 0) {
        err = "row height must be >= 0";
        return false;
    }
    treeModel(n)->setRowHeight(qreal(v.f[0]));
    // TableView asks the rowHeightProvider of the QML (0 = the height of the delegate).
    n.item->setProperty("vlqtRowHeight", qreal(v.f[0]));
    QMetaObject::invokeMethod(n.item, "forceLayout");
    return true;
}

bool setIndentation(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (!std::isfinite(v.f[0]) || v.f[0] < 0) {
        err = "indentation must be >= 0";
        return false;
    }
    n.item->setProperty("vlqtIndentation", qreal(v.f[0]));
    return true;
}

bool setExpandedProp(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    treeModel(n)->setExpanded(v.ints, v.intCount);
    return true;
}

// The index of a row after one edit (RESET keeps the rows below its count); -1 = removed.
int moveIndex(int i, quint32 kind, qint32 a, qint32 b, qint32 c)
{
    if (i < 0)
        return -1;
    switch (kind) {
    case VLQT_MODEL_EDIT_RESET: return i < a ? i : -1;
    case VLQT_MODEL_EDIT_INSERT: return i >= a ? i + b : i;
    case VLQT_MODEL_EDIT_REMOVE: return i >= a + b ? i - b : i >= a ? -1 : i;
    case VLQT_MODEL_EDIT_MOVE:
        if (i >= a && i < a + c)
            return i - a + b;
        if (i >= a + c)
            i -= c;
        return i >= b ? i + c : i;
    default: return i;
    }
}

} // namespace

TreeViewModel::TreeViewModel(QQuickItem* view, std::shared_ptr<TransformState> xf)
    : ItemViewModel(view, std::move(xf), false)
    , _kidStart{0, 0}
{
    connect(view, SIGNAL(expanded(int,int)), this, SLOT(qtExpanded(int,int)));
    connect(view, SIGNAL(collapsed(int,bool)), this, SLOT(qtCollapsed(int,bool)));
}

QModelIndex TreeViewModel::index(int row, int column, const QModelIndex& parent) const
{
    const qint64 key = parent.isValid() ? qint64(parent.internalId()) + 1 : 0;
    if (column != 0 || row < 0 || key + 1 >= qint64(_kidStart.size()))
        return {};
    const qint32 start = _kidStart[size_t(key)];
    if (row >= _kidStart[size_t(key) + 1] - start)
        return {};
    return createIndex(row, 0, quintptr(_kids[size_t(start + row)]));
}

QModelIndex TreeViewModel::parent(const QModelIndex& child) const
{
    if (!child.isValid() || child.internalId() >= _parentOf.size())
        return {};
    const qint32 p = _parentOf[child.internalId()];
    return p < 0 ? QModelIndex() : createIndex(_rowInParent[size_t(p)], 0, quintptr(p));
}

QModelIndex TreeViewModel::sibling(int row, int column, const QModelIndex& idx) const
{
    if (row == idx.row() && column == idx.column())
        return idx;
    return index(row, column, parent(idx));
}

int TreeViewModel::rowCount(const QModelIndex& parent) const
{
    if (parent.column() > 0)
        return 0;
    const qint64 key = parent.isValid() ? qint64(parent.internalId()) + 1 : 0;
    if (key + 1 >= qint64(_kidStart.size()))
        return 0;
    return _kidStart[size_t(key) + 1] - _kidStart[size_t(key)];
}

int TreeViewModel::columnCount(const QModelIndex& parent) const { return parent.column() > 0 ? 0 : 1; }

bool TreeViewModel::hasChildren(const QModelIndex& parent) const { return rowCount(parent) > 0; }

Qt::ItemFlags TreeViewModel::flags(const QModelIndex& index) const
{
    return index.isValid() ? Qt::ItemIsEnabled | Qt::ItemIsSelectable : Qt::NoItemFlags;
}

QModelIndex TreeViewModel::rowIndex(int item) const
{
    if (item < 0 || item >= _count || size_t(item) >= _rowInParent.size())
        return {};
    return createIndex(_rowInParent[size_t(item)], 0, quintptr(item));
}

int TreeViewModel::rowOf(const QModelIndex& i) const { return i.isValid() ? int(i.internalId()) : -1; }

void TreeViewModel::rebuild()
{
    const size_t n = _depth.size();
    _parentOf.assign(n, -1);
    _rowInParent.assign(n, 0);
    // stack[d] = the last item at depth d: the parent of an item at depth d + 1.
    std::vector<qint32> stack;
    for (size_t i = 0; i < n; ++i) {
        const qint32 d = std::clamp<qint32>(_depth[i], 0, qint32(stack.size()));
        _depth[i] = d;
        stack.resize(size_t(d));
        _parentOf[i] = d > 0 ? stack[size_t(d) - 1] : -1;
        stack.push_back(qint32(i));
    }
    // The children of each parent (key = parent + 1) as runs of _kids, in outline order.
    _kidStart.assign(n + 2, 0);
    for (size_t i = 0; i < n; ++i)
        ++_kidStart[size_t(_parentOf[i] + 1) + 1];
    for (size_t k = 1; k < _kidStart.size(); ++k)
        _kidStart[k] += _kidStart[k - 1];
    _kids.assign(n, 0);
    std::vector<qint32> fill(_kidStart.begin(), _kidStart.end() - 1);
    for (size_t i = 0; i < n; ++i) {
        const size_t key = size_t(_parentOf[i] + 1);
        _rowInParent[i] = fill[key] - _kidStart[key];
        _kids[size_t(fill[key]++)] = qint32(i);
    }
}

bool TreeViewModel::beginEdits(const unsigned char* depths, quint32 count, std::string&)
{
    _pending = depths;
    _pendingCount = depths ? count : 0;
    _pendingUsed = 0;
    _editing = true;
    _editCurrent = current();
    selectedRows(_editSelected);
    return true;
}

bool TreeViewModel::applyEdit(quint32 kind, qint32 a, qint32 b, qint32 c, std::string& err)
{
    const qint64 at = a, n = b, size = qint64(_depth.size());
    auto takeDepths = [&](qint64 count, qint64 where) {
        for (qint64 k = 0; k < count; ++k) {
            qint32 d;
            std::memcpy(&d, _pending + size_t(_pendingUsed++) * 4, sizeof d); // the buffer has no guaranteed alignment
            _depth.insert(_depth.begin() + where + k, d);
            _expanded.insert(_expanded.begin() + where + k, 0);
        }
    };
    bool fits = false;
    switch (kind) {
    case VLQT_MODEL_EDIT_RESET:
        if (a < 0 || qint64(_pendingCount - _pendingUsed) < at)
            break;
        // The items below the new count keep their expanded state, as current row and selection do.
        _expanded.resize(size_t(a), 0);
        _depth.clear();
        _depth.reserve(size_t(a));
        for (qint64 k = 0; k < at; ++k) {
            qint32 d;
            std::memcpy(&d, _pending + size_t(_pendingUsed++) * 4, sizeof d);
            _depth.push_back(d);
        }
        fits = true;
        break;
    case VLQT_MODEL_EDIT_INSERT:
        if (at < 0 || at > size || n <= 0 || size + n > INT_MAX || qint64(_pendingCount - _pendingUsed) < n)
            break;
        takeDepths(n, at);
        fits = true;
        break;
    case VLQT_MODEL_EDIT_REMOVE:
        if (at < 0 || n <= 0 || at + n > size)
            break;
        _depth.erase(_depth.begin() + at, _depth.begin() + at + n);
        _expanded.erase(_expanded.begin() + at, _expanded.begin() + at + n);
        fits = true;
        break;
    case VLQT_MODEL_EDIT_MOVE: {
        const qint64 to = b, count = c;
        if (at < 0 || to < 0 || count <= 0 || at + count > size || to + count > size || to == at)
            break;
        auto move = [&](auto& v) {
            if (to < at)
                std::rotate(v.begin() + to, v.begin() + at, v.begin() + at + count);
            else
                std::rotate(v.begin() + at, v.begin() + at + count, v.begin() + to + count);
        };
        move(_depth);
        move(_expanded);
        fits = true;
        break;
    }
    default:
        err = "unknown kind " + std::to_string(kind);
        return false;
    }
    if (!fits) {
        err = "kind " + std::to_string(kind) + " (" + std::to_string(a) + ", " + std::to_string(b) + ", " + std::to_string(c)
            + ") does not fit " + std::to_string(size) + " rows and " + std::to_string(_pendingCount - _pendingUsed) + " depths";
        return false;
    }
    _editCurrent = moveIndex(_editCurrent, kind, a, b, c);
    for (qint32& row : _editSelected)
        row = moveIndex(row, kind, a, b, c);
    _anchor = moveIndex(_anchor, kind, a, b, c);
    return true;
}

void TreeViewModel::endEdits()
{
    if (!_editing)
        return;
    _editing = false;
    _pending = nullptr;
    beginResetModel();
    _count = int(_depth.size());
    _expanded.resize(_depth.size(), 0);
    rebuild();
    endResetModel();
    // The reset cleared the selection model: the items keep their state.
    for (qint32 item : _editSelected)
        if (item >= 0 && item < _count)
            _selection.select(rowIndex(item), QItemSelectionModel::Select);
    if (_editCurrent >= 0 && _editCurrent < _count)
        _selection.setCurrentIndex(rowIndex(_editCurrent), QItemSelectionModel::NoUpdate);
    syncExpanded(-1);
    bumpRevision();
}

void TreeViewModel::setExpanded(const unsigned char* ints, quint32 count)
{
    std::fill(_expanded.begin(), _expanded.end(), 0);
    for (quint32 i = 0; i < count; ++i) {
        qint32 item;
        std::memcpy(&item, ints + size_t(i) * 4, sizeof item); // the buffer has no guaranteed alignment
        if (item >= 0 && size_t(item) < _expanded.size())
            _expanded[size_t(item)] = 1;
    }
    syncExpanded(-1);
    bumpRevision();
}

bool TreeViewModel::takeExpanded(std::vector<qint32>& out)
{
    if (!_expandedChanged)
        return false;
    _expandedChanged = false;
    out.clear();
    for (size_t i = 0; i < _expanded.size(); ++i)
        if (_expanded[i])
            out.push_back(qint32(i));
    return true;
}

bool TreeViewModel::wantsExpanded(int item) const { return item >= 0 && size_t(item) < _expanded.size() && _expanded[size_t(item)]; }

int TreeViewModel::viewRowOf(int item) const
{
    const QModelIndex i = rowIndex(item);
    if (!i.isValid())
        return -1;
    int row = -1;
    QMetaObject::invokeMethod(_view, "rowAtIndex", Q_RETURN_ARG(int, row), Q_ARG(QModelIndex, i));
    return row;
}

int TreeViewModel::itemAt(int row) const
{
    if (row < 0)
        return -1;
    QModelIndex i;
    QMetaObject::invokeMethod(_view, "index", Q_RETURN_ARG(QModelIndex, i), Q_ARG(int, row), Q_ARG(int, 0));
    return i.isValid() && i.model() == this ? int(i.internalId()) : -1;
}

int TreeViewModel::viewRows() const { return _view->property("rows").toInt(); }

bool TreeViewModel::isExpandedInView(int row) const
{
    bool expanded = false;
    QMetaObject::invokeMethod(_view, "isExpanded", Q_RETURN_ARG(bool, expanded), Q_ARG(int, row));
    return expanded;
}

int TreeViewModel::itemOfRow(int row, int) const { return itemAt(row); }

void TreeViewModel::syncExpanded(int parent)
{
    const bool syncing = _syncing;
    _syncing = true;
    // Only shown items can expand in Qt: the walk goes down only into items that are expanded.
    const size_t key = size_t(parent + 1);
    if (key + 1 < _kidStart.size())
        for (qint32 k = _kidStart[key]; k < _kidStart[key + 1]; ++k) {
            const int item = _kids[size_t(k)];
            if (!itemHasChildren(item))
                continue;
            const int row = viewRowOf(item);
            if (row < 0)
                continue;
            const bool want = wantsExpanded(item), have = isExpandedInView(row);
            if (want && !have)
                QMetaObject::invokeMethod(_view, "expand", Q_ARG(int, row));
            else if (!want && have)
                QMetaObject::invokeMethod(_view, "collapse", Q_ARG(int, row));
            if (want)
                syncExpanded(item);
        }
    _syncing = syncing;
}

void TreeViewModel::qtExpanded(int row, int)
{
    if (_syncing)
        return;
    const int item = itemAt(row);
    if (item < 0)
        return;
    if (!_expanded[size_t(item)]) {
        _expanded[size_t(item)] = 1;
        _expandedChanged = true;
    }
    syncExpanded(item); // the items below it as QtNative keeps them
    bumpRevision();
}

void TreeViewModel::qtCollapsed(int row, bool recursively)
{
    if (_syncing)
        return;
    const int item = itemAt(row);
    if (item < 0)
        return;
    if (_expanded[size_t(item)]) {
        _expanded[size_t(item)] = 0;
        _expandedChanged = true;
    }
    if (recursively)
        for (int i = item + 1; i < _count && _depth[size_t(i)] > _depth[size_t(item)]; ++i)
            if (_expanded[size_t(i)]) {
                _expanded[size_t(i)] = 0;
                _expandedChanged = true;
            }
    bumpRevision();
}

void TreeViewModel::userExpand(int item, bool expand)
{
    const int row = viewRowOf(item);
    if (row >= 0)
        QMetaObject::invokeMethod(_view, expand ? "expand" : "collapse", Q_ARG(int, row)); // qtExpanded / qtCollapsed record it
}

void TreeViewModel::bumpRevision() { _view->setProperty("vlqtRevision", _view->property("vlqtRevision").toInt() + 1); }

void TreeViewModel::scrollTo(int item)
{
    const int row = viewRowOf(item);
    if (row >= 0)
        callQml(_view, "vlqtShowRow", row);
}

void TreeViewModel::selectRange(int a, int b, QItemSelectionModel::SelectionFlags flags)
{
    // The rows shown between the two, or the items between them when one of them is hidden.
    QItemSelection s;
    const int ra = viewRowOf(a), rb = viewRowOf(b);
    const bool shown = ra >= 0 && rb >= 0;
    const int from = shown ? std::min(ra, rb) : std::min(a, b), to = shown ? std::max(ra, rb) : std::max(a, b);
    for (int r = from; r <= to; ++r) {
        const QModelIndex i = rowIndex(shown ? itemAt(r) : r);
        if (i.isValid())
            s.select(i, i);
    }
    _selection.select(s, flags);
}

int TreeViewModel::moveFrom(int cur, int key) const
{
    const int rows = viewRows();
    if (rows <= 0)
        return -1;
    const int row = viewRowOf(cur);
    if (row < 0)
        return itemAt(0);
    return itemAt(key == Qt::Key_Up ? std::max(0, row - 1) : std::min(rows - 1, row + 1));
}

int TreeViewModel::edgeRow(bool end) const
{
    const int rows = viewRows();
    return rows <= 0 ? -1 : itemAt(end ? rows - 1 : 0);
}

bool TreeViewModel::keyPressed(int key, int modifiers)
{
    if (key != Qt::Key_Right && key != Qt::Key_Left)
        return ItemViewModel::keyPressed(key, modifiers);
    const int cur = current();
    const int row = viewRowOf(cur);
    if (row < 0)
        return false;
    const bool expanded = itemHasChildren(cur) && isExpandedInView(row);
    int next = -1;
    if (key == Qt::Key_Right) {
        if (itemHasChildren(cur) && !expanded)
            userExpand(cur, true);
        else if (expanded)
            next = cur + 1; // the first child
    } else {
        if (expanded)
            userExpand(cur, false);
        else
            next = _parentOf[size_t(cur)];
    }
    if (next >= 0) {
        const bool ctrl = modifiers & Qt::ControlModifier, shift = modifiers & Qt::ShiftModifier;
        userSelect(next, ctrl, shift, true);
        userCurrent(next);
    }
    return true;
}

TypeDef treeViewType()
{
    // The ListView's type with the tree's QML, its Row Height, INDENTATION, EXPANDED and the style (the indicator).
    TypeDef t = listViewType();
    t.id = VLQT_ELEMENT_TYPE_TREE_VIEW;
    t.name = "TREE_VIEW";
    t.qmlUrl = kTreeViewQml;
    for (PropDef& p : t.props)
        if (p.id == VLQT_PROPERTY_ROW_HEIGHT)
            p.set = setTreeRowHeight;
    t.props.push_back({VLQT_PROPERTY_INDENTATION, VLQT_VALUE_TYPE_F32, setIndentation, nullptr});
    t.props.push_back({VLQT_PROPERTY_EXPANDED, VLQT_VALUE_TYPE_LIST, setExpandedProp, nullptr});
    t.styled = true;
    return t;
}

} // namespace vlqt
