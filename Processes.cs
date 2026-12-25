using System.Runtime.InteropServices;

namespace NotchHUD;

/// <summary>
/// Every running process with its CPU time, memory and disk traffic, from one
/// call to Windows. The Process class opens each process separately to read the
/// same numbers, which costs many times more and fails for protected ones.
/// </summary>
static class Processes
{
    /// <param name="Name">Program name without ".exe", as Process.ProcessName gives it.</param>
    /// <param name="IoBytes">Bytes read and written since the process started.</param>
    public readonly record struct Entry(int Pid, string Name, TimeSpan Cpu, long WorkingSet, ulong IoBytes);

    const int SystemProcessInformation = 5, StatusInfoLengthMismatch = unchecked((int)0xC0000004);
    static readonly object Gate = new();
    static int _size = 512 * 1024;
    static Dictionary<int, (long created, string name)> _names = new();

    /// <summary>All processes except Idle. Empty if Windows refuses the query.</summary>
    public static List<Entry> All()
    {
        lock (Gate)
        {
            var list = new List<Entry>(400);
            IntPtr mem = IntPtr.Zero;
            try
            {
                int status;
                for (int attempt = 0; ; attempt++)
                {
                    mem = Marshal.AllocHGlobal(_size);
                    status = NtQuerySystemInformation(SystemProcessInformation, mem, _size, out int needed);
                    if (status != StatusInfoLengthMismatch || attempt >= 5) break;
                    Marshal.FreeHGlobal(mem);
                    mem = IntPtr.Zero;
                    _size = Math.Max(needed, _size) + 128 * 1024; // new processes may start before the next try
                }
                if (status != 0) return list;

                // SYSTEM_PROCESS_INFORMATION, 64-bit layout.
                var names = new Dictionary<int, (long, string)>(_names.Count + 16);
                for (IntPtr p = mem; ;)
                {
                    int pid = (int)Marshal.ReadInt64(p, 80);
                    if (pid != 0)
                    {
                        long created = Marshal.ReadInt64(p, 32);
                        string name = _names.TryGetValue(pid, out var known) && known.created == created ? known.name : ReadName(p);
                        names[pid] = (created, name);
                        list.Add(new Entry(pid, name,
                            TimeSpan.FromTicks(Marshal.ReadInt64(p, 40) + Marshal.ReadInt64(p, 48)),
                            Marshal.ReadInt64(p, 144),
                            (ulong)(Marshal.ReadInt64(p, 232) + Marshal.ReadInt64(p, 240))));
                    }
                    int next = Marshal.ReadInt32(p);
                    if (next == 0) break;
                    p += next;
                }
                _names = names;
                return list;
            }
            finally { Marshal.FreeHGlobal(mem); }
        }
    }

    static string ReadName(IntPtr p)
    {
        int bytes = (ushort)Marshal.ReadInt16(p, 56);
        IntPtr text = Marshal.ReadIntPtr(p, 64);
        string name = bytes > 0 && text != IntPtr.Zero ? Marshal.PtrToStringUni(text, bytes / 2) : "";
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int cls, IntPtr buffer, int size, out int needed);
}
