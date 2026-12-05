using VL.Core;
using VL.Core.Import;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// One row of a ListView or one cell of a GridView, patched inside the region: gets the item, its index and its state and
    /// returns the element of the row or cell and the item as its widgets changed it.
    /// </summary>
    [Smell(SymbolSmell.Advanced)]
    public interface IItemViewDelegate<T>
    {
        /// <summary>Returns the element of the row or cell that shows <paramref name="item"/>.</summary>
        /// <param name="item">The item of the row.</param>
        /// <param name="index">Index of the item in Items.</param>
        /// <param name="isCurrent">True if the row or cell is the current one (Current Index).</param>
        /// <param name="isSelected">True if the row or cell is in the Selection.</param>
        /// <param name="changedItem">The item as the row or cell changed it (a CheckDelegate in it ticked a field): when it changes,
        /// the view writes it at its index into Items Channel. Unconnected: nothing is written.</param>
        /// <param name="remove">A true after a false removes the row: the view takes it out of Items Channel and reports its index in On
        /// Removed (a SwipeDelegate's Right Bang goes here). Unpatched: false.</param>
        IElement? Update(T item, int index, bool isCurrent, bool isSelected, [Pin(Name = "Item")] out T changedItem, [Pin(Name = "Remove")] out bool remove);
    }
}
