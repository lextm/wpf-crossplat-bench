using System.IO;
using System.Globalization;

namespace Bench;

/// <summary>CPU time of every thread of this process, by thread name, from /proc, Mach or Windows.</summary>
internal static class ThreadCpu
{
    /// <summary>The window's thread, which has no name of its own.</summary>
    public static int UiThread { get; set; }

    public static Dictionary<int, (string Name, double Ms)> Read()
    {
        if (OperatingSystem.IsMacOS())
        {
            return MacCounters.ReadThreads();
        }

        if (OperatingSystem.IsWindows())
        {
            return WindowsCounters.ReadThreads();
        }

        var threads = new Dictionary<int, (string, double)>();
        foreach (string directory in Directory.GetDirectories("/proc/self/task"))
        {
            try
            {
                string name = File.ReadAllText(directory + "/comm").Trim();
                string ns = File.ReadAllText(directory + "/schedstat").Split(' ')[0];
                threads[int.Parse(Path.GetFileName(directory), CultureInfo.InvariantCulture)] =
                    (name, double.Parse(ns, CultureInfo.InvariantCulture) / 1e6);
            }
            catch (IOException)
            {
                // The thread ended while it was read.
            }
        }

        return threads;
    }

    public static SortedDictionary<string, double> Difference(
        Dictionary<int, (string Name, double Ms)> before, Dictionary<int, (string Name, double Ms)> after)
    {
        var byName = new SortedDictionary<string, double>(StringComparer.Ordinal);
        foreach ((int id, (string name, double ms)) in after)
        {
            double used = ms - (before.TryGetValue(id, out var earlier) ? earlier.Ms : 0);
            string key = id == UiThread ? "(ui)" : GroupName(name);
            byName[key] = byName.GetValueOrDefault(key) + used;
        }

        return byName;
    }

    /// <summary>"llvmpipe-3" and "llvmpipe-12" are one pool.</summary>
    private static string GroupName(string name) => name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9').TrimEnd('-', ':', ' ');

    /// <summary>A field of /proc/self/status or smaps_rollup, in MB.</summary>
    public static double MemoryMb(string file, string field)
    {
        foreach (string line in File.ReadLines(file))
        {
            if (line.StartsWith(field + ":", StringComparison.Ordinal))
            {
                string kb = line[(field.Length + 1)..].Replace("kB", "", StringComparison.Ordinal).Trim();
                return double.Parse(kb, CultureInfo.InvariantCulture) / 1024;
            }
        }

        return 0;
    }
}
