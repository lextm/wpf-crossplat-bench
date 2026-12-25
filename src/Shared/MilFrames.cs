#if STOCKWPF || OPENAVALON
using System.Reflection;
using System.Windows.Media;
using System.Windows.Threading;

namespace Bench;

/// <summary>
/// Frames of Microsoft's own renderer (MIL, wpfgfx_cor3.dll), which WPF uses, and OpenAvalon too on Windows unless it is told
/// otherwise. MIL has no frame counter to read; scripts/trace-wpf.ps1 checks this one with its trace events.
/// </summary>
internal static class MilFrames
{
    private static readonly Action<Dispatcher> s_completeRender = FindCompleteRender();
    private static long s_count;

    /// <summary>One more each time WaitForFrame returns.</summary>
    public static long Count => Interlocked.Read(ref s_count);

    /// <summary>What WPF says it draws with: tier 0 is its own software renderer, 1 and 2 are Direct3D.</summary>
    public static string Tier => " tier-" + (RenderCapability.Tier >> 16);

    /// <summary>Waits for the first frame. Call on the window's thread.</summary>
    public static void Attach(Dispatcher dispatcher)
    {
        if (s_count == 0)
        {
            s_completeRender(dispatcher);
            s_count = 1;
        }
    }

    /// <summary>
    /// Waits, on the window's thread and after its layout and rendering, until the composition thread has drawn and presented
    /// what it was sent. WPF does this itself, for example while a window is resized, but only by an internal method.
    /// </summary>
    public static void Wait(Dispatcher dispatcher) => dispatcher.Invoke(
        () =>
        {
            s_completeRender(dispatcher);
            Interlocked.Increment(ref s_count);
        },
        DispatcherPriority.Loaded);

    private static Action<Dispatcher> FindCompleteRender()
    {
        const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Type context = typeof(Visual).Assembly.GetType("System.Windows.Media.MediaContext", throwOnError: true)!;
        MethodInfo from = context.GetMethod("From", any, [typeof(Dispatcher)]) ?? throw new MissingMethodException("MediaContext.From");
        MethodInfo complete = context.GetMethod("CompleteRender", any, []) ?? throw new MissingMethodException("MediaContext.CompleteRender");
        return dispatcher => complete.Invoke(from.Invoke(null, [dispatcher]), null);
    }
}
#endif
