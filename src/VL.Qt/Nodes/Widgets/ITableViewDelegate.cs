using VL.Core;
using VL.Core.Import;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// One cell of a TableView, patched inside the region: gets the item of the row, the row, the column and the state and returns
    /// the element of the cell and the item as its widgets changed it.
    /// </summary>
    [Smell(SymbolSmell.Advanced)]
    public interface ITableViewDelegate<T>
    {
        /// <summary>Returns the element of the cell that shows <paramref name="item"/> in <paramref name="column"/>.</summary>
        /// <param name="item">The item of the row the cell is in.</param>
        /// <param name="index">Index of the row, an index into Items.</param>
        /// <param name="column">Index of the column.</param>
        /// <param name="isCurrent">True if the cell is the current one: its row is current (Current Index) and its column is the
        /// Current Column, or no column is current.</param>
        /// <param name="isSelected">True if the row of the cell is in the Selection.</param>
        /// <param name="changedItem">The item as the cell changed it (a CheckDelegate in it ticked a field): when it changes, the
        /// table writes it at its row into Items Channel. Unconnected: nothing is written.</param>
        /// <param name="remove">A true after a false in any cell of a row removes the row: the table takes it out of Items Channel and
        /// reports its index in On Removed. Unpatched: false.</param>
        IElement? Update(T item, int index, int column, bool isCurrent, bool isSelected, [Pin(Name = "Item")] out T changedItem, [Pin(Name = "Remove")] out bool remove);
    }
}
