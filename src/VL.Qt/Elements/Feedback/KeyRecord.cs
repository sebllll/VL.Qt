using VL.Lib.IO;

namespace VL.Qt.Elements
{
    /// <summary>
    /// One key event of a Key handler: the key with the modifiers held (<see cref="Keys"/> flags), and whether it is a release
    /// and whether the system repeated it.
    /// </summary>
    internal readonly record struct KeyRecord(Keys Key, bool Release, bool AutoRepeat);
}
