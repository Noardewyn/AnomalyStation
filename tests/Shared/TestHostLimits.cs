using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace Anomaly.Tests.Shared;

/// <summary>
/// Fits a test process to the machine it runs on, so a test run leaves the computer usable on any amount of memory
/// (docs/testing.md, Memory). Before any test runs:
/// <list type="bullet">
/// <item>it waits until no other test process of this repository runs: two runs side by side, each sized to the free memory,
/// would take it twice (an uncapped pair froze a 64 GB machine);</item>
/// <item>it caps its GC heap at the memory the machine has free at that moment, less a reserve left to other programs (a
/// quarter of the memory, at least 4 GB), and at most 40% of the memory;</item>
/// <item>it runs below normal priority, so other programs keep the CPU, and runs as many tests at once as the cap holds, at most
/// one per two cores (xunit.runner.json; <see cref="FittedTestFramework"/>).</item>
/// </list>
/// ANOMALY_TEST_HEAP_EXTRA_GB adds that many gigabytes to the computed cap on a machine whose owner knows it has the room, still
/// leaving 4 GB free. DOTNET_GCHeapHardLimit or DOTNET_GCHeapHardLimitPercent set in the environment replace the computed cap.
/// </summary>
internal static class TestHostLimits
{
    private const long GB = 1L << 30;
    private const long MinCap = 2 * GB;

    /// <summary>The heap cap this process set, or 0 when the environment set one.</summary>
    internal static long AppliedCap { get; private set; }

    // Open with no sharing for the life of the process: the system closes it when the process ends, even when it is killed.
    private static FileStream runLock;

    [ModuleInitializer]
    internal static void Apply()
    {
        WaitForOtherRuns();
        try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; }
        catch (Exception) { } // some systems refuse it; the tests still run, at normal priority

        if (EnvSet("GCHeapHardLimit") || EnvSet("GCHeapHardLimitPercent"))
            return;
        GC.Collect(); // the memory load below is measured at a collection
        var info = GC.GetGCMemoryInfo();
        long total = info.TotalAvailableMemoryBytes; // physical memory, or the container's limit
        AppliedCap = HeapCap(total, total - info.MemoryLoadBytes, ExtraBytes());
        if (AppliedCap == MinCap)
            Console.Error.WriteLine($"Little free memory: the tests run under a {MinCap / GB} GB heap and may run out of it.");
        AppContext.SetData("GCHeapHardLimit", (ulong)AppliedCap);
        GC.RefreshMemoryLimit();
    }

    /// <summary>
    /// How many tests may run at once under the heap: about 0.8 GB each over 1 GB for the process (the Core tests ran out of memory
    /// at 12 GB with 32 at once and passed with 16), at most <paramref name="configured"/>.
    /// </summary>
    internal static int Threads(long heap, int configured) => (int)Math.Clamp((heap - GB) / (GB * 4 / 5), 1, Math.Max(1, configured));

    /// <summary>
    /// The heap cap for a machine with <paramref name="total"/> bytes of memory, <paramref name="free"/> of them free, raised by
    /// <paramref name="extra"/> bytes but never past the last 4 GB free.
    /// </summary>
    internal static long HeapCap(long total, long free, long extra = 0)
    {
        long reserve = Math.Max(4 * GB, total / 4);
        long cap = Math.Min(free - reserve, total / 5 * 2);
        if (extra > 0)
            cap = Math.Min(cap + extra, free - 4 * GB);
        return Math.Max(MinCap, cap);
    }

    // ANOMALY_TEST_HEAP_EXTRA_GB, in whole or fractional gigabytes; 0 when unset or not a positive number.
    private static long ExtraBytes() =>
        double.TryParse(Environment.GetEnvironmentVariable("ANOMALY_TEST_HEAP_EXTRA_GB"), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out double gb) && gb > 0 ? (long)(gb * GB) : 0;

    private static void WaitForOtherRuns()
    {
        string path = Path.Combine(Path.GetTempPath(), "anomalystation-tests.lock");
        bool told = false;
        while (true)
        {
            try
            {
                runLock = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                return;
            }
            catch (IOException)
            {
                if (!told)
                    Console.Error.WriteLine("Another Anomaly Station test run is going on; this one waits for it to end.");
                told = true;
                Thread.Sleep(1000);
            }
        }
    }

    private static bool EnvSet(string gcSetting) =>
        !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DOTNET_" + gcSetting))
        || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("COMPlus_" + gcSetting));
}

/// <summary>
/// xUnit's own framework, with the number of tests run at once lowered to what the heap holds
/// (<see cref="TestHostLimits.Threads"/>). The test projects name it in their csproj (TestFrameworkAttribute).
/// </summary>
public sealed class FittedTestFramework : XunitTestFramework
{
    /// <summary>How many tests this process runs at once, 0 until the run starts.</summary>
    internal static int AppliedThreads { get; private set; }

    /// <summary>The most the run was set to run at once (xunit.runner.json, or the command line's xUnit.MaxParallelThreads), 0 until the run starts.</summary>
    internal static int ConfiguredThreads { get; private set; }

    public FittedTestFramework(IMessageSink sink) : base(sink) { }

    protected override ITestFrameworkExecutor CreateExecutor(AssemblyName assemblyName) =>
        new Executor(assemblyName, SourceInformationProvider, DiagnosticMessageSink);

    private sealed class Executor : XunitTestFrameworkExecutor
    {
        public Executor(AssemblyName assemblyName, ISourceInformationProvider source, IMessageSink sink) : base(assemblyName, source, sink) { }

        protected override void RunTestCases(IEnumerable<IXunitTestCase> testCases, IMessageSink sink, ITestFrameworkExecutionOptions options)
        {
            long heap = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes; // the cap, ours or the environment's
            ConfiguredThreads = options.MaxParallelThreadsOrDefault();
            AppliedThreads = TestHostLimits.Threads(heap, ConfiguredThreads);
            options.SetValue("xunit.execution.MaxParallelThreads", AppliedThreads);
            base.RunTestCases(testCases, sink, options);
        }
    }
}
