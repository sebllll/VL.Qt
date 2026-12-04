using VL.Core;
using VL.Core.Import;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// One row of a TreeView, patched inside the region: gets the item, its index, its state and its place in the tree and returns the
    /// content of the row (right of the indentation and the indicator) and the item as its widgets changed it.
    /// </summary>
    [Smell(SymbolSmell.Advanced)]
    public interface ITreeViewDelegate<T>
    {
        /// <summary>Returns the element of the row that shows <paramref name="item"/>.</summary>
        /// <param name="item">The item of the row.</param>
        /// <param name="index">Index of the item in Items.</param>
        /// <param name="isCurrent">True if the row is the current one (Current Index).</param>
        /// <param name="isSelected">True if the row is in the Selection.</param>
        /// <param name="depth">Level of the row in the tree, 0 = top level.</param>
        /// <param name="isExpanded">True if the row shows its children (Expanded).</param>
        /// <param name="hasChildren">True if the row has children: the next item is deeper.</param>
        /// <param name="changedItem">The item as the row changed it (a CheckDelegate in it ticked a field): when it changes, the view
        /// writes it at its index into Items Channel. Unconnected: nothing is written.</param>
        /// <param name="remove">A true after a false removes the row and the rows below it in the tree: the view takes them out of Items
        /// Channel (and Depth Channel) and reports their indices in On Removed. Unpatched: false.</param>
        IElement? Update(T item, int index, bool isCurrent, bool isSelected, int depth, bool isExpanded, bool hasChildren,
            [Pin(Name = "Item")] out T changedItem, [Pin(Name = "Remove")] out bool remove);
    }
}
