using System.Runtime.InteropServices;

namespace Anomaly.Server.Tests.Client.Guidebook;

/// <summary>
/// The guidebook's timing bounds on a busy machine (as ChatHighlightTests measures the chat's matching): the work's own cost is the calling
/// thread's processor time, which other processes and tests running at the same time do not inflate; a generous wall-clock bound beside it still
/// fails a real stall. The guidebook's loading, indexing and search all run on the calling thread, so its processor time counts all of their work.
/// </summary>
internal static class ThreadClock
{
    /// <summary>The calling thread's processor time in milliseconds (user and kernel).</summary>
    public static long CpuMs()
    {
        if (OperatingSystem.IsWindows())
        {
            GetThreadTimes(GetCurrentThread(), out _, out _, out long kernel, out long user);
            return (kernel + user) / TimeSpan.TicksPerMillisecond; // 100 ns units
        }
        if (!_noThreadClock)
        {
            try
            {
                if (clock_gettime(OperatingSystem.IsMacOS() ? 16 : 3, out TimeSpec t) == 0) // CLOCK_THREAD_CPUTIME_ID
                    return t.Seconds * 1000 + t.Nanoseconds / 1_000_000;
                _noThreadClock = true; // the call failed: its zeroed time would pass any bound
            }
            catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
            {
                _noThreadClock = true;
            }
        }
        return Fallback.ElapsedMilliseconds; // no thread clock in this libc: the wall clock, which is never less than the processor time
    }

    /// <summary>Wall time at least ten times the processor time bound, and 2 s: a loaded run passes, a stall does not.</summary>
    public static long WallBound(long cpuMs) => Math.Max(10 * cpuMs, 2000);

    private static bool _noThreadClock;
    private static readonly System.Diagnostics.Stopwatch Fallback = System.Diagnostics.Stopwatch.StartNew();

    private struct TimeSpec
    {
        public long Seconds, Nanoseconds;
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentThread();

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetThreadTimes(IntPtr thread, out long creation, out long exit, out long kernel, out long user);

    [DllImport("libc")]
    private static extern int clock_gettime(int clock, out TimeSpec time);
}
