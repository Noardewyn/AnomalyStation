using System.Diagnostics;
using Anomaly.Client.Shared.World;
using Anomaly.Server.Tests.Replication.Bench;
using Xunit.Abstractions;

namespace Anomaly.Server.Tests.Client.World;

/// <summary>
/// DV916: what the jelly's cell texture costs the client's main thread on a map of MetaStation's size (255 x 255, 6 levels): the whole map
/// packed (BlobJelly.PackCells, when the texture is made) against the texels round one changed tile written again (BlobJelly.RepackCells,
/// every change after that), for 2000 and 10000 blob tiles. Prints the median of 21 runs; asserts only that a repack beats a full pack.
/// </summary>
[Trait("Category", "Bench")]
public class BlobJellyBench
{
    private readonly ITestOutputHelper _output;

    public BlobJellyBench(ITestOutputHelper output) => _output = output;

    [BenchFact]
    public void RepackingAChangeIsCheaperThanPackingTheMap()
    {
        const int w = 255, h = 255, levels = 6;
        float top = BlobJelly.ShellTop(2f);
        foreach (int count in new[] { 2000, 10000 })
        {
            var cells = new Dictionary<(int X, int Y, int Z), CarpetCell>();
            int side = (int)MathF.Ceiling(MathF.Sqrt(count));
            for (int i = 0; i < count; i++)
                cells[(20 + i % side, 20 + i / side, 2)] = new CarpetCell(CarpetPart.Flat, 0, 0xFF8800FF);
            Func<int, int, int, bool> walls = (_, _, _) => false;
            byte[] buffer = BlobJelly.PackCells(cells, w, h, levels, walls, top);
            double Median(Action act)
            {
                var times = new List<double>();
                for (int run = 0; run < 21; run++)
                {
                    long start = Stopwatch.GetTimestamp();
                    act();
                    times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                }
                times.Sort();
                return times[times.Count / 2];
            }
            double full = Median(() => BlobJelly.PackCells(cells, w, h, levels, walls, top, buffer));
            double repack = Median(() => BlobJelly.RepackCells(buffer, new[] { (25, 25, 2) }, (x, y, z) => cells.TryGetValue((x, y, z), out CarpetCell c) ? c : default, w, h, levels, walls, top));
            _output.WriteLine($"{count} tiles: PackCells {full:F3} ms, RepackCells (one changed tile) {repack:F4} ms");
            Assert.True(repack < full);
        }
    }
}
