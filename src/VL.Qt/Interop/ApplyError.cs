using System;
using System.Runtime.InteropServices;

namespace VL.Qt.Interop
{
    /// <summary>
    /// Details of the last apply of a scene (vlqt.h), read by <see cref="Native.GetApplyError"/>. Rc 0 = the apply succeeded.
    /// <paramref name="Reason"/> is a managed copy of the native text, which is valid only until the next apply of the scene;
    /// it is empty on success.
    /// </summary>
    internal readonly record struct ApplyError(int Rc, int Command, uint Id, ushort Op, ushort Prop, string Reason)
    {
        /// <summary>
        /// Copies a raw error of vlqt.h; the native text may be freed afterwards. Here and not in <see cref="Native"/>, whose
        /// static constructor loads vlqt.dll, so the copy works (and is tested) without the library.
        /// </summary>
        internal static ApplyError From(in Native.vlqt_apply_error raw)
        {
            // An empty or missing text (success) needs no string.
            var reason = raw.reason == IntPtr.Zero || Marshal.ReadByte(raw.reason) == 0 ? "" : Marshal.PtrToStringUTF8(raw.reason) ?? "";
            return new ApplyError(raw.rc, raw.command, raw.id, raw.op, raw.prop, reason);
        }
    }
}
