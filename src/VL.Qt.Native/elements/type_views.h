#pragma once
// Item views (docs/design/item-views.md, spike): ListView with reused delegates. The row model holds only the
// number of rows (no data, no roles): the patch builds the content of each delegate slot. QtNative makes the delegates
// (Qt decides how many and which row each shows), numbers them as slots and reports slot -> row to C# (EVENT_VIEW_SLOT);
// the children of the view element are the slot contents, child i in slot i (TypeDef::attachChild).
#include <QtCore/QAbstractListModel>
#include <QtCore/QPointer>
#include <QtCore/QtTypes>
#include <QtQuick/QQuickItem>

#include <string>
#include <vector>

namespace vlqt {

struct ElementEntry;
struct TypeDef;

// The row model of one ListView and its delegate slots. A QObject child of the view's item (dies with it); the view's QML
// reaches it as `vlqtSlots` and calls the invokables from its delegate.
class ListViewModel : public QAbstractListModel
{
    Q_OBJECT
public:
    explicit ListViewModel(QQuickItem* view);

    int rowCount(const QModelIndex& parent = QModelIndex()) const override;
    QVariant data(const QModelIndex& index, int role) const override;

    // MODEL_EDITS: (op, at, count) triples, op 0 reset, 1 insert, 2 remove; false + err on a bad edit (nothing after it applies).
    bool applyEdits(const unsigned char* floats, quint32 count, std::string& err);
    // SLOT_ROWS: per slot the row its content was built for.
    void setBuiltRows(const unsigned char* floats, quint32 count);

    // Child i of the view element goes into slot i; parked hidden while the slot has no delegate.
    void attach(QQuickItem* content, quint32 slot);
    void detach(QQuickItem* content);

    // (slot, row) of the slots whose row changed since the last call, latest row only; false if none.
    bool takeRecords(std::vector<qint32>& out);
    // Forgets what was reported (a new feedback sink): the next poll sends every slot again.
    void resetReported();

    // Called by the delegates (qml/elements/ListViewElement.qml).
    Q_INVOKABLE int slotCreated(QQuickItem* delegate, int row);
    Q_INVOKABLE void slotRow(int slot, int row);
    Q_INVOKABLE void slotDestroyed(int slot);

private:
    struct Slot {
        QPointer<QQuickItem> delegate;
        QPointer<QQuickItem> content;
        int row = -2;           // -1 pooled, -2 no delegate
        int reported = -3;      // row last sent to C#
        int built = -1;         // row the content was built for (SLOT_ROWS)
    };

    void place(Slot& s);
    QQuickItem* park();

    QQuickItem* _view;
    QPointer<QQuickItem> _park;
    std::vector<Slot> _slots;
    int _count = 0;
};

// The model of a ListView element, made on first use; nullptr for other types.
ListViewModel* listViewModel(const ElementEntry& n, bool make);

TypeDef listViewType();

} // namespace vlqt
