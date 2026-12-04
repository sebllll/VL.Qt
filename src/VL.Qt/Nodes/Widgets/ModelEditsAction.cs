using System;
using VL.Qt.Wire;

namespace VL.Qt.Nodes
{
    /// <summary>Gets the model edits of a frame (empty if none), see <see cref="ItemViewRegion{T}.Update"/>.</summary>
    internal delegate void ModelEditsAction(ReadOnlySpan<ModelEdit> edits);
}
