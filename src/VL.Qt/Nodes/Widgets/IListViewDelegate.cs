using VL.Core;
using VL.Core.Import;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// One row of a ListView, patched inside the region: gets the item, its index and its state and returns the element of the row
    /// and the item as the row's widgets changed it.
    /// </summary>
    [Smell(SymbolSmell.Advanced)]
    public interface IListViewDelegate<T>
    {
        /// <summary>Returns the element of the row that shows <paramref name="item"/>.</summary>
        /// <param name="item">The item of the row.</param>
        /// <param name="index">Index of the item in Items.</param>
        /// <param name="isCurrent">True if the row is the current row (Current Index).</param>
        /// <param name="isSelected">True if the row is in the Selection.</param>
        /// <param name="changedItem">The item as the row changed it (a CheckDelegate in the row ticked a field): when it changes,
        /// the view writes it at the row's index into Items Channel. Unconnected: nothing is written.</param>
        IElement? Update(T item, int index, bool isCurrent, bool isSelected, [Pin(Name = "Item")] out T changedItem);
    }
}
