using System.Windows;

namespace Bench;

/// <summary>The only code that differs between the two stacks: how many frames the window has presented.</summary>
internal static class Probe
{
#if OPENAVALON
    public const string Stack = "OpenAvalon";

    private static System.Windows.Media.ProGPU.ProGpuWpfWindowHost? s_host;

    /// <summary>Finds the window's host. Call on the window's thread.</summary>
    public static bool Attach(Window window) =>
        s_host is not null ||
        (System.Windows.Media.ProGPU.ProGpuWpfDiagnostics.TryGetWindowHost(window, out s_host) && s_host is not null);

    /// <summary>Frames presented so far; readable from any thread.</summary>
    public static long Frames => s_host?.PresentedFrameCount ?? 0;

    /// <summary>
    /// The renderer's own CPU work for the last frame, in ms: compiling the scene and filling the buffers it uploads.
    /// Encoding and submitting are not in it, because on a software Vulkan driver the submit call draws. Call on the
    /// window's thread.
    /// </summary>
    public static double SceneMs(Window window) =>
        System.Windows.Media.ProGPU.ProGpuWpfDiagnostics.TryGetPerformanceSnapshot(window, out var frame)
            ? frame.VisualTreeCompileCpuTimeMs + frame.GpuUploadCpuTimeMs
            : 0;
#elif WPFNT
    public const string Stack = "WPF-NT";

    public static bool Attach(Window window) => true;

    /// <summary>Frames rendered into the window so far; readable from any thread.</summary>
    public static long Frames => WpfNt.Platform.Diagnostics.RenderStatistics.Frames;

    /// <summary>Not split: all of this renderer's work is CPU time of the process.</summary>
    public static double SceneMs(Window window) => 0;
#endif

    /// <summary>The file version of the PresentationCore that is really loaded.</summary>
    public static string Version =>
        System.Diagnostics.FileVersionInfo.GetVersionInfo(typeof(System.Windows.Media.Visual).Assembly.Location).ProductVersion ?? "";
}
