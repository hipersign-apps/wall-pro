using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WallPro;

/// <summary>Helper programs started with this server end with it, even if it crashes (a Windows job object that
/// kills its processes when its last handle closes). Elsewhere it does nothing.</summary>
static class Job
{
    static IntPtr _job;
    static readonly object Lock = new();
    public static void Add(Process p)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            lock (Lock)
            {
                if (_job == IntPtr.Zero)
                {
                    _job = CreateJobObject(IntPtr.Zero, null);
                    var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION { BasicLimitInformation = new JOBOBJECT_BASIC_LIMIT_INFORMATION { LimitFlags = 0x2000 } };   // kill on close
                    var len = Marshal.SizeOf(info); var ptr = Marshal.AllocHGlobal(len);
                    Marshal.StructureToPtr(info, ptr, false); SetInformationJobObject(_job, 9, ptr, (uint)len); Marshal.FreeHGlobal(ptr);
                }
            }
            AssignProcessToJobObject(_job, p.Handle);
        }
        catch { }
    }
    [StructLayout(LayoutKind.Sequential)] struct JOBOBJECT_BASIC_LIMIT_INFORMATION { public long PerProcessUserTimeLimit, PerJobUserTimeLimit; public uint LimitFlags; public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize; public uint ActiveProcessLimit; public UIntPtr Affinity; public uint PriorityClass, SchedulingClass; }
    [StructLayout(LayoutKind.Sequential)] struct IO_COUNTERS { public ulong a, b, c, d, e, f; }
    [StructLayout(LayoutKind.Sequential)] struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION { public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation; public IO_COUNTERS IoInfo; public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a, string? name);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int cls, IntPtr info, uint len);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr proc);
}
