#pragma once
// Item views (docs/design/item-views.md): ListView and GridView with reused delegates. The row model holds only the number of rows (no
// data, no roles): the patch builds the content of each delegate slot. QtNative makes the delegates (Qt decides how many and
// which row each shows), numbers them as slots and reports slot -> row to C# (EVENT_VIEW_SLOT); the children of the view
// element are the slot contents, child i in slot i (TypeDef::attachChild). The current row and the selection live in a
// QItemSelectionModel on the row model: SET_MODEL edits move them with their rows, taps and keys change them (EVENT_VALUE,
// EVENT_VIEW_SELECTION), VALUE and SELECTION set them without an echo. TreeView (elements/type_tree_view.h) is a subclass: its
// rows are items of a tree, and the virtual functions below map them to Qt's indexes and to the rows the view shows.
#include <QtCore/QAbstractListModel>
#include <QtCore/QItemSelectionModel>
#include <QtCore/QPointer>
#include <QtCore/QtTypes>
#include <QtQuick/QQuickItem>

#include "elements/element_types.h"

#include <memory>
#include <string>
#include <vector>

namespace vlqt {

struct ElementEntry;
struct TransformState;
struct TypeDef;

// The row model of one ListView or GridView and its delegate slots. A QObject child of the view's item (dies with it); the view's QML
// reaches it as `vlqtSlots` and calls the invokables from its delegate.
class ItemViewModel : public QAbstractListModel
{
    Q_OBJECT
public:
    // grid: a GridView (cells of the cell size, arrow keys in two directions) instead of a ListView.
    ItemViewModel(QQuickItem* view, std::shared_ptr<TransformState> xf, bool grid);

    int rowCount(const QModelIndex& parent = QModelIndex()) const override;
    QVariant data(const QModelIndex& index, int role) const override;

    // SET_MODEL: beginEdits with the depths of the command (count x i32, unaligned; TreeView only, none = count 0), then one
    // applyEdit per edit (protocol.h vlqt_model_edit; false + err if it does not fit the rows, nothing changes then), then endEdits,
    // also after a failed edit. false + err from beginEdits: the command is refused.
    virtual bool beginEdits(const unsigned char* depths, quint32 count, std::string& err);
    virtual bool applyEdit(quint32 kind, qint32 a, qint32 b, qint32 c, std::string& err);
    virtual void endEdits() {}
    // SLOT_ROWS: per slot the row its content was built for (count x i32, unaligned).
    void setBuiltRows(const unsigned char* ints, quint32 count);
    // TableView (type_table_view.cpp): the rows of this model are the cells, which fill rows of COLUMN_COUNT cells (row-major);
    // a row index here is a cell index. The arrow keys move in two directions, and a tap selects the cells of
    // SELECTION_BEHAVIOR (vlqt_selection_behavior flags).
    void setTable(bool table) { _table = table; }
    void setColumnCount(int count);
    void setSelectionBehavior(int flags);
    // ROW_HEIGHT in logical pixels; 0 = each row takes the height of its content (updateHeights).
    void setRowHeight(qreal height);
    // SELECTION_MODE (vlqt_selection_mode).
    void setSelectionMode(int mode);
    // SELECTION: the selected rows (count x i32, unaligned); rows outside the model are ignored. No event.
    void setSelection(const unsigned char* ints, quint32 count);
    // VALUE: the current row (-1 = none). No event; the view scrolls to a new current row.
    void setCurrent(int row);

    // Child i of the view element goes into slot i; parked hidden while the slot has no delegate.
    void attach(QQuickItem* content, std::shared_ptr<TransformState> xf, quint32 slot);
    void detach(QQuickItem* content);

    // Row Height 0: sets the height of every slot from the bounds of its content (called by the poll and after SLOT_ROWS).
    void updateHeights();

    // (slot, row) of the slots whose row changed since the last call, latest row only; false if none.
    bool takeRecords(std::vector<qint32>& out);
    // Forgets what was reported (a new feedback sink): the next poll sends every slot again.
    void resetReported();
    // EVENT_VIEW_SELECTION: the selected rows in ascending order if the user changed them since the last call; false if not.
    bool takeSelection(std::vector<qint32>& out);
    // EVENT_VIEW_ACTIVATED: the rows activated since the last call, in order; false if none.
    bool takeActivated(std::vector<qint32>& out);
    // EVENT_VIEW_EXPANDED (TreeView): the expanded rows in ascending order if the user changed them since the last call; false if not.
    virtual bool takeExpanded(std::vector<qint32>&) { return false; }

    // Called by the delegates (qml/elements/ItemViewSlot.qml) and the views (ListViewElement.qml, GridViewElement.qml).
    Q_INVOKABLE int slotCreated(QQuickItem* delegate, int row);
    Q_INVOKABLE void slotRow(int slot, int row);
    Q_INVOKABLE void slotDestroyed(int slot);
    // A tap on a row (modifiers: Qt::KeyboardModifiers of the tap) and a key press while the view has the focus; true = used.
    Q_INVOKABLE void tapped(int row, int modifiers);
    Q_INVOKABLE virtual bool keyPressed(int key, int modifiers);

protected slots:
    // The view scrolled or a delegate moved: the slot contents moved in the scene without an x/y change of their own.
    void viewMoved();

protected:
    // Qt's index of a row and the row of an index (a list: the index of that row; a tree: of that item).
    virtual QModelIndex rowIndex(int row) const { return index(row, 0); }
    virtual int rowOf(const QModelIndex& i) const { return i.row(); }
    // Selects the rows from a to b (EXTENDED, Shift) with flags; a table the cells of SELECTION_BEHAVIOR between them.
    virtual void selectRange(int a, int b, QItemSelectionModel::SelectionFlags flags);
    // Scrolls a row into view.
    virtual void scrollTo(int row);
    // The row an arrow key leads to from row cur (-1 = none: at the edge of a grid); the first (end false) or last row of the view.
    virtual int moveFrom(int cur, int key) const;
    virtual int edgeRow(bool end) const { return end ? _count - 1 : 0; }
    int current() const;
    void selectedRows(std::vector<qint32>& out) const;
    // A user change: the current row (EVENT_VALUE through vlqtUserValue, the view scrolls to it), the selection after a tap or
    // a key (ctrl, shift: the modifiers; key: from a key move, which selects only in SINGLE and EXTENDED), an activation.
    void userCurrent(int row);
    void userSelect(int row, bool ctrl, bool shift, bool key);
    void activate(int row);

    QQuickItem* _view;
    int _count = 0;
    QItemSelectionModel _selection;
    int _anchor = -1;       // EXTENDED: start of a Shift range

private:
    struct Slot {
        QPointer<QQuickItem> delegate;
        QPointer<QQuickItem> content;
        std::shared_ptr<TransformState> contentXf; // geometry state of the content element (its bounds)
        int row = -2;           // -1 pooled, -2 no delegate
        int reported = -3;      // row last sent to C#
        int built = -1;         // row the content was built for (SLOT_ROWS)
    };

    void place(Slot& s);
    void updateHeight(Slot& s);
    QQuickItem* park();
    // What a tap on a row selects (a table: the cells of SELECTION_BEHAVIOR); select it with flags, toggle it as one.
    QItemSelection unitOf(int row) const;
    void select(int row, QItemSelectionModel::SelectionFlags flags);
    void toggle(int row);
    // The cells (sorted and made unique here) as contiguous ranges.
    QItemSelection cellRanges(std::vector<int>& cells) const;

    bool _grid;
    bool _table = false;
    int _columnCount = 0;   // table: cells per row
    int _behavior = VLQT_SELECTION_BEHAVIOR_CELL; // table: vlqt_selection_behavior flags
    std::shared_ptr<TransformState> _xf;
    QPointer<QQuickItem> _park;
    std::vector<Slot> _slots;
    int _mode;              // vlqt_selection_mode
    bool _selectionChanged = false; // by the user since the last takeSelection
    std::vector<qint32> _activated;
    std::vector<qint32> _scratch;   // selection before a user change
    qreal _rowHeight = 40;  // 0 = from the content
    qreal _estimate = 40;   // Row Height 0: height of a slot whose content is not built for its row (the last measured one)
};

// The model of a ListView, GridView or TreeView element, made on first use; nullptr for other types.
ItemViewModel* itemViewModel(const ElementEntry& n, bool make);

TypeDef listViewType();
TypeDef gridViewType();

// For the other views on the same model (type_table_view.cpp): the setter of an item view property shared by all views (SLOT_ROWS, VALUE,
// SELECTION_MODE, SELECTION), and the hooks that place the slot contents.
Setter itemViewSetter(quint16 property);
void configureItemViewType(TypeDef& t);

} // namespace vlqt
