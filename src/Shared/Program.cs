using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Bench;

/// <summary>
/// Bench --bench-scenario name --bench-out result.json [--bench-warmup n] [--bench-steps n] [--bench-limit seconds] [--bench-shot file.png]
/// [--bench-size 1280x800] [--bench-first-frame seconds]
/// The options carry a prefix because WPF NT applications answer some short ones, such as --shot, themselves.
/// With --bench-size the run fails unless the window has that size and its content fills it, so all stacks draw the same pixels.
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
        string? size = Option(args, "--bench-size");
        double firstFrame = double.Parse(Option(args, "--bench-first-frame") ?? "30");
        double[] sides = (size ?? "1280x800").Split('x').Select(side => double.Parse(side)).ToArray();

        ThreadCpu.UiThread = OperatingSystem.IsMacOS() ? MacCounters.CurrentThreadId()
            : OperatingSystem.IsWindows() ? WindowsCounters.GetCurrentThreadId() : Environment.ProcessId;
        Scenario scenario = Scenario.Create(name);
        var application = new Application();
        var window = new Window
        {
            Title = "bench " + name,
            WindowStyle = WindowStyle.None,
            Background = Brushes.White,
            FontFamily = new FontFamily(OperatingSystem.IsLinux() ? "DejaVu Sans" : "Arial"),
            FontSize = 13,
            Width = sides[0],
            Height = sides[1],
            Content = scenario.Build(),
        };
        if (OperatingSystem.IsWindows())
        {
            // In the corner, so that all of it is on a small screen, above the console, and without a resize border.
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = 0;
            window.Top = 0;
            window.Topmost = true;
            window.ResizeMode = ResizeMode.NoResize;
        }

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
                    Dictionary<string, object> result = Drive(name, scenario, window, warmup, steps, limit, firstFrame, shot, size is null ? null : new Size(sides[0], sides[1]));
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

    private static Dictionary<string, object> Drive(string name, Scenario scenario, Window window, int warmup, int steps, double limit, double firstFrame, string? shot, Size? size)
    {
        Dispatcher dispatcher = window.Dispatcher;
        var watch = Stopwatch.StartNew();
        while (!dispatcher.Invoke(() => Probe.Attach(window)) || Probe.Frames == 0)
        {
            Thread.Sleep(1);
            if (watch.Elapsed.TotalSeconds > firstFrame)
            {
                string state = OperatingSystem.IsWindows()
                    ? " Loaded: " + WindowsCounters.DrawingModules() + ". CPU ms: " + string.Join(", ", ThreadCpu.Read().Values.OrderByDescending(thread => thread.Ms).Take(8).Select(thread => $"{thread.Name} {thread.Ms:F0}"))
                    : "";
                throw new TimeoutException($"No first frame. Host found: {dispatcher.Invoke(() => Probe.Attach(window))}.{state}");
            }
        }

        double startup = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;
        Thread.Sleep(1000); // The compositor's configure events and the resize they cause.
        (double width, double height) = dispatcher.Invoke(() => (window.ActualWidth, window.ActualHeight));
        Size content = dispatcher.Invoke(() =>
        {
            var root = (FrameworkElement)window.Content;
            return new Size(root.ActualWidth + root.Margin.Left + root.Margin.Right, root.ActualHeight + root.Margin.Top + root.Margin.Bottom);
        });
        if (size is { } asked && (Math.Abs(width - asked.Width) > 0.5 || Math.Abs(height - asked.Height) > 0.5
            || Math.Abs(content.Width - asked.Width) > 0.5 || Math.Abs(content.Height - asked.Height) > 0.5))
        {
            throw new InvalidOperationException($"The window is {width}x{height} and its content {content}, not {asked}.");
        }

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
                    else if (OperatingSystem.IsWindows())
                    {
                        WindowsCounters.OtherThreadsMs();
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
        bool windows = OperatingSystem.IsWindows();
        double gpu = mac ? MacCounters.GpuMs() : 0;
        long allocated = GC.GetTotalAllocatedBytes();
        TimeSpan processCpu = Process.GetCurrentProcess().TotalProcessorTime;
        double windowsCpu = windows ? WindowsCounters.OtherThreadsMs() : 0;
        var threads = ThreadCpu.Read();
        long frames = Probe.Frames;
        MacCounters.Sample counters = mac ? MacCounters.Read() : default;
        (double Instructions, double Cycles) driver = mac ? MacCounters.ReadCurrentThread() : default;
        DateTime from = DateTime.UtcNow;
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
        DateTime to = DateTime.UtcNow;
        frames = Probe.Frames - frames;
        MacCounters.Sample countersEnd = mac ? MacCounters.Read() : default;
        (double Instructions, double Cycles) driverEnd = mac ? MacCounters.ReadCurrentThread() : default;
        SortedDictionary<string, double> cpu = ThreadCpu.Difference(threads, ThreadCpu.Read());
        windowsCpu = windows ? WindowsCounters.OtherThreadsMs() - windowsCpu : 0;
        double processMs = (Process.GetCurrentProcess().TotalProcessorTime - processCpu).TotalMilliseconds;
        allocated = GC.GetTotalAllocatedBytes() - allocated;
        if (mac)
        {
            // The totals include threads that ended meanwhile, which the list of live threads does not.
            cpu["(ended)"] = Math.Max(0, countersEnd.CpuMs - counters.CpuMs - cpu.Values.Sum());
        }

        cpu.Remove(DriverThread);
        if (windows)
        {
            cpu["(ended)"] = Math.Max(0, windowsCpu - cpu.Values.Sum());
        }

        double gpuUsed = mac ? MacCounters.GpuMs() - gpu : 0;
        latencies.Sort();
        ui.Sort();
        scene.Sort();

        if (shot is not null)
        {
            Thread.Sleep(300);
            if (mac || windows)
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

        (double privateMb, double peakMb) = windows ? WindowsCounters.Memory() : default;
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
            ["measured_from"] = from.ToString("O"),
            ["measured_to"] = to.ToString("O"),
            ["renderer"] = windows ? (WindowsCounters.DrawingModules() + dispatcher.Invoke(Probe.Renderer)).Trim() : "",
            ["cycles_per_ms"] = windows ? WindowsCounters.CyclesPerMs : 0,
            ["pss_mb"] = mac ? countersEnd.FootprintMb : windows ? privateMb : ThreadCpu.MemoryMb("/proc/self/smaps_rollup", "Pss"),
            ["peak_rss_mb"] = mac ? countersEnd.PeakMb : windows ? peakMb : ThreadCpu.MemoryMb("/proc/self/status", "VmHWM"),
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
        Probe.WaitForFrame(dispatcher);
        while (Probe.Frames <= before)
        {
            // Thread.Sleep rounds this down to 0, which spins.
            if (OperatingSystem.IsWindows())
            {
                WindowsCounters.SleepMicroseconds(200);
            }
            else
            {
                _ = usleep(200);
            }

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
