using Anomaly.Client.Shared.Light;

namespace Anomaly.Server.Tests.Client.Light;

/// <summary>D325: a room two levels high gets the light of its lower level in its open space above, so the bounce has no step at the level line.</summary>
public class TallRoomLightTests
{
    private const int W = 4, H = 3; // texels a row and rows a level (a 3 x 2 map)

    private static void Set(byte[] texels, int level, int c, int j, float r)
    {
        int at = (level * W * H + j * W + c) * 8;
        ushort half = BitConverter.HalfToUInt16Bits((Half)r);
        texels[at] = (byte)half;
        texels[at + 1] = (byte)(half >> 8);
    }

    private static float Red(byte[] texels, int level, int c, int j)
    {
        int at = (level * W * H + j * W + c) * 8;
        return (float)BitConverter.UInt16BitsToHalf((ushort)(texels[at] | texels[at + 1] << 8));
    }

    [Fact]
    public void CornersOfOpenSpaceTakeTheBrighterLightBelowAndOthersKeepTheirOwn()
    {
        var texels = new byte[W * H * 2 * 8];
        var mask = new byte[W * H * 2];
        mask[W * H + 1 * W + 1] = 1; // tile (1, 1) of the upper level opens into the room below
        for (int j = 0; j < H; j++)
            for (int c = 0; c < W; c++)
            {
                Set(texels, 0, c, j, 0.8f);
                Set(texels, 1, c, j, 0.1f);
            }
        Set(texels, 1, 0, 0, 0.9f); // a corner of the open space brighter than below keeps its own light

        TallRoomLight.CarryUp(texels, mask, W, H, 2);

        Assert.Equal(0.9f, Red(texels, 1, 0, 0), 2);
        Assert.Equal(0.8f, Red(texels, 1, 1, 0), 2); // the tile's four corners: (0, 0), (1, 0), (0, 1), (1, 1)
        Assert.Equal(0.8f, Red(texels, 1, 0, 1), 2);
        Assert.Equal(0.8f, Red(texels, 1, 1, 1), 2);
        Assert.Equal(0.1f, Red(texels, 1, 2, 2), 2); // a corner away from the open space
        Assert.Equal(0.8f, Red(texels, 0, 2, 2), 2); // the lower level is untouched
    }
}
