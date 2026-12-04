#pragma once
// TableView and its header views (docs/design/item-views.md): the ListView path with columns. The rows are the model of an ItemViewModel
// (elements/type_views.h: SET_MODEL edits, slots, current row, selection); the QML TableView shows them through TableModelAdapter,
// a table model that holds the rows of that model and a number of columns and carries no data. A slot is a cell (row, column);
// the delegate (qml/elements/TableViewElement.qml, the slot of ItemViewSlot.qml) reports its column besides its row.
// HorizontalHeaderView and VerticalHeaderView are separate elements: they find the table by VIEW_LINK (a key the table carries
// too) and follow it through syncView, which Qt takes the scroll position and the column widths or row heights from.
#include <QtCore/QAbstractTableModel>
#include <QtCore/QStringList>

#include "elements/element_types.h"

namespace vlqt {

class ItemViewModel;
struct ElementEntry;

// The table model of a TableView element: the rows of an ItemViewModel and a number of columns, without data.
class TableModelAdapter : public QAbstractTableModel
{
    Q_OBJECT
public:
    TableModelAdapter(ItemViewModel* rows);

    int rowCount(const QModelIndex& parent = QModelIndex()) const override;
    int columnCount(const QModelIndex& parent = QModelIndex()) const override;
    QVariant data(const QModelIndex& index, int role) const override;

    // COLUMN_COUNT: inserts or removes columns at the end.
    void setColumnCount(int count);

private:
    ItemViewModel* _rows;
    int _columns = 0;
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
void tableModelFor(const ElementEntry& n, ItemViewModel* rows);

TypeDef tableViewType();
TypeDef horizontalHeaderViewType();
TypeDef verticalHeaderViewType();

} // namespace vlqt
