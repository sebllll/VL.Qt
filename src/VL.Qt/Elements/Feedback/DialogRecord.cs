using VL.Qt.Wire;

namespace VL.Qt.Elements
{
    /// <summary>
    /// One record of a Dialog (<see cref="Protocol.EventId.Dialog"/>): the button clicked (<see cref="DialogButton.None"/> for
    /// Escape or a press outside) and how the dialog closed (<see cref="DialogResult.None"/>: it stays open).
    /// </summary>
    internal readonly record struct DialogRecord(DialogButton Button, DialogResult Result);
}