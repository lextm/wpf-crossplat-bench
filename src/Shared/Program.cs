using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Bench;

/// <summary>
/// Bench --bench-scenario name --bench-out result.json [--bench-warmup n] [--bench-steps n] [--bench-limit seconds] [--bench-shot file.png]
/// The options carry a prefix because WPF NT applications answer some short ones, such as --shot, themselves.
/// Shows one scenario in one window, changes it, waits for the frame that shows the change, and repeats.
/// </summary>
internal static class Program
{
    private const string DriverThread = "bench-driver";

    [STAThread]
    public static int Main(string[] args)
    {
        string name = Option(args, "--bench-scenario") ?? throw new ArgumentException("--bench-scenario is missing");
        string output = Option(args, "--bench-out") ?? throw new ArgumentException("--bench-out is missing");
        int warmup = int.Parse(Option(args, "--bench-warmup") ?? "250");
        int steps = int.Parse(Option(args, "--bench-steps") ?? "200");
        double limit = double.Parse(Option(args, "--bench-limit") ?? "12");
        string? shot = Option(args, "--bench-shot");

        ThreadCpu.UiThread = OperatingSystem.IsMacOS() ? MacCounters.CurrentThreadId() : Environment.ProcessId;
        Scenario scenario = Scenario.Create(name);
        var application = new Application();
        var window = new Window
        {
            Title = "bench " + name,
            WindowStyle = WindowStyle.None,
            Background = Brushes.White,
            FontFamily = new FontFamily(OperatingSystem.IsMacOS() ? "Arial" : "DejaVu Sans"),
            FontSize = 13,
            Width = 1280,
            Height = 800,
            Content = scenario.Build(),
        };

        int exitCode = 1;
        bool started = false;
        window.ContentRendered += (_, _) =>
        {
            if (started)
            {
                return;
            }

            started = true;
            var driver = new Thread(() =>
            {
                try
                {
                    Dictionary<string, object> result = Drive(name, scenario, window, warmup, steps, limit, shot);
                    File.WriteAllText(output, JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
                    exitCode = 0;
                }
                catch (Exception error)
                {
                    Console.Error.WriteLine(error);
                }

                window.Dispatcher.BeginInvoke(window.Close);
            }) { Name = DriverThread, IsBackground = true };
            driver.Start();
        };
        application.Run(window);
        return exitCode;
    }

    private static Dictionary<string, object> Drive(string name, Scenario scenario, Window window, int warmup, int steps, double limit, string? shot)
    {
        Dispatcher dispatcher = window.Dispatcher;
        var watch = Stopwatch.StartNew();
        while (!dispatcher.Invoke(() => Probe.Attach(window)) || Probe.Frames == 0)
        {
            Thread.Sleep(1);
            if (watch.Elapsed.TotalSeconds > 30)
            {
                throw new TimeoutException("No first frame.");
            }
        }

        double startup = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;
        Thread.Sleep(1000); // The compositor's configure events and the resize they cause.
        (double width, double height) = dispatcher.Invoke(() => (window.ActualWidth, window.ActualHeight));

        bool idle = name == "idle";
        int missed = 0;
        int step = 0;
        if (!idle)
        {
            var warming = Stopwatch.StartNew();
            for (int i = 0; i < warmup && warming.Elapsed.TotalSeconds < limit; i++)
            {
                RunStep(dispatcher, scenario, step++);
            }
        }
        else
        {
            // .NET compiles a method again after 30 calls, in two steps. A resting window calls little, so it reaches them late,
            // and reading the threads would reach them in the measured seconds. Do the reading often enough now, then rest.
            for (int batch = 0; batch < 3; batch++)
            {
                for (int i = 0; i < 40; i++)
                {
                    ThreadCpu.Difference(ThreadCpu.Read(), ThreadCpu.Read());
                    _ = Process.GetCurrentProcess().TotalProcessorTime;
                    if (OperatingSystem.IsMacOS())
                    {
                        MacCounters.Read();
                        MacCounters.ReadCurrentThread();
                    }
                }

                Thread.Sleep(1000);
            }

            Thread.Sleep(30000);
        }

        dispatcher.Invoke(() => { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); });
        Thread.Sleep(200);

        var latencies = new List<double>(steps);
        var ui = new List<double>(steps);
        var scene = new List<double>(steps);
        bool mac = OperatingSystem.IsMacOS();
        double gpu = mac ? MacCounters.GpuMs() : 0;
        long allocated = GC.GetTotalAllocatedBytes();
        TimeSpan processCpu = Process.GetCurrentProcess().TotalProcessorTime;
        var threads = ThreadCpu.Read();
        long frames = Probe.Frames;
        MacCounters.Sample counters = mac ? MacCounters.Read() : default;
        (double Instructions, double Cycles) driver = mac ? MacCounters.ReadCurrentThread() : default;
        watch.Restart();
        if (idle)
        {
            Thread.Sleep(5000);
        }
        else
        {
            for (int i = 0; i < steps && watch.Elapsed.TotalSeconds < limit; i++)
            {
                (double latency, double apply) = RunStep(dispatcher, scenario, step++);
                if (double.IsNaN(latency))
                {
                    missed++;
                }
                else
                {
                    latencies.Add(latency);
                    ui.Add(apply);
                    scene.Add(dispatcher.Invoke(() => Probe.SceneMs(window)));
                }
            }
        }

        double wall = watch.Elapsed.TotalMilliseconds;
        frames = Probe.Frames - frames;
        MacCounters.Sample countersEnd = mac ? MacCounters.Read() : default;
        (double Instructions, double Cycles) driverEnd = mac ? MacCounters.ReadCurrentThread() : default;
        SortedDictionary<string, double> cpu = ThreadCpu.Difference(threads, ThreadCpu.Read());
        double processMs = (Process.GetCurrentProcess().TotalProcessorTime - processCpu).TotalMilliseconds;
        allocated = GC.GetTotalAllocatedBytes() - allocated;
        if (mac)
        {
            // The totals include threads that ended meanwhile, which the list of live threads does not.
            cpu["(ended)"] = Math.Max(0, countersEnd.CpuMs - counters.CpuMs - cpu.Values.Sum());
        }

        cpu.Remove(DriverThread);
        double gpuUsed = mac ? MacCounters.GpuMs() - gpu : 0;
        latencies.Sort();
        ui.Sort();
        scene.Sort();

        if (shot is not null)
        {
            Thread.Sleep(300);
            if (mac)
            {
                // The script takes the picture; it can find the window by the process.
                File.WriteAllText(shot + ".ready", Environment.ProcessId.ToString());
                Thread.Sleep(4000);
            }
            else
            {
                using Process grim = Process.Start("grim", [shot]);
                grim.WaitForExit(20000);
            }
        }

        return new Dictionary<string, object>
        {
            ["stack"] = Probe.Stack,
            ["version"] = Probe.Version,
            ["runtime"] = Environment.Version.ToString(),
            ["scenario"] = name,
            ["width"] = width,
            ["height"] = height,
            ["dpi_scale"] = dispatcher.Invoke(() => VisualTreeHelper.GetDpi(window).DpiScaleX),
            ["steps"] = latencies.Count,
            ["missed"] = missed,
            ["frames"] = frames,
            ["wall_ms"] = wall,
            ["startup_ms"] = startup,
            ["latency_p50_ms"] = Percentile(latencies, 0.5),
            ["latency_p95_ms"] = Percentile(latencies, 0.95),
            ["apply_p50_ms"] = Percentile(ui, 0.5),
            ["scene_p50_ms"] = Percentile(scene, 0.5),
            ["process_cpu_ms"] = processMs,
            ["thread_cpu_ms"] = cpu,
            ["allocated_kb"] = allocated / 1024.0,
            ["gpu_ms"] = gpuUsed,
            ["instructions_m"] = (countersEnd.Instructions - counters.Instructions - driverEnd.Instructions + driver.Instructions) / 1e6,
            ["cycles_m"] = (countersEnd.Cycles - counters.Cycles - driverEnd.Cycles + driver.Cycles) / 1e6,
            ["energy_mj"] = countersEnd.EnergyMj - counters.EnergyMj,
            ["pss_mb"] = mac ? countersEnd.FootprintMb : ThreadCpu.MemoryMb("/proc/self/smaps_rollup", "Pss"),
            ["peak_rss_mb"] = mac ? countersEnd.PeakMb : ThreadCpu.MemoryMb("/proc/self/status", "VmHWM"),
        };
    }

    /// <summary>One change: the time until a frame is presented after it, and the time the change and its layout took.</summary>
    private static (double Latency, double Apply) RunStep(Dispatcher dispatcher, Scenario scenario, int step)
    {
        long before = 0, start = 0, applied = 0;
        dispatcher.Invoke(() =>
        {
            before = Probe.Frames;
            start = Stopwatch.GetTimestamp();
            scenario.Step(step);
            applied = Stopwatch.GetTimestamp();
        });
        while (Probe.Frames <= before)
        {
            _ = usleep(200); // Thread.Sleep rounds this down to 0, which spins.
            if (Stopwatch.GetElapsedTime(start).TotalSeconds > 3)
            {
                return (double.NaN, 0);
            }
        }

        return (Stopwatch.GetElapsedTime(start).TotalMilliseconds, Stopwatch.GetElapsedTime(start, applied).TotalMilliseconds);
    }

    [System.Runtime.InteropServices.DllImport("libc")]
    private static extern int usleep(uint microseconds);

    private static double Percentile(List<double> sorted, double fraction) =>
        sorted.Count == 0 ? 0 : sorted[Math.Clamp((int)Math.Ceiling(fraction * sorted.Count) - 1, 0, sorted.Count - 1)];

    private static string? Option(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
