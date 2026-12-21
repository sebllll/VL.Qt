using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

/// <summary>
/// The open handles of this process by object type ("Event", "Thread", "IoCompletion", "WaitCompletionPacket", ...), for
/// leak checks that need to tell per-round state from the thread pools of the process. Windows only; elsewhere empty.
/// </summary>
internal static unsafe class HandleCensus
{
    private static readonly Dictionary<int, string> s_typeNames = new();

    /// <summary>Returns the handle count per object type name (empty outside Windows or if the query fails).</summary>
    public static Dictionary<string, int> Take()
    {
        var census = new Dictionary<string, int>(StringComparer.Ordinal);
        if (!OperatingSystem.IsWindows())
            return census;
        int size = 1 << 16;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                int status = NtQueryInformationProcess(new IntPtr(-1), processHandleInformation, buffer, size, out int needed);
                if (status == statusInfoLengthMismatch)
                {
                    size = Math.Max(size * 2, needed + 4096);
                    continue;
                }
                if (status != 0)
                    return census;
                long count = *(long*)buffer;
                var entry = (byte*)buffer + 16;
                for (long i = 0; i < count; i++, entry += 40)
                {
                    var handle = *(IntPtr*)entry;
                    int typeIndex = *(int*)(entry + 28);
                    var name = TypeName(typeIndex, handle);
                    census[name] = census.GetValueOrDefault(name) + 1;
                }
                return census;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        return census;
    }

    /// <summary>Returns the types whose count changed from a to b, e.g. "Event +12, Thread +3" ("none" if none).</summary>
    public static string Diff(Dictionary<string, int> a, Dictionary<string, int> b)
    {
        var changes = a.Keys.Union(b.Keys).OrderBy(k => k, StringComparer.Ordinal)
            .Select(k => (k, d: b.GetValueOrDefault(k) - a.GetValueOrDefault(k)))
            .Where(x => x.d != 0)
            .Select(x => $"{x.k} {x.d:+0;-0}");
        var text = string.Join(", ", changes);
        return text.Length > 0 ? text : "none";
    }

    // The type name of a type index, asked once of the first handle of that type.
    private static string TypeName(int typeIndex, IntPtr handle)
    {
        if (s_typeNames.TryGetValue(typeIndex, out var known))
            return known;
        var name = $"type {typeIndex}";
        const int length = 1024;
        var buffer = stackalloc byte[length];
        if (NtQueryObject(handle, objectTypeInformation, buffer, length, out _) == 0)
        {
            // OBJECT_TYPE_INFORMATION starts with the UNICODE_STRING of the name.
            int bytes = *(ushort*)buffer;
            var chars = *(char**)(buffer + IntPtr.Size);
            if (chars != null)
                name = new string(chars, 0, bytes / 2);
        }
        s_typeNames[typeIndex] = name;
        return name;
    }

    private const int processHandleInformation = 51;
    private const int objectTypeInformation = 2;
    private const int statusInfoLengthMismatch = unchecked((int)0xC0000004);

    [DllImport("ntdll")] private static extern int NtQueryInformationProcess(IntPtr process, int infoClass, IntPtr info, int length, out int returned);
    [DllImport("ntdll")] private static extern int NtQueryObject(IntPtr handle, int infoClass, byte* info, int length, out int returned);
}
