using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Bench;

/// <summary>What macOS counts for this process: CPU time, instructions, energy, memory, and time on the GPU.</summary>
internal static unsafe partial class MacCounters
{
    public readonly record struct Sample(double CpuMs, double Instructions, double Cycles, double EnergyMj, double FootprintMb, double PeakMb);

    /// <summary>The totals of the process, ended threads included (rusage_info_v6, sys/resource.h).</summary>
    public static Sample Read()
    {
        // 16 bytes of UUID, then 64-bit fields; the buffer is larger than any version of the structure.
        ulong* buffer = stackalloc ulong[128];
        if (proc_pid_rusage(Environment.ProcessId, 6, buffer) != 0)
        {
            throw new InvalidOperationException("proc_pid_rusage failed: " + Marshal.GetLastPInvokeError());
        }

        ulong* field = buffer + 2;
        return new Sample((field[0] + field[1]) * TickMs, field[29], field[30], field[40] / 1e6, field[7] / 1048576.0, field[28] / 1048576.0);
    }

    /// <summary>Instructions and cycles of the calling thread so far.</summary>
    public static (double Instructions, double Cycles) ReadCurrentThread()
    {
        ulong* counts = stackalloc ulong[2];
        return thread_selfcounts(1, counts, 16) == 0 ? (counts[0], counts[1]) : throw new InvalidOperationException("thread_selfcounts failed");
    }

    public static int CurrentThreadId()
    {
        ulong id;
        _ = pthread_threadid_np(0, &id);
        return (int)id;
    }

    /// <summary>CPU time by thread, for the threads that are alive.</summary>
    public static Dictionary<int, (string Name, double Ms)> ReadThreads()
    {
        var threads = new Dictionary<int, (string, double)>();
        uint self = mach_task_self();
        uint* list;
        uint count;
        if (task_threads(self, &list, &count) != 0)
        {
            throw new InvalidOperationException("task_threads failed");
        }

        byte* info = stackalloc byte[112];
        ulong* identifier = stackalloc ulong[3];
        for (uint i = 0; i < count; i++)
        {
            uint infoCount = 28, identifierCount = 6;
            if (thread_info(list[i], 5, info, &infoCount) == 0 && thread_info(list[i], 4, identifier, &identifierCount) == 0)
            {
                string name = Marshal.PtrToStringUTF8((nint)(info + 48)) ?? "";
                threads[(int)identifier[0]] = (name.Length == 0 ? "(unnamed)" : name, (((ulong*)info)[0] + ((ulong*)info)[1]) / 1e6);
            }

            _ = mach_port_deallocate(self, list[i]);
        }

        _ = vm_deallocate(self, (nuint)list, count * sizeof(uint));
        return threads;
    }

    /// <summary>Time the GPU has spent on this process's command buffers, in ms, as the driver accounts it.</summary>
    public static double GpuMs()
    {
        using Process ioreg = Process.Start(new ProcessStartInfo("/usr/sbin/ioreg", "-r -c AGXDeviceUserClient -w 0") { RedirectStandardOutput = true })!;
        string text = ioreg.StandardOutput.ReadToEnd();
        ioreg.WaitForExit();
        double ns = 0;
        foreach (string client in text.Split("+-o "))
        {
            if (client.Contains($"\"pid {Environment.ProcessId}, ", StringComparison.Ordinal))
            {
                foreach (Match match in GpuTime().Matches(client))
                {
                    ns += double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                }
            }
        }

        return ns / 1e6;
    }

    private static readonly double TickMs = ReadTickMs();

    private static double ReadTickMs()
    {
        uint* timebase = stackalloc uint[2];
        _ = mach_timebase_info(timebase);
        return (double)timebase[0] / timebase[1] / 1e6;
    }

    [GeneratedRegex("\"accumulatedGPUTime\"=(\\d+)")]
    private static partial Regex GpuTime();

    private const string Library = "/usr/lib/libSystem.dylib";
    [DllImport(Library, SetLastError = true)] private static extern int proc_pid_rusage(int pid, int flavor, void* buffer);
    [DllImport(Library)] private static extern int thread_selfcounts(int type, void* buffer, nuint size);
    [DllImport(Library)] private static extern int pthread_threadid_np(nint thread, ulong* id);
    [DllImport(Library)] private static extern int mach_timebase_info(uint* info);
    [DllImport(Library)] private static extern uint mach_task_self();
    [DllImport(Library)] private static extern int task_threads(uint task, uint** list, uint* count);
    [DllImport(Library)] private static extern int thread_info(uint thread, int flavor, void* info, uint* count);
    [DllImport(Library)] private static extern int mach_port_deallocate(uint task, uint name);
    [DllImport(Library)] private static extern int vm_deallocate(uint task, nuint address, nuint size);
}
