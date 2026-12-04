#pragma once
// TableView and its header views (docs/design/item-views.md): the ListView path on cells. The cells are the rows of an ItemViewModel
// (elements/type_views.h: SET_MODEL edits, slots, current cell, selection); the QML TableView shows them through TableModelAdapter,
// a table model of the rows that COLUMN_COUNT cells each make (row-major, the last row may be partly empty) and carries no data.
// A slot is a cell: the delegate (qml/elements/TableViewElement.qml, the slot of ItemViewSlot.qml) reports its cell index as its row.
// HorizontalHeaderView and VerticalHeaderView are separate elements: they find the table by VIEW_LINK (a key the table carries
// too) and follow it through syncView, which Qt takes the scroll position and the column widths or row heights from.
#include <QtCore/QAbstractTableModel>
#include <QtCore/QStringList>

#include "elements/element_types.h"

namespace vlqt {

class ItemViewModel;
struct ElementEntry;

// The table model of a TableView element: the cells of an ItemViewModel in rows of a number of columns, without data.
class TableModelAdapter : public QAbstractTableModel
{
    Q_OBJECT
public:
    TableModelAdapter(ItemViewModel* cells);

    int rowCount(const QModelIndex& parent = QModelIndex()) const override;
    int columnCount(const QModelIndex& parent = QModelIndex()) const override;
    QVariant data(const QModelIndex& index, int role) const override;

    // COLUMN_COUNT: a reset (every cell moves).
    void setColumnCount(int count);

private:
    // The rows the cells make in count columns (rounded up); 0 without columns.
    int rowsFor(int columns) const;
    // After an edit of the cells: inserts or removes rows at the end.
    void updateRows();

    ItemViewModel* _cells;
    int _columns = 0;
    int _rows = 0;
};

// The model of a header view: the number of sections and their titles (headerData).
class HeaderModel : public QAbstractTableModel
{
    Q_OBJECT
public:
    HeaderModel(bool horizontal, QObject* parent);

    int rowCount(const QModelIndex& parent = QModelIndex()) const override;
    int columnCount(const QModelIndex& parent = QModelIndex()) const override;
    QVariant data(const QModelIndex& index, int role) const override;
    QVariant headerData(int section, Qt::Orientation orientation, int role = Qt::DisplayRole) const override;

    void setCount(int count);
    void setTitles(const QStringList& titles);

private:
    bool _horizontal;
    int _count = 0;
    QStringList _titles;
};

// Makes the table model of a TABLE_VIEW element and sets it as the model of its QML (called by itemViewModel on first use).
void tableModelFor(const ElementEntry& n, ItemViewModel* cells);

TypeDef tableViewType();
TypeDef horizontalHeaderViewType();
TypeDef verticalHeaderViewType();

} // namespace vlqt
