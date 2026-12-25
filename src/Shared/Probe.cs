using System.Windows;
using System.Windows.Threading;

namespace Bench;

/// <summary>The only code that differs between the stacks: how many frames the window has presented.</summary>
internal static class Probe
{
#if OPENAVALON
    /// <summary>
    /// On Windows OpenAvalon draws with Microsoft's renderer (MIL) unless this variable is 1, which its SDK reads as well.
    /// ProGPU, its own renderer, is what it always uses on Linux and macOS.
    /// </summary>
    private static readonly bool s_mil =
        OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("OPENAVALON_WINDOWS_MANAGED_RENDERER") != "1";

    private static System.Windows.Media.ProGPU.ProGpuWpfWindowHost? s_host;

    public static string Stack => s_mil ? "OpenAvalon-MIL" : "OpenAvalon";

    /// <summary>Finds the window's host. Call on the window's thread.</summary>
    public static bool Attach(Window window)
    {
        if (s_mil)
        {
            MilFrames.Attach(window.Dispatcher);
            return true;
        }

        return s_host is not null ||
            (System.Windows.Media.ProGPU.ProGpuWpfDiagnostics.TryGetWindowHost(window, out s_host) && s_host is not null);
    }

    /// <summary>Frames presented so far; readable from any thread.</summary>
    public static long Frames => s_mil ? MilFrames.Count : s_host?.PresentedFrameCount ?? 0;

    /// <summary>
    /// The renderer's own CPU work for the last frame, in ms: compiling the scene and filling the buffers it uploads.
    /// Encoding and submitting are not in it, because on a software Vulkan driver the submit call draws. Call on the
    /// window's thread.
    /// </summary>
    public static double SceneMs(Window window) =>
        !s_mil && System.Windows.Media.ProGPU.ProGpuWpfDiagnostics.TryGetPerformanceSnapshot(window, out var frame)
            ? frame.VisualTreeCompileCpuTimeMs + frame.GpuUploadCpuTimeMs
            : 0;

    /// <summary>Only MIL needs to be waited for; ProGPU counts its frames.</summary>
    public static void WaitForFrame(Dispatcher dispatcher)
    {
        if (s_mil)
        {
            MilFrames.Wait(dispatcher);
        }
    }

    public static string Renderer() => s_mil ? MilFrames.Tier : "";
#elif WPFNT
    public const string Stack = "WPF-NT";

    public static bool Attach(Window window) => true;

    /// <summary>Frames rendered into the window so far; readable from any thread.</summary>
    public static long Frames => WpfNt.Platform.Diagnostics.RenderStatistics.Frames;

    /// <summary>Not split: all of this renderer's work is CPU time of the process.</summary>
    public static double SceneMs(Window window) => 0;

    /// <summary>Nothing to do: this stack counts its frames.</summary>
    public static void WaitForFrame(Dispatcher dispatcher)
    {
    }

    public static string Renderer() => "";
#elif STOCKWPF
    public const string Stack = "WPF";

    public static bool Attach(Window window)
    {
        MilFrames.Attach(window.Dispatcher);
        return true;
    }

    public static long Frames => MilFrames.Count;

    /// <summary>Not split: without a GPU all of this renderer's work is CPU time of the process.</summary>
    public static double SceneMs(Window window) => 0;

    public static void WaitForFrame(Dispatcher dispatcher) => MilFrames.Wait(dispatcher);

    public static string Renderer() => MilFrames.Tier;
#endif

    /// <summary>The file version of the PresentationCore that is really loaded.</summary>
    public static string Version =>
        System.Diagnostics.FileVersionInfo.GetVersionInfo(typeof(System.Windows.Media.Visual).Assembly.Location).ProductVersion ?? "";
}
