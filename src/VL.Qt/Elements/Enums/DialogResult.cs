using VL.Qt.Wire;

namespace VL.Qt.Elements
{
    /// <summary>How a dialog was closed.</summary>
    public enum DialogResult
    {
        /// <summary>Not closed since it was opened.</summary>
        None = (int)Protocol.DialogResult.None,
        /// <summary>Closed by Ok, Save, Yes, Retry or Ignore.</summary>
        Accepted = (int)Protocol.DialogResult.Accepted,
        /// <summary>Closed by Cancel, Close, No, Abort, Escape or a click outside.</summary>
        Rejected = (int)Protocol.DialogResult.Rejected,
    }
}
