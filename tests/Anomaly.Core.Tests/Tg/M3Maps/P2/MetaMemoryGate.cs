using System.IO;
using System.Runtime.InteropServices;

namespace Anomaly.Core.Tests.Tg.M3Maps.P2;

/// <summary>
/// The Meta boots of the run wait for room in the memory. A booted Meta holds about 2 GB and the Core tests keep theirs (a class fixture's
/// for the class, a test's until the test ends) with no dispose to count, so the gate watches the free memory, the machine's or what is
/// left under the process's heap cap (TestHostLimits), whichever is less: a boot
/// starts only while at least <see cref="Headroom"/> stays free (a full collection first, to drop the worlds of finished tests), and at
/// most <see cref="Boots"/> boot at once. Without it xUnit's parallel classes overflowed the memory and every test, the small ones too,
/// ran many times slower in the swap. A boot that waits longer than ten minutes goes ahead anyway.
/// </summary>
internal static class MetaMemoryGate
{
    private const long Headroom = 4L * 1024 * 1024 * 1024;
    // At most four at once, and no more than the heap cap holds at 5 GB a boot (a twelve-level Meta and the worlds the tests keep), at least one.
    private static readonly int Boots = (int)Math.Clamp(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (5L * 1024 * 1024 * 1024), 1, 4);
    private static readonly SemaphoreSlim Booting = new(Boots, Boots);

    public static T Boot<T>(Func<T> boot)
    {
        Booting.Wait();
        try
        {
            var deadline = DateTime.UtcNow.AddMinutes(10);
            while (FreeBytes() is long free && free < Headroom && DateTime.UtcNow < deadline)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                if (FreeBytes() >= Headroom)
                    break;
                Thread.Sleep(2000);
            }
            return boot();
        }
        finally
        {
            Booting.Release();
        }
    }

    // The room left under the GC heap cap (the cap is the GC's available memory when one is set), or the machine's free memory if less.
    private static long FreeBytes()
    {
        var info = GC.GetGCMemoryInfo();
        long underCap = info.TotalAvailableMemoryBytes - info.TotalCommittedBytes;
        return FreePhysicalBytes() is long physical ? Math.Min(physical, underCap) : underCap;
    }

    // The machine's available physical memory, or null where it cannot be read.
    private static long? FreePhysicalBytes()
    {
        if (OperatingSystem.IsWindows())
        {
            var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
            return GlobalMemoryStatusEx(ref status) ? (long)status.AvailPhys : null;
        }
        if (File.Exists("/proc/meminfo"))
        {
            foreach (string line in File.ReadLines("/proc/meminfo"))
            {
                if (line.StartsWith("MemAvailable:", StringComparison.Ordinal)
                    && long.TryParse(line.AsSpan(13).Trim().TrimEnd("kB").Trim(), out long kb))
                    return kb * 1024;
            }
        }
        return null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
}
