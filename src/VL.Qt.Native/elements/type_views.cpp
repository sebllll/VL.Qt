#include "elements/type_views.h"
#include "elements/type_tree_view.h"

#include "elements/element_entry.h"
#include "elements/element_types.h"
#include "elements/elements.h"
#include "elements/geometry.h"
#include "elements/type_table_view.h"

#include <algorithm>
#include <climits>
#include <cmath>
#include <cstring>

namespace vlqt {

// ListView and GridView (docs/design/item-views.md), one ItemViewModel for both. The QML (qml/elements/ListViewElement.qml and
// GridViewElement.qml) is a ListView or GridView with reuseItems on and a plain delegate (ItemViewSlot.qml): an Item with a holder
// item for the content, as high as vlqtHeight in a list and as large as the cell size in a grid. Every delegate Qt makes takes the lowest
// free slot number and keeps it until Qt destroys it; a pooled delegate keeps its slot (row -1). The content of slot i (child
// i of the element) sits in the holder and is shown only while the delegate shows the row the content was built for
// (SLOT_ROWS), so a reused delegate is empty for the frame until C# sends the new row's content, never wrong. A slot without
// delegate parks its content hidden under the view. The row model changes only through SET_MODEL (applyEdit), so Qt keeps
// the scroll position over inserts, removes and moves.
//
// Current row and selection: a QItemSelectionModel on the row model, so an insert, remove or move takes them along with
// their rows (a reset keeps the rows that still exist); C# moves its copies through the same edits. The ListView's own
// currentIndex and key navigation are not used: a TapHandler in each delegate and Keys on the view call tapped and keyPressed,
// which apply SELECTION_MODE, and a user change goes out as EVENT_VALUE (current row, through vlqtUserValue),
// EVENT_VIEW_SELECTION and EVENT_VIEW_ACTIVATED. VALUE and SELECTION from C# set them without an event. A GridView moves the
// current cell with all four arrow keys, by the cells per line that its size and CELL_SIZE give.

namespace {

constexpr const char* kListViewQml = "qrc:/vlqt/qml/elements/ListViewElement.qml";
constexpr const char* kGridViewQml = "qrc:/vlqt/qml/elements/GridViewElement.qml";

bool setSlotRows(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    itemViewModel(n, true)->setBuiltRows(v.ints, v.intCount);
    return true;
}

bool setCurrentRow(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    itemViewModel(n, true)->setCurrent(v.i);
    return true;
}

bool setSelectionModeProp(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (v.i < VLQT_SELECTION_MODE_NONE || v.i > VLQT_SELECTION_MODE_EXTENDED) {
        err = "unknown selection mode " + std::to_string(v.i);
        return false;
    }
    itemViewModel(n, true)->setSelectionMode(v.i);
    return true;
}

bool setSelectionProp(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    itemViewModel(n, true)->setSelection(v.ints, v.intCount);
    return true;
}

bool setRowHeight(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (!std::isfinite(v.f[0]) || v.f[0] < 0) {
        err = "row height must be >= 0";
        return false;
    }
    itemViewModel(n, true)->setRowHeight(qreal(v.f[0]));
    return true;
}

bool setCellSize(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (!std::isfinite(v.f[0]) || !std::isfinite(v.f[1]) || v.f[0] <= 0 || v.f[1] <= 0) {
        err = "cell size must be > 0";
        return false;
    }
    // The model reads the cell size back from the view for the arrow keys.
    n.item->setProperty("cellWidth", qreal(v.f[0]));
    n.item->setProperty("cellHeight", qreal(v.f[1]));
    return true;
}

bool setFlow(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (v.i < 0 || v.i > 1) {
        err = "unknown flow " + std::to_string(v.i);
        return false;
    }
    n.item->setProperty("flow", v.i); // GridView.FlowLeftToRight = 0, FlowTopToBottom = 1
    return true;
}

void attachSlotContent(Elements& els, ElementEntry& host, ElementEntry& child, quint32 index)
{
    child.navHost = host.item;
    child.xf->inLayout = false;
    itemViewModel(host, true)->attach(child.item, child.xf, index);
    els.placeAfterReparent(child); // x/y = -anchor, like in a Group
}

void detachSlotContent(Elements&, ElementEntry& host, ElementEntry& child)
{
    if (ItemViewModel* m = itemViewModel(host, false))
        m->detach(child.item);
    child.item->setParentItem(nullptr);
}

QQuickItem* holderOf(QQuickItem* delegate)
{
    return delegate ? delegate->property("vlqtHolder").value<QQuickItem*>() : nullptr;
}

} // namespace

ItemViewModel::ItemViewModel(QQuickItem* view, std::shared_ptr<TransformState> xf, bool grid)
    : QAbstractListModel(view)
    , _view(view)
    , _selection(this)
    , _grid(grid)
    , _xf(std::move(xf))
    , _mode(VLQT_SELECTION_MODE_SINGLE)
{
    // Scrolling moves the contentItem of the Flickable, not the slot contents: their scene bounds change without a signal
    // of their own (scene/measure.cpp).
    connect(view, SIGNAL(contentXChanged()), this, SLOT(viewMoved()));
    connect(view, SIGNAL(contentYChanged()), this, SLOT(viewMoved()));
}

int ItemViewModel::rowCount(const QModelIndex& parent) const { return parent.isValid() ? 0 : _count; }

QVariant ItemViewModel::data(const QModelIndex&, int) const { return {}; }

bool ItemViewModel::beginEdits(const unsigned char*, quint32 count, std::string& err)
{
    if (count == 0)
        return true;
    err = "depths are for a TreeView only";
    return false;
}

bool ItemViewModel::applyEdit(quint32 kind, qint32 a, qint32 b, qint32 c, std::string& err)
{
    const qint64 at = a, n = b;
    switch (kind) {
    case VLQT_MODEL_EDIT_RESET:
        if (a < 0)
            break;
    {
        // A reset clears the selection model: the rows that still exist stay current and selected (as C# keeps them).
        const int current = this->current();
        std::vector<qint32> selected;
        selectedRows(selected);
        beginResetModel();
        _count = a;
        endResetModel();
        for (qint32 row : selected)
            if (row < _count)
                _selection.select(rowIndex(row), QItemSelectionModel::Select);
        if (current < _count)
            _selection.setCurrentIndex(rowIndex(current), QItemSelectionModel::NoUpdate);
        if (_anchor >= _count)
            _anchor = -1;
        return true;
    }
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

void ItemViewModel::setBuiltRows(const unsigned char* ints, quint32 count)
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

void ItemViewModel::setColumnCount(int count)
{
    _columnCount = std::max(0, count);
}

void ItemViewModel::setSelectionBehavior(int flags)
{
    _behavior = flags;
}

void ItemViewModel::setRowHeight(qreal height)
{
    if (_rowHeight == height)
        return;
    _rowHeight = height;
    for (Slot& s : _slots)
        updateHeight(s);
}

void ItemViewModel::updateHeights()
{
    if (_grid || _rowHeight > 0)
        return; // fixed rows: set by setRowHeight and slotCreated; a grid cell has the cell size
    for (Slot& s : _slots)
        updateHeight(s);
}

void ItemViewModel::updateHeight(Slot& s)
{
    if (_grid)
        return;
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

QQuickItem* ItemViewModel::park()
{
    if (!_park) {
        _park = new QQuickItem(_view);
        _park->setParentItem(_view);
        _park->setVisible(false);
    }
    return _park;
}

void ItemViewModel::place(Slot& s)
{
    if (!s.content)
        return;
    QQuickItem* holder = holderOf(s.delegate);
    s.content->setParentItem(holder ? holder : park());
}

void ItemViewModel::attach(QQuickItem* content, std::shared_ptr<TransformState> xf, quint32 slot)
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

void ItemViewModel::detach(QQuickItem* content)
{
    for (Slot& s : _slots)
        if (s.content == content) {
            s.content = nullptr;
            s.contentXf.reset();
        }
}

int ItemViewModel::slotCreated(QQuickItem* delegate, int row)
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
    // Reuse places the delegate at its new row or cell.
    connect(delegate, &QQuickItem::xChanged, this, &ItemViewModel::viewMoved);
    connect(delegate, &QQuickItem::yChanged, this, &ItemViewModel::viewMoved);
    place(s);
    updateHeight(s);
    return int(i);
}

void ItemViewModel::slotRow(int slot, int row)
{
    if (slot >= 0 && size_t(slot) < _slots.size())
        _slots[size_t(slot)].row = row;
}

void ItemViewModel::slotDestroyed(int slot)
{
    if (slot < 0 || size_t(slot) >= _slots.size())
        return;
    Slot& s = _slots[size_t(slot)];
    s.delegate = nullptr;
    s.row = -2;
    place(s); // parked before Qt deletes the delegate with its holder
}

void ItemViewModel::viewMoved()
{
    if (_xf)
        markGeometry(*_xf);
}

bool ItemViewModel::takeRecords(std::vector<qint32>& out)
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

void ItemViewModel::resetReported()
{
    for (Slot& s : _slots)
        s.reported = -3;
}

int ItemViewModel::current() const
{
    const QModelIndex c = _selection.currentIndex();
    return c.isValid() ? rowOf(c) : -1;
}

void ItemViewModel::selectedRows(std::vector<qint32>& out) const
{
    out.clear();
    for (const QModelIndex& i : _selection.selectedIndexes())
        out.push_back(qint32(rowOf(i)));
    std::sort(out.begin(), out.end());
}

void ItemViewModel::setSelectionMode(int mode) { _mode = mode; }

void ItemViewModel::setSelection(const unsigned char* ints, quint32 count)
{
    QItemSelection s;
    for (quint32 i = 0; i < count; ++i) {
        qint32 row;
        std::memcpy(&row, ints + size_t(i) * 4, sizeof row); // the buffer has no guaranteed alignment
        if (row >= 0 && row < _count)
            s.select(rowIndex(row), rowIndex(row));
    }
    _selection.select(s, QItemSelectionModel::ClearAndSelect);
}

void ItemViewModel::setCurrent(int row)
{
    if (row < 0 || row >= _count)
        row = -1;
    if (row == current())
        return; // also after an edit that moved it: C# sends the moved row, and the view stays where it is
    _selection.setCurrentIndex(row >= 0 ? rowIndex(row) : QModelIndex(), QItemSelectionModel::NoUpdate);
    if (row >= 0)
        scrollTo(row);
}

void ItemViewModel::scrollTo(int row)
{
    // ListView.Contain and GridView.Contain are 4; a TableView scrolls to the row and column of the cell through the function of
    // its QML (TableViewElement.qml).
    if (_table) {
        const int columns = std::max(1, _columnCount);
        QMetaObject::invokeMethod(_view, "vlqtPositionCell", Q_ARG(QVariant, row / columns), Q_ARG(QVariant, row % columns));
    } else {
        QMetaObject::invokeMethod(_view, "positionViewAtIndex", Q_ARG(int, row), Q_ARG(int, 4));
    }
}

QItemSelection ItemViewModel::cellRanges(std::vector<int>& cells) const
{
    std::sort(cells.begin(), cells.end());
    cells.erase(std::unique(cells.begin(), cells.end()), cells.end());
    QItemSelection s;
    for (size_t i = 0; i < cells.size();) {
        size_t j = i;
        while (j + 1 < cells.size() && cells[j + 1] == cells[j] + 1)
            ++j;
        s.select(index(cells[i]), index(cells[j]));
        i = j + 1;
    }
    return s;
}

QItemSelection ItemViewModel::unitOf(int row) const
{
    if (!_table)
        return QItemSelection(rowIndex(row), rowIndex(row));
    // SELECTION_BEHAVIOR: the cell, all cells of its row, all cells of its column, or a union of them (none set = the cell).
    const int columns = std::max(1, _columnCount);
    const int flags = _behavior & VLQT_SELECTION_BEHAVIOR_ALL ? _behavior : VLQT_SELECTION_BEHAVIOR_CELL;
    std::vector<int> cells;
    if (flags & VLQT_SELECTION_BEHAVIOR_CELL)
        cells.push_back(row);
    if (flags & VLQT_SELECTION_BEHAVIOR_ROW)
        for (int i = row - row % columns; i < std::min(_count, row - row % columns + columns); ++i)
            cells.push_back(i);
    if (flags & VLQT_SELECTION_BEHAVIOR_COLUMN)
        for (int i = row % columns; i < _count; i += columns)
            cells.push_back(i);
    return cellRanges(cells);
}

void ItemViewModel::selectRange(int a, int b, QItemSelectionModel::SelectionFlags flags)
{
    if (!_table) {
        _selection.select(QItemSelection(rowIndex(std::min(a, b)), rowIndex(std::max(a, b))), flags);
        return;
    }
    // A table: per SELECTION_BEHAVIOR the cells from a to b (row by row), the rows between theirs, the columns between theirs.
    const int columns = std::max(1, _columnCount);
    const int flagsOn = _behavior & VLQT_SELECTION_BEHAVIOR_ALL ? _behavior : VLQT_SELECTION_BEHAVIOR_CELL;
    std::vector<int> cells;
    if (flagsOn & VLQT_SELECTION_BEHAVIOR_CELL)
        for (int i = std::min(a, b); i <= std::max(a, b); ++i)
            cells.push_back(i);
    if (flagsOn & VLQT_SELECTION_BEHAVIOR_ROW)
        for (int i = std::min(a, b) / columns * columns; i < std::min(_count, (std::max(a, b) / columns + 1) * columns); ++i)
            cells.push_back(i);
    if (flagsOn & VLQT_SELECTION_BEHAVIOR_COLUMN) {
        const int first = std::min(a % columns, b % columns), last = std::max(a % columns, b % columns);
        for (int i = 0; i < _count; ++i)
            if (i % columns >= first && i % columns <= last)
                cells.push_back(i);
    }
    _selection.select(cellRanges(cells), flags);
}

void ItemViewModel::userCurrent(int row)
{
    if (row == current())
        return;
    _selection.setCurrentIndex(rowIndex(row), QItemSelectionModel::NoUpdate);
    scrollTo(row);
    _view->setProperty("vlqtUserValue", row);
    _view->setProperty("vlqtUserCount", _view->property("vlqtUserCount").toInt() + 1);
}

void ItemViewModel::select(int row, QItemSelectionModel::SelectionFlags flags) { _selection.select(unitOf(row), flags); }

void ItemViewModel::toggle(int row)
{
    // The unit of the row (a table: the cells of SELECTION_BEHAVIOR) goes as one: off if the row is selected, on if not.
    select(row, _selection.isSelected(rowIndex(row)) ? QItemSelectionModel::Deselect : QItemSelectionModel::Select);
}

void ItemViewModel::userSelect(int row, bool ctrl, bool shift, bool key)
{
    selectedRows(_scratch);
    switch (_mode) {
    case VLQT_SELECTION_MODE_SINGLE:
        // Ctrl+tap on the selected row clears it; Ctrl+key moves only the current row.
        if (ctrl && !key)
            select(row, _selection.isSelected(index(row)) ? QItemSelectionModel::Clear : QItemSelectionModel::ClearAndSelect);
        else if (!ctrl)
            select(row, QItemSelectionModel::ClearAndSelect);
        break;
    case VLQT_SELECTION_MODE_MULTI:
        if (!key)
            toggle(row);
        break;
    case VLQT_SELECTION_MODE_EXTENDED:
        if (shift) {
            if (_anchor < 0 || _anchor >= _count)
                _anchor = row;
            selectRange(_anchor, row, ctrl ? QItemSelectionModel::Select : QItemSelectionModel::ClearAndSelect);
        } else if (ctrl) {
            if (!key)
                toggle(row);
            _anchor = row;
        } else {
            select(row, QItemSelectionModel::ClearAndSelect);
            _anchor = row;
        }
        break;
    default: // NONE
        return;
    }
    std::vector<qint32> now;
    selectedRows(now);
    if (now != _scratch)
        _selectionChanged = true;
}

void ItemViewModel::activate(int row) { _activated.push_back(qint32(row)); }

void ItemViewModel::tapped(int row, int modifiers)
{
    if (row < 0 || row >= _count)
        return;
    _view->forceActiveFocus(Qt::MouseFocusReason); // keys move from the tapped row on
    const bool ctrl = modifiers & Qt::ControlModifier, shift = modifiers & Qt::ShiftModifier;
    userSelect(row, ctrl, shift, false);
    userCurrent(row);
    if (!ctrl && !shift)
        activate(row);
}

int ItemViewModel::moveFrom(int cur, int key) const
{
    // The row after an arrow key; -1 = at the edge, nothing moves. A list moves with Up and Down. A grid has lines of perLine
    // cells (rows when the cells fill rows, columns when they fill columns, as Qt counts them from the size of the view): the two
    // keys along a line move by one inside it, the two across move by perLine; nothing wraps.
    if (_table) {
        // A table: the cells fill rows of COLUMN_COUNT; Left and Right move inside a row, Up and Down by a row; nothing wraps.
        if (cur < 0)
            return 0;
        const int columns = std::max(1, _columnCount);
        int next = cur;
        switch (key) {
        case Qt::Key_Left: next = cur % columns == 0 ? -1 : cur - 1; break;
        case Qt::Key_Right: next = cur % columns == columns - 1 ? -1 : cur + 1; break;
        case Qt::Key_Up: next = cur - columns; break;
        default: next = cur + columns; break;
        }
        return next >= 0 && next < _count ? next : -1;
    }
    if (!_grid)
        return cur < 0 ? 0 : key == Qt::Key_Up ? std::max(0, cur - 1) : std::min(_count - 1, cur + 1);
    if (cur < 0)
        return 0;
    const bool leftToRight = _view->property("flow").toInt() == 0;
    const qreal extent = leftToRight ? _view->width() / std::max<qreal>(1, _view->property("cellWidth").toReal())
                                     : _view->height() / std::max<qreal>(1, _view->property("cellHeight").toReal());
    const int perLine = std::max(1, int(extent));
    const bool back = key == Qt::Key_Left || key == Qt::Key_Up;
    const bool along = leftToRight ? (key == Qt::Key_Left || key == Qt::Key_Right) : (key == Qt::Key_Up || key == Qt::Key_Down);
    const int next = cur + (along ? (back ? -1 : 1) : (back ? -perLine : perLine));
    if (next < 0 || next >= _count || (along && next / perLine != cur / perLine))
        return -1;
    return next;
}

bool ItemViewModel::keyPressed(int key, int modifiers)
{
    if (_count == 0)
        return false;
    const bool ctrl = modifiers & Qt::ControlModifier, shift = modifiers & Qt::ShiftModifier;
    const int cur = current();
    int row;
    switch (key) {
    case Qt::Key_Left:
    case Qt::Key_Right:
        if (!_grid && !_table)
            return false;
        [[fallthrough]];
    case Qt::Key_Up:
    case Qt::Key_Down:
        row = moveFrom(cur, key);
        if (row < 0)
            return true; // at the edge of the grid or table: the key is used, nothing moves
        break;
    case Qt::Key_Home: row = edgeRow(false); break;
    case Qt::Key_End: row = edgeRow(true); break;
    case Qt::Key_Space:
        if (cur < 0)
            return false;
        // MULTI toggles, EXTENDED with Ctrl toggles, SINGLE selects.
        if (_mode == VLQT_SELECTION_MODE_MULTI || (_mode == VLQT_SELECTION_MODE_EXTENDED && ctrl))
            userSelect(cur, true, false, false);
        else
            userSelect(cur, false, false, false);
        return true;
    case Qt::Key_Return:
    case Qt::Key_Enter:
        if (cur < 0)
            return false;
        activate(cur);
        return true;
    default:
        return false;
    }
    userSelect(row, ctrl, shift, true);
    userCurrent(row);
    return true;
}

bool ItemViewModel::takeSelection(std::vector<qint32>& out)
{
    if (!_selectionChanged)
        return false;
    _selectionChanged = false;
    selectedRows(out);
    return true;
}

bool ItemViewModel::takeActivated(std::vector<qint32>& out)
{
    out.swap(_activated);
    _activated.clear();
    return !out.empty();
}

ItemViewModel* itemViewModel(const ElementEntry& n, bool make)
{
    if (n.type != VLQT_ELEMENT_TYPE_LIST_VIEW && n.type != VLQT_ELEMENT_TYPE_GRID_VIEW && n.type != VLQT_ELEMENT_TYPE_TREE_VIEW
        && n.type != VLQT_ELEMENT_TYPE_TABLE_VIEW)
        return nullptr;
    auto* m = qobject_cast<ItemViewModel*>(n.item->property("vlqtSlots").value<QObject*>());
    if (!m && make) {
        m = n.type == VLQT_ELEMENT_TYPE_TREE_VIEW ? new TreeViewModel(n.item, n.xf)
                                                  : new ItemViewModel(n.item, n.xf, n.type == VLQT_ELEMENT_TYPE_GRID_VIEW);
        n.item->setProperty("vlqtSlots", QVariant::fromValue<QObject*>(m));
        if (n.type == VLQT_ELEMENT_TYPE_TABLE_VIEW) {
            m->setTable(true);
            tableModelFor(n, m); // the table's model wraps the rows (type_table_view.cpp)
        } else {
            n.item->setProperty("model", QVariant::fromValue<QObject*>(m));
        }
    }
    return m;
}

Setter itemViewSetter(quint16 property)
{
    switch (property) {
    case VLQT_PROPERTY_SLOT_ROWS: return setSlotRows;
    case VLQT_PROPERTY_VALUE: return setCurrentRow;
    case VLQT_PROPERTY_SELECTION_MODE: return setSelectionModeProp;
    case VLQT_PROPERTY_SELECTION: return setSelectionProp;
    default: return nullptr;
    }
}

void configureItemViewType(TypeDef& t)
{
    t.container = true; // the debug overlay measures its children
    t.attachChild = attachSlotContent;
    t.detachChild = detachSlotContent;
}

TypeDef listViewType()
{
    TypeDef t{VLQT_ELEMENT_TYPE_LIST_VIEW, "LIST_VIEW", kListViewQml,
        {
            {VLQT_PROPERTY_SLOT_ROWS, VLQT_VALUE_TYPE_LIST, setSlotRows, nullptr},
            {VLQT_PROPERTY_ROW_HEIGHT, VLQT_VALUE_TYPE_F32, setRowHeight, nullptr},
            {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_I32, setCurrentRow, nullptr},
            {VLQT_PROPERTY_SELECTION_MODE, VLQT_VALUE_TYPE_I32, setSelectionModeProp, nullptr},
            {VLQT_PROPERTY_SELECTION, VLQT_VALUE_TYPE_LIST, setSelectionProp, nullptr},
        }};
    t.container = true; // the debug overlay measures its children
    t.attachChild = attachSlotContent;
    t.detachChild = detachSlotContent;
    return t;
}

TypeDef gridViewType()
{
    TypeDef t{VLQT_ELEMENT_TYPE_GRID_VIEW, "GRID_VIEW", kGridViewQml,
        {
            {VLQT_PROPERTY_SLOT_ROWS, VLQT_VALUE_TYPE_LIST, setSlotRows, nullptr},
            {VLQT_PROPERTY_CELL_SIZE, VLQT_VALUE_TYPE_VEC2, setCellSize, nullptr},
            {VLQT_PROPERTY_FLOW, VLQT_VALUE_TYPE_I32, setFlow, nullptr},
            {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_I32, setCurrentRow, nullptr},
            {VLQT_PROPERTY_SELECTION_MODE, VLQT_VALUE_TYPE_I32, setSelectionModeProp, nullptr},
            {VLQT_PROPERTY_SELECTION, VLQT_VALUE_TYPE_LIST, setSelectionProp, nullptr},
        }};
    t.container = true;
    t.attachChild = attachSlotContent;
    t.detachChild = detachSlotContent;
    return t;
}

} // namespace vlqt
