namespace Anomaly.Client.Shared.Light;

// Engine-free. D325: tg lights each level of a multi-z stack on its own grid, so a room two levels high (open space over its floor) has a
// dark upper half on the grid, and the lamps' bounce (the grid's share of the light, LightLayer's fill) steps at the line between the
// levels. Where a level's open space continues the room below, its corners take the brighter of their own light and the light under
// them, so the room's light runs up through it.

/// <summary>The light grid of a multi-z stack, carried up through open space into the upper levels of a tall room.</summary>
public static class TallRoomLight
{
    /// <summary>
    /// Fills <paramref name="mask"/> (a byte per tile and level, laid out as the stacked grid: block i is level <paramref name="low"/> + i, texel
    /// (x, y) of a block is tile (x, y)) with 1 where the cell <see cref="ILightCells.OpensBelow"/>, 0 elsewhere.
    /// </summary>
    public static void FillMask(byte[] mask, ILightCells cells, int low, int levels)
    {
        int w = cells.MaxX + 1, h = cells.MaxY + 1;
        Array.Clear(mask);
        for (int i = 1; i < levels; i++)
            for (int y = 1; y <= cells.MaxY; y++)
                for (int x = 1; x <= cells.MaxX; x++)
                    if (cells.OpensBelow(x, y, low + i))
                        mask[(i * h + y) * w + x] = 1;
    }

    /// <summary>
    /// Raises each corner of the stacked RGBA16F grid <paramref name="texels"/> (<paramref name="width"/> texels a row, <paramref name="height"/>
    /// rows a level, <paramref name="levels"/> levels, lowest first) that touches a tile of <paramref name="mask"/> to the corner under it,
    /// colour by colour, from the bottom up (a room three levels high carries its light to the top).
    /// </summary>
    public static void CarryUp(byte[] texels, byte[] mask, int width, int height, int levels)
    {
        int level = width * height;
        for (int i = 1; i < levels; i++)
            for (int j = 0; j < height; j++)
                for (int c = 0; c < width; c++)
                {
                    if (!Touches(mask, i * level, width, height, c, j))
                        continue;
                    int at = (i * level + j * width + c) * 8, below = at - level * 8;
                    for (int k = 0; k < 6; k += 2) // R, G and B; a light is never negative, and non-negative halfs order as their bits do
                    {
                        if ((texels[below + k] | texels[below + k + 1] << 8) > (texels[at + k] | texels[at + k + 1] << 8))
                        {
                            texels[at + k] = texels[below + k];
                            texels[at + k + 1] = texels[below + k + 1];
                        }
                    }
                }
    }

    // Corner (c, j) is the south-west corner of tile (c + 1, j + 1): it touches tiles (c, j), (c + 1, j), (c, j + 1) and (c + 1, j + 1).
    private static bool Touches(byte[] mask, int block, int width, int height, int c, int j)
    {
        for (int dy = 0; dy <= 1; dy++)
            for (int dx = 0; dx <= 1; dx++)
                if (c + dx < width && j + dy < height && mask[block + (j + dy) * width + c + dx] != 0)
                    return true;
        return false;
    }
}
