using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Search;

// An unnamed Windows job scopes the cap to Search and its child processes.
// Join before creating WebView2 so that its process tree inherits the job.
static class CpuBudget
{
    const int CpuRateControlInformation = 15;
    const uint Enable = 1, HardCap = 4;
    static SafeFileHandle? job;
    public static bool Attached => job != null;

    [StructLayout(LayoutKind.Sequential)]
    struct Rate { public uint Flags, Value; }

    [DllImport("kernel32.dll", SetLastError=true)]
    static extern SafeFileHandle CreateJobObjectW(nint attributes, nint name);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool AssignProcessToJobObject(SafeFileHandle job, nint process);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool SetInformationJobObject(SafeFileHandle job, int kind, ref Rate rate, int size);

    public static void Apply(int percent)
    {
        if (percent == 0 && job == null) return;
        if (percent != 0 && percent is < 10 or > 100) throw new ArgumentOutOfRangeException(nameof(percent));
        var handle = job ?? CreateJobObjectW(0,0);
        try
        {
            var rate = new Rate { Flags = percent == 0 ? 0 : Enable | HardCap, Value = (uint)percent * 100 };
            if (handle.IsInvalid || !SetInformationJobObject(handle,CpuRateControlInformation,ref rate,Marshal.SizeOf<Rate>()))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            if (job == null && !AssignProcessToJobObject(handle,(nint)(-1)))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            job = handle;
        }
        finally { if (job == null) handle.Dispose(); }
    }
}
