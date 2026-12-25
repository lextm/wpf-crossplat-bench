using System.Windows;
using System.Windows.Threading;

namespace Bench;

/// <summary>The only code that differs between the stacks: how many frames the window has presented.</summary>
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
#elif STOCKWPF
    public const string Stack = "WPF";

    private static readonly Action<Dispatcher> s_completeRender = FindCompleteRender();
    private static long s_frames;

    public static bool Attach(Window window)
    {
        if (s_frames == 0)
        {
            s_completeRender(window.Dispatcher);
            s_frames = 1;
        }

        return true;
    }

    /// <summary>Not a count of WPF's own: it has none. One more each time WaitForFrame returns.</summary>
    public static long Frames => Interlocked.Read(ref s_frames);

    /// <summary>Not split: without a GPU all of this renderer's work is CPU time of the process.</summary>
    public static double SceneMs(Window window) => 0;

    /// <summary>
    /// Waits, on the window's thread and after its layout and rendering, until the composition thread has drawn and presented
    /// what it was sent. WPF does this itself, for example while a window is resized, but only by an internal method.
    /// </summary>
    public static void WaitForFrame(Dispatcher dispatcher) => dispatcher.Invoke(
        () =>
        {
            s_completeRender(dispatcher);
            Interlocked.Increment(ref s_frames);
        },
        DispatcherPriority.Loaded);

    /// <summary>What WPF says it draws with: tier 0 is its own software renderer, 1 and 2 are Direct3D.</summary>
    public static string Renderer() => " tier-" + (System.Windows.Media.RenderCapability.Tier >> 16);

    private static Action<Dispatcher> FindCompleteRender()
    {
        const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        Type context = typeof(System.Windows.Media.Visual).Assembly.GetType("System.Windows.Media.MediaContext", throwOnError: true)!;
        System.Reflection.MethodInfo from = context.GetMethod("From", any, [typeof(Dispatcher)]) ?? throw new MissingMethodException("MediaContext.From");
        System.Reflection.MethodInfo complete = context.GetMethod("CompleteRender", any, []) ?? throw new MissingMethodException("MediaContext.CompleteRender");
        return dispatcher => complete.Invoke(from.Invoke(null, [dispatcher]), null);
    }
#endif

#if !STOCKWPF
    public static string Renderer() => "";

    /// <summary>Nothing to do: these stacks count their frames.</summary>
    public static void WaitForFrame(Dispatcher dispatcher)
    {
    }
#endif

    /// <summary>The file version of the PresentationCore that is really loaded.</summary>
    public static string Version =>
        System.Diagnostics.FileVersionInfo.GetVersionInfo(typeof(System.Windows.Media.Visual).Assembly.Location).ProductVersion ?? "";
}
