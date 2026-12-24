using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace Bench;

/// <summary>
/// CPU time of this process on Windows. The usual thread times advance in steps of 15.6 ms there, which is longer than most
/// changes take, so this reads the cycle counts of the threads and divides them by the rate of that counter.
/// </summary>
internal static unsafe class WindowsCounters
{
    private const uint ThreadQueryInformation = 0x0040;
    private const int StartAddressClass = 9;

    private static nint s_timer;
    private static double s_cyclesPerMs;

    /// <summary>
    /// Cycles the counter advances in 1 ms. Measured on a busy thread: losing the processor can only make a sample too
    /// small, so the largest one is right.
    /// </summary>
    public static double CyclesPerMs => s_cyclesPerMs > 0 ? s_cyclesPerMs : s_cyclesPerMs = Calibrate();

    [DllImport("kernel32")]
    public static extern int GetCurrentThreadId();

    /// <summary>Every live thread, named by its description, or by the module that started it.</summary>
    public static Dictionary<int, (string Name, double Ms)> ReadThreads()
    {
        var threads = new Dictionary<int, (string, double)>();
        using Process process = Process.GetCurrentProcess();
        foreach (ProcessThread thread in process.Threads)
        {
            nint handle = OpenThread(ThreadQueryInformation, false, thread.Id);
            if (handle == 0)
            {
                continue; // The thread ended while the list was read.
            }

            try
            {
                if (QueryThreadCycleTime(handle, out ulong cycles))
                {
                    threads[thread.Id] = (Name(handle), cycles / CyclesPerMs);
                }
            }
            finally
            {
                CloseHandle(handle);
            }
        }

        return threads;
    }

    /// <summary>CPU time of the process, threads that have ended included, without the calling thread, which only measures.</summary>
    public static double OtherThreadsMs()
    {
        double rate = CyclesPerMs;
        return QueryProcessCycleTime(GetCurrentProcess(), out ulong process) && QueryThreadCycleTime(GetCurrentThread(), out ulong own)
            ? (process - own) / rate
            : throw new Win32Exception();
    }

    /// <summary>Memory that only this process uses and that is in RAM now, and the largest working set so far, in MB.</summary>
    public static (double PrivateMb, double PeakMb) Memory()
    {
        var counters = new MemoryCounters { Size = (uint)sizeof(MemoryCounters) };
        if (!K32GetProcessMemoryInfo(GetCurrentProcess(), ref counters, counters.Size))
        {
            throw new Win32Exception();
        }

        return (counters.PrivateWorkingSetSize / 1048576.0, counters.PeakWorkingSetSize / 1048576.0);
    }

    /// <summary>The loaded libraries that draw, which show whether the software Direct3D driver (d3d10warp.dll) is in use.</summary>
    public static string DrawingModules()
    {
        string[] known = ["wpfgfx_cor3", "d3d9", "d3d11", "d3d12", "D3D12Core", "d3d10warp", "dxgi", "vulkan-1", "opengl32", "wgpu_native", "progpu_native", "progpu_native_dawn"];
        using Process process = Process.GetCurrentProcess();
        return string.Join(" ", process.Modules.Cast<ProcessModule>()
            .Select(module => Path.GetFileNameWithoutExtension(module.ModuleName))
            .Where(name => known.Contains(name, StringComparer.OrdinalIgnoreCase))
            .Order(StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>Sleeps a fraction of a millisecond, which Thread.Sleep cannot. Only one thread may use it.</summary>
    public static void SleepMicroseconds(int microseconds)
    {
        if (s_timer == 0)
        {
            const uint highResolution = 2, allAccess = 0x1F0003;
            s_timer = CreateWaitableTimerExW(0, 0, highResolution, allAccess);
            if (s_timer == 0)
            {
                throw new Win32Exception();
            }
        }

        long due = -10L * microseconds;
        if (!SetWaitableTimer(s_timer, in due, 0, 0, 0, false) || WaitForSingleObject(s_timer, 1000) != 0)
        {
            throw new Win32Exception();
        }
    }

    private static double Calibrate()
    {
        double best = 0;
        for (int i = 0; i < 20; i++)
        {
            long start = Stopwatch.GetTimestamp();
            QueryThreadCycleTime(GetCurrentThread(), out ulong before);
            while (Stopwatch.GetElapsedTime(start).TotalMilliseconds < 5)
            {
            }

            QueryThreadCycleTime(GetCurrentThread(), out ulong after);
            best = Math.Max(best, (after - before) / Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        return best > 0 ? best : throw new InvalidOperationException("The cycle counter does not advance.");
    }

    private static string Name(nint thread)
    {
        if (GetThreadDescription(thread, out nint text) >= 0 && text != 0)
        {
            string name = Marshal.PtrToStringUni(text) ?? "";
            LocalFree(text);
            if (name.Length > 0)
            {
                return name;
            }
        }

        const uint fromAddress = 4, unchangedCount = 2;
        nint start = 0;
        char* path = stackalloc char[512];
        if (NtQueryInformationThread(thread, StartAddressClass, &start, sizeof(nint), 0) == 0 && start != 0
            && GetModuleHandleExW(fromAddress | unchangedCount, start, out nint module))
        {
            uint length = GetModuleFileNameW(module, path, 512);
            return "[" + Path.GetFileName(new string(path, 0, (int)length)) + "]";
        }

        return "(unnamed)";
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryCounters
    {
        public uint Size;
        public uint PageFaultCount;
        public nuint PeakWorkingSetSize;
        public nuint WorkingSetSize;
        public nuint QuotaPeakPagedPoolUsage;
        public nuint QuotaPagedPoolUsage;
        public nuint QuotaPeakNonPagedPoolUsage;
        public nuint QuotaNonPagedPoolUsage;
        public nuint PagefileUsage;
        public nuint PeakPagefileUsage;
        public nuint PrivateUsage;
        public nuint PrivateWorkingSetSize;
        public ulong SharedCommitUsage;
    }

    [DllImport("kernel32")]
    private static extern nint GetCurrentProcess();

    [DllImport("kernel32")]
    private static extern nint GetCurrentThread();

    [DllImport("kernel32", SetLastError = true)]
    private static extern nint OpenThread(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int id);

    [DllImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint handle);

    [DllImport("kernel32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryThreadCycleTime(nint thread, out ulong cycles);

    [DllImport("kernel32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryProcessCycleTime(nint process, out ulong cycles);

    [DllImport("kernel32")]
    private static extern int GetThreadDescription(nint thread, out nint text);

    [DllImport("kernel32")]
    private static extern nint LocalFree(nint memory);

    [DllImport("ntdll")]
    private static extern int NtQueryInformationThread(nint thread, int kind, void* value, int size, nint returned);

    [DllImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetModuleHandleExW(uint flags, nint address, out nint module);

    [DllImport("kernel32")]
    private static extern uint GetModuleFileNameW(nint module, char* path, uint size);

    [DllImport("kernel32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool K32GetProcessMemoryInfo(nint process, ref MemoryCounters counters, uint size);

    [DllImport("kernel32", SetLastError = true)]
    private static extern nint CreateWaitableTimerExW(nint attributes, nint name, uint flags, uint access);

    [DllImport("kernel32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWaitableTimer(nint timer, in long due, int period, nint routine, nint argument, [MarshalAs(UnmanagedType.Bool)] bool resume);

    [DllImport("kernel32", SetLastError = true)]
    private static extern uint WaitForSingleObject(nint handle, uint milliseconds);
}
