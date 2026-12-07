using Anomaly.Tests.Shared;

namespace Anomaly.Core.Tests;

/// <summary>The test process's heap cap fits the machine (tests/Shared/TestHostLimits.cs, docs/testing.md).</summary>
public class TestHostLimitsTests
{
    private const long GB = 1L << 30;

    [Theory]
    [InlineData(64, 44, 25.6)] // a quarter kept for others, then capped at 40% of the memory
    [InlineData(64, 30, 14)]   // 30 GB free, 16 kept for others
    [InlineData(16, 10, 6)]    // 4 GB kept for others
    [InlineData(8, 4, 2)]      // nearly full: the 2 GB floor
    public void TheCapLeavesAReserveToOtherPrograms(double totalGb, double freeGb, double capGb) =>
        Assert.Equal(capGb, TestHostLimits.HeapCap((long)(totalGb * GB), (long)(freeGb * GB)) / (double)GB, 2);

    [Theory]
    [InlineData(64, 30, 0, 14)]  // no extra: the plain cap
    [InlineData(64, 30, 5, 19)]  // 5 GB on top of the 14
    [InlineData(64, 44, 5, 30.6)] // the extra goes past the 40% limit
    [InlineData(64, 20, 20, 16)] // but never past the last 4 GB free
    public void TheExtraRaisesTheCapButLeaves4GbFree(double totalGb, double freeGb, double extraGb, double capGb) =>
        Assert.Equal(capGb, TestHostLimits.HeapCap((long)(totalGb * GB), (long)(freeGb * GB), (long)(extraGb * GB)) / (double)GB, 2);

    [Theory]
    [InlineData(12, 16, 13)] // 12 GB holds 13 tests at once
    [InlineData(25.6, 16, 16)] // the configured count is the most
    [InlineData(2, 16, 1)]
    public void TheTestsRunAtOnceFitTheCap(double heapGb, int configured, int threads) =>
        Assert.Equal(threads, TestHostLimits.Threads((long)(heapGb * GB), configured));

    [Fact]
    public void ThisProcessRunsUnderTheCap()
    {
        // the run's thread count was fitted to the cap, from what the run was set to (CI's command line sets all the cores, xunit.runner.json half)
        Assert.Equal(TestHostLimits.Threads(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes, FittedTestFramework.ConfiguredThreads),
            FittedTestFramework.AppliedThreads);

        if (TestHostLimits.AppliedCap == 0)
            return; // the environment set the cap
        GC.Collect(0); // the memory info is read at a collection
        Assert.Equal(TestHostLimits.AppliedCap, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);
    }
}
