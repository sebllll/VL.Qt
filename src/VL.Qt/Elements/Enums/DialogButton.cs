using System;

namespace VL.Qt.Elements
{
    /// <summary>
    /// Standard buttons of a dialog. Ok, Save, Yes, Retry and Ignore close it as accepted; Cancel, Close, No and Abort close it as
    /// rejected; Apply, Reset, Discard and Help leave it open. The values are Qt's standard buttons.
    /// </summary>
    [Flags]
    public enum DialogButton
    {
        None = 0,
        Ok = 0x00000400,
        Save = 0x00000800,
        Yes = 0x00004000,
        No = 0x00010000,
        Abort = 0x00040000,
        Retry = 0x00080000,
        Ignore = 0x00100000,
        Close = 0x00200000,
        Cancel = 0x00400000,
        Discard = 0x00800000,
        Help = 0x01000000,
        Apply = 0x02000000,
        Reset = 0x04000000,
    }
}
