using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace FreedomISO.Windows;

/// <summary>Sigue un proceso y todos los que nacen de él, aunque el original ya se haya cerrado.</summary>
sealed class ProcessTree
{
    readonly HashSet<int> _existedBefore = new();
    readonly HashSet<int> _family = new();

    public ProcessTree()
    {
        foreach (var (id, _) in Snapshot()) _existedBefore.Add(id);
    }

    public void Follow(int processId) => _family.Add(processId);

    public bool AnyAlive()
    {
        var alive = Snapshot();
        var ids = new HashSet<int>(alive.ConvertAll(p => p.Id));
        // Un intermediario puede nacer y morir entre dos miradas. Su hijo queda huérfano: es nuevo
        // y su padre ni vive ni existía antes, así que también lo contamos como de la familia.
        foreach (var (id, parent) in alive)
            if (parent != 0 && !_existedBefore.Contains(id) && !_existedBefore.Contains(parent) && !ids.Contains(parent)) _family.Add(id);
        bool grew;
        do
        {
            grew = false;
            foreach (var (id, parent) in alive)
                if (_family.Contains(parent) && !_existedBefore.Contains(id) && _family.Add(id)) grew = true;
        } while (grew);
        return alive.Exists(p => _family.Contains(p.Id));
    }

    static List<(int Id, int Parent)> Snapshot()
    {
        var result = new List<(int, int)>();
        var handle = CreateToolhelp32Snapshot(2, 0);
        if (handle == new IntPtr(-1)) return result;
        try
        {
            var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() };
            for (var more = Process32FirstW(handle, ref entry); more; more = Process32NextW(handle, ref entry))
                result.Add(((int)entry.ProcessId, (int)entry.ParentProcessId));
        }
        finally { CloseHandle(handle); }
        return result;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct ProcessEntry
    {
        public uint Size, Usage, ProcessId;
        public IntPtr DefaultHeapId;
        public uint ModuleId, Threads, ParentProcessId;
        public int BasePriority;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string ExeFile;
    }

    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr snapshot, ref ProcessEntry entry);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr snapshot, ref ProcessEntry entry);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
}
