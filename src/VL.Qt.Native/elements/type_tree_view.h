#pragma once
// TreeView (docs/design/item-views.md): the ListView path (elements/type_views.h) on a tree. The model is an outline, one depth per
// item in depth-first order (SET_MODEL brings the depths of its rows); TreeViewModel builds the parent/child indexes of a
// QAbstractItemModel from them, and Qt's TreeView flattens the expanded part into the rows it shows. Every row QtNative and C# speak
// of (slots, current, selection, expanded) is an index into the outline, also while it is hidden under a collapsed row.
#include "elements/type_views.h"

#include <vector>

namespace vlqt {

struct TypeDef;

class TreeViewModel : public ItemViewModel
{
    Q_OBJECT
public:
    TreeViewModel(QQuickItem* view, std::shared_ptr<TransformState> xf);

    // The tree: an index's internalId is its item (row of the outline).
    QModelIndex index(int row, int column, const QModelIndex& parent = QModelIndex()) const override;
    QModelIndex parent(const QModelIndex& child) const override;
    using QObject::parent;
    QModelIndex sibling(int row, int column, const QModelIndex& idx) const override;
    int rowCount(const QModelIndex& parent = QModelIndex()) const override;
    int columnCount(const QModelIndex& parent = QModelIndex()) const override;
    bool hasChildren(const QModelIndex& parent = QModelIndex()) const override;
    Qt::ItemFlags flags(const QModelIndex& index) const override;

    // SET_MODEL: the edits change the outline and move current row, selection and expanded rows with their items; endEdits
    // rebuilds the tree in one model reset and gives Qt the state again.
    bool beginEdits(const unsigned char* depths, quint32 count, std::string& err) override;
    bool applyEdit(quint32 kind, qint32 a, qint32 b, qint32 c, std::string& err) override;
    void endEdits() override;
    bool takeExpanded(std::vector<qint32>& out) override;

    // EXPANDED: the expanded items (count x i32, unaligned); items outside the outline are ignored. No event.
    void setExpanded(const unsigned char* ints, quint32 count);

    // The item a row of the view shows (-1 = none); revision only makes a QML binding read it again after a change of the rows.
    Q_INVOKABLE int itemOfRow(int row, int revision) const;
    // Right expands the current row (or goes to its first child), Left collapses it (or goes to its parent); the rest as a list.
    Q_INVOKABLE bool keyPressed(int key, int modifiers) override;

protected:
    QModelIndex rowIndex(int item) const override;
    int rowOf(const QModelIndex& i) const override;
    void selectRange(int a, int b, QItemSelectionModel::SelectionFlags flags) override;
    void scrollTo(int item) override;
    int moveFrom(int cur, int key) const override;
    int edgeRow(bool end) const override;

private slots:
    void qtExpanded(int row, int depth);
    void qtCollapsed(int row, bool recursively);

private:
    // The parent of each item and its row among its siblings; the children of each parent (key = parent + 1, 0 = top level)
    // as runs of _kids from _kidStart.
    void rebuild();
    bool itemHasChildren(int item) const { return item + 1 < _count && _depth[size_t(item) + 1] > _depth[size_t(item)]; }
    // The row of the view that shows an item (-1 = hidden or none), the item of a row.
    int viewRowOf(int item) const;
    int itemAt(int row) const;
    int viewRows() const;
    bool isExpandedInView(int row) const;
    // Gives Qt the expanded items: under the children of parent (-1 = all), every shown item expands or collapses as _expanded says.
    void syncExpanded(int parent);
    bool wantsExpanded(int item) const;
    void userExpand(int item, bool expand);
    void bumpRevision();

    std::vector<qint32> _depth;       // the outline, normalized
    std::vector<qint32> _parentOf;    // -1 = top level
    std::vector<qint32> _rowInParent;
    std::vector<qint32> _kids;
    std::vector<qint32> _kidStart;    // size _count + 2
    std::vector<char> _expanded;      // per item: expanded (also while hidden or without children)
    bool _expandedChanged = false;    // by the user since the last takeExpanded
    bool _syncing = false;            // QtNative expands or collapses: Qt's signals are no user change

    // State of an edit command, by item: moved through its edits, given to Qt again after the reset.
    const unsigned char* _pending = nullptr;
    quint32 _pendingCount = 0;
    quint32 _pendingUsed = 0;
    bool _editing = false;
    int _editCurrent = -1;
    std::vector<qint32> _editSelected;
};

TypeDef treeViewType();

} // namespace vlqt
