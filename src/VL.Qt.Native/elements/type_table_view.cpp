#include "elements/type_table_view.h"

#include "elements/element_entry.h"
#include "elements/element_types.h"
#include "elements/type_views.h"

#include <QtCore/QPointer>
#include <QtQuick/QQuickItem>

#include <algorithm>
#include <climits>
#include <cmath>
#include <cstring>
#include <unordered_map>
#include <utility>
#include <vector>

namespace vlqt {

// TableView and the header views (docs/design/item-views.md). A TableView element is an ItemViewModel for its cells (shared with
// ListView and GridView: edits, slots, current cell, selection, taps, keys; a row there is a cell here), which fill rows of
// COLUMN_COUNT cells row-major. The QML TableView gets a TableModelAdapter as its model: the rows and columns those cells make. Each
// delegate reports the cell index of its row and column (row * columns + column) to ItemViewModel as its row; a delegate past the
// last cell shows nothing. Column widths and the row height reach the QML as properties and a relayout, because Qt reads them
// through providers. A header view is its own element; VIEW_LINK says which table it follows: the table registers
// under its key, a header with the same key gets that table as its syncView (also when the table comes later; a table that
// goes away leaves the header unlinked). All of it runs on the Qt thread.

namespace {

constexpr const char* kTableViewQml = "qrc:/vlqt/qml/elements/TableViewElement.qml";
constexpr const char* kHorizontalHeaderQml = "qrc:/vlqt/qml/elements/HorizontalHeaderViewElement.qml";
constexpr const char* kVerticalHeaderQml = "qrc:/vlqt/qml/elements/VerticalHeaderViewElement.qml";

// The tables by link key and the header views waiting for or following one. Pointers die with their items.
std::unordered_map<qint32, QPointer<QQuickItem>> s_tables;
std::vector<std::pair<QPointer<QQuickItem>, qint32>> s_headers;

void relinkHeaders()
{
    for (auto it = s_headers.begin(); it != s_headers.end();) {
        if (!it->first) {
            it = s_headers.erase(it);
            continue;
        }
        QQuickItem* table = nullptr;
        const auto t = s_tables.find(it->second);
        if (it->second != 0 && t != s_tables.end())
            table = t->second.data();
        it->first->setProperty("vlqtTable", QVariant::fromValue<QObject*>(table)); // null while there is no table
        ++it;
    }
    for (auto it = s_tables.begin(); it != s_tables.end();)
        it = it->second ? std::next(it) : s_tables.erase(it);
}

bool setViewLink(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    const qint32 key = v.i;
    if (n.type == VLQT_ELEMENT_TYPE_TABLE_VIEW) {
        for (auto it = s_tables.begin(); it != s_tables.end();)
            it = it->second == n.item ? s_tables.erase(it) : std::next(it);
        if (key != 0)
            s_tables[key] = n.item;
    } else {
        for (auto& h : s_headers)
            if (h.first == n.item) {
                h.second = key;
                relinkHeaders();
                return true;
            }
        s_headers.emplace_back(QPointer<QQuickItem>(n.item), key);
    }
    relinkHeaders();
    return true;
}

TableModelAdapter* adapterOf(const ElementEntry& n)
{
    itemViewModel(n, true); // makes the adapter on first use
    return qobject_cast<TableModelAdapter*>(n.item->property("vlqtTableModel").value<QObject*>());
}

bool setColumnCount(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (v.i < 0) {
        err = "column count must be >= 0";
        return false;
    }
    if (n.type == VLQT_ELEMENT_TYPE_TABLE_VIEW) {
        // The delegates compute their cell from vlqtColumnCount: it is set before the adapter makes them anew.
        itemViewModel(n, true)->setColumnCount(v.i);
        n.item->setProperty("vlqtColumnCount", v.i);
        adapterOf(n)->setColumnCount(v.i);
    } else if (auto* m = qobject_cast<HeaderModel*>(n.item->property("vlqtHeaderModel").value<QObject*>())) {
        m->setCount(v.i);
    }
    return true;
}

bool setColumnWidths(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    QVariantList widths;
    for (quint32 i = 0; i < v.floatCount; ++i) {
        float w;
        std::memcpy(&w, v.floats + size_t(i) * 4, sizeof w); // the buffer is not aligned for float
        if (!std::isfinite(w) || w <= 0) {
            err = "column width must be > 0";
            return false;
        }
        widths.push_back(double(w));
    }
    n.item->setProperty("vlqtColumnWidths", widths);
    QMetaObject::invokeMethod(n.item, "forceLayout"); // Qt reads the widths through columnWidthProvider
    return true;
}

bool setTableRowHeight(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (!std::isfinite(v.f[0]) || v.f[0] <= 0) {
        err = "row height must be > 0";
        return false;
    }
    n.item->setProperty("vlqtRowHeight", qreal(v.f[0]));
    QMetaObject::invokeMethod(n.item, "forceLayout");
    return true;
}

bool setSelectionBehavior(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (v.i < 0 || v.i > VLQT_SELECTION_BEHAVIOR_ALL) {
        err = "unknown selection behavior " + std::to_string(v.i);
        return false;
    }
    itemViewModel(n, true)->setSelectionBehavior(v.i);
    return true;
}

HeaderModel* headerModelOf(ElementEntry& n)
{
    auto* m = qobject_cast<HeaderModel*>(n.item->property("vlqtHeaderModel").value<QObject*>());
    if (!m) {
        m = new HeaderModel(n.type == VLQT_ELEMENT_TYPE_HORIZONTAL_HEADER_VIEW, n.item);
        n.item->setProperty("vlqtHeaderModel", QVariant::fromValue<QObject*>(m));
        n.item->setProperty("model", QVariant::fromValue<QObject*>(m));
    }
    return m;
}

bool setHeaderTitles(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    headerModelOf(n)->setTitles(v.strings);
    return true;
}

bool setHeaderColumnCount(Elements& els, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    headerModelOf(n);
    return setColumnCount(els, n, rp, v, err);
}

} // namespace

TableModelAdapter::TableModelAdapter(ItemViewModel* cells)
    : QAbstractTableModel(cells)
    , _cells(cells)
{
    // An edit of the cells shifts the cells behind it through the rows. The delegates keep their row and column and so their cell
    // index (C# builds the content of the cell anew), so only the number of rows changes here, at the end.
    connect(cells, &QAbstractItemModel::rowsInserted, this, &TableModelAdapter::updateRows);
    connect(cells, &QAbstractItemModel::rowsRemoved, this, &TableModelAdapter::updateRows);
    connect(cells, &QAbstractItemModel::rowsMoved, this, &TableModelAdapter::updateRows);
    connect(cells, &QAbstractItemModel::modelReset, this, &TableModelAdapter::updateRows);
}

int TableModelAdapter::rowCount(const QModelIndex& parent) const { return parent.isValid() ? 0 : _rows; }

int TableModelAdapter::columnCount(const QModelIndex& parent) const { return parent.isValid() ? 0 : _columns; }

QVariant TableModelAdapter::data(const QModelIndex&, int) const { return {}; }

int TableModelAdapter::rowsFor(int columns) const
{
    return columns > 0 ? int((qint64(_cells->rowCount()) + columns - 1) / columns) : 0;
}

void TableModelAdapter::updateRows()
{
    const int rows = rowsFor(_columns);
    if (rows > _rows) {
        beginInsertRows(QModelIndex(), _rows, rows - 1);
        _rows = rows;
        endInsertRows();
    } else if (rows < _rows) {
        beginRemoveRows(QModelIndex(), rows, _rows - 1);
        _rows = rows;
        endRemoveRows();
    }
}

void TableModelAdapter::setColumnCount(int count)
{
    if (count == _columns)
        return;
    // Every cell moves to another row and column: the table is laid out anew.
    beginResetModel();
    _columns = count;
    _rows = rowsFor(count);
    endResetModel();
}

HeaderModel::HeaderModel(bool horizontal, QObject* parent)
    : QAbstractTableModel(parent)
    , _horizontal(horizontal)
{
}

int HeaderModel::rowCount(const QModelIndex& parent) const { return parent.isValid() || _horizontal ? 0 : _count; }

int HeaderModel::columnCount(const QModelIndex& parent) const { return parent.isValid() || !_horizontal ? 0 : _count; }

QVariant HeaderModel::data(const QModelIndex&, int) const { return {}; }

QVariant HeaderModel::headerData(int section, Qt::Orientation orientation, int role) const
{
    if (role != Qt::DisplayRole || orientation != (_horizontal ? Qt::Horizontal : Qt::Vertical))
        return {};
    return section >= 0 && section < _titles.size() ? _titles[section] : QString();
}

void HeaderModel::setCount(int count)
{
    if (count == _count)
        return;
    beginResetModel();
    _count = count;
    endResetModel();
}

void HeaderModel::setTitles(const QStringList& titles)
{
    if (titles == _titles)
        return;
    _titles = titles;
    if (_count > 0)
        emit headerDataChanged(_horizontal ? Qt::Horizontal : Qt::Vertical, 0, _count - 1);
}

void tableModelFor(const ElementEntry& n, ItemViewModel* cells)
{
    auto* adapter = new TableModelAdapter(cells);
    n.item->setProperty("vlqtTableModel", QVariant::fromValue<QObject*>(adapter));
    n.item->setProperty("model", QVariant::fromValue<QObject*>(adapter));
}

TypeDef tableViewType()
{
    TypeDef t{VLQT_ELEMENT_TYPE_TABLE_VIEW, "TABLE_VIEW", kTableViewQml,
        {
            {VLQT_PROPERTY_SLOT_ROWS, VLQT_VALUE_TYPE_LIST, itemViewSetter(VLQT_PROPERTY_SLOT_ROWS), nullptr},
            {VLQT_PROPERTY_VIEW_LINK, VLQT_VALUE_TYPE_I32, setViewLink, nullptr},
            {VLQT_PROPERTY_COLUMN_COUNT, VLQT_VALUE_TYPE_I32, setColumnCount, nullptr},
            {VLQT_PROPERTY_COLUMN_WIDTHS, VLQT_VALUE_TYPE_F32_ARRAY, setColumnWidths, nullptr},
            {VLQT_PROPERTY_ROW_HEIGHT, VLQT_VALUE_TYPE_F32, setTableRowHeight, nullptr},
            {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_I32, itemViewSetter(VLQT_PROPERTY_VALUE), nullptr},
            {VLQT_PROPERTY_SELECTION_MODE, VLQT_VALUE_TYPE_I32, itemViewSetter(VLQT_PROPERTY_SELECTION_MODE), nullptr},
            {VLQT_PROPERTY_SELECTION_BEHAVIOR, VLQT_VALUE_TYPE_I32, setSelectionBehavior, nullptr},
            {VLQT_PROPERTY_SELECTION, VLQT_VALUE_TYPE_LIST, itemViewSetter(VLQT_PROPERTY_SELECTION), nullptr},
        }};
    configureItemViewType(t);
    return t;
}

TypeDef horizontalHeaderViewType()
{
    return TypeDef{VLQT_ELEMENT_TYPE_HORIZONTAL_HEADER_VIEW, "HORIZONTAL_HEADER_VIEW", kHorizontalHeaderQml,
        {
            {VLQT_PROPERTY_VIEW_LINK, VLQT_VALUE_TYPE_I32, setViewLink, nullptr},
            {VLQT_PROPERTY_COLUMN_COUNT, VLQT_VALUE_TYPE_I32, setHeaderColumnCount, nullptr},
            {VLQT_PROPERTY_HEADER_TITLES, VLQT_VALUE_TYPE_LIST, setHeaderTitles, nullptr},
        }};
}

TypeDef verticalHeaderViewType()
{
    return TypeDef{VLQT_ELEMENT_TYPE_VERTICAL_HEADER_VIEW, "VERTICAL_HEADER_VIEW", kVerticalHeaderQml,
        {
            {VLQT_PROPERTY_VIEW_LINK, VLQT_VALUE_TYPE_I32, setViewLink, nullptr},
            {VLQT_PROPERTY_COLUMN_COUNT, VLQT_VALUE_TYPE_I32, setHeaderColumnCount, nullptr},
            {VLQT_PROPERTY_HEADER_TITLES, VLQT_VALUE_TYPE_LIST, setHeaderTitles, nullptr},
        }};
}

} // namespace vlqt
