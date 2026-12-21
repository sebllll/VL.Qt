using VL.Core;
using VL.Core.Import;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// One cell of a TableView, patched inside the region: gets the item of the cell, its index, row and column and its state and
    /// returns the element of the cell and the item as its widgets changed it.
    /// </summary>
    [Smell(SymbolSmell.Advanced)]
    public interface ITableViewDelegate<T>
    {
        /// <summary>Returns the element of the cell that shows <paramref name="item"/>.</summary>
        /// <param name="item">The item of the cell.</param>
        /// <param name="index">Index of the cell, an index into Items.</param>
        /// <param name="row">Row of the cell: Index / Column Count.</param>
        /// <param name="column">Column of the cell: Index % Column Count.</param>
        /// <param name="isCurrent">True if the cell is the current one (Current Index).</param>
        /// <param name="isSelected">True if the cell is in the Selection.</param>
        /// <param name="changedItem">The item as the cell changed it (a CheckDelegate in it ticked a field): when it changes, the
        /// table writes it at its index into Items Channel. Unconnected: nothing is written.</param>
        /// <param name="remove">A true after a false removes the whole row of the cell: the table takes its items out of Items
        /// Channel and reports their indices in On Removed. Unpatched: false.</param>
        IElement? Update(T item, int index, int row, int column, bool isCurrent, bool isSelected, [Pin(Name = "Item")] out T changedItem, [Pin(Name = "Remove")] out bool remove);
    }
}
