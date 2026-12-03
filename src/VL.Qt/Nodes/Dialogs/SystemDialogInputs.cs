using Stride.Core.Mathematics;
using VL.Lib.Mathematics;

namespace VL.Qt.Nodes
{
    /// <summary>Common inputs of the system dialogs: their item has no size and no transform; it only ties the dialog to its window.</summary>
    internal static class SystemDialogInputs
    {
        public static readonly CommonInputs Common = new CommonInputs(Vector2.Zero, Matrix.Identity, RectangleAnchor.TopLeft, 1f, false, false, null, null);
    }
}
