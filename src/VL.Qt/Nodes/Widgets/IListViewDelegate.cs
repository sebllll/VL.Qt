using VL.Core;
using VL.Core.Import;
using VL.Qt.Elements;

namespace VL.Qt.Nodes
{
    /// <summary>
    /// One row of a ListView, patched inside the region: gets the item and its index and returns the element of the row.
    /// </summary>
    [Smell(SymbolSmell.Advanced)]
    public interface IListViewDelegate<T>
    {
        /// <summary>Returns the element of the row that shows <paramref name="item"/>.</summary>
        /// <param name="item">The item of the row.</param>
        /// <param name="index">Index of the item in Items.</param>
        IElement? Update(T item, int index);
    }
}
