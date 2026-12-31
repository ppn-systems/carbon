// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Atmospherics.Weather;

namespace Carbon.Desktop.Rendering.Water;

/// <summary>
/// The light that moves on the sea bed under a diver: one cluster of three to seven cells to every three by three
/// tiles, drifting at 6 units a second and fading in and out on its way. A pure function of the block and the time.
/// </summary>
/// <param name="At">The first cell's corner, in world units.</param>
/// <param name="Seed">What shapes the cluster.</param>
/// <param name="Cells">How many cells it has.</param>
/// <param name="Strength">How bright it is, 0 to 1.</param>
internal readonly record struct SeaBedLight(Vector2 At, uint Seed, int Cells, float Strength)
{
    public const int BlockTiles = 3;
    public const float Drift = 6f;
    public const int FewestCells = 3;
    public const int MostCells = 7;
    public const byte Alpha = 64;

    private const float Seconds = 9f;

    /// <summary>Resolves the cluster of a block of tiles.</summary>
    public static SeaBedLight Of(int blockX, int blockY, float tileSize, float time)
    {
        uint seed = WildGrid.Seed(blockX, blockY, 0x424544u);
        float turn = (time / Seconds) + AmbientAnimator.Hash01(seed, 1);
        int pass = (int)MathF.Floor(turn);
        float age = turn - pass;
        uint passSeed = seed + ((uint)pass * 2654435761u);
        float size = BlockTiles * tileSize;
        float angle = AmbientAnimator.Hash01(seed, 2) * MathF.Tau;
        Vector2 start = new(
            (blockX + 0.2f + (0.6f * AmbientAnimator.Hash01(passSeed, 3))) * size,
            (blockY + 0.2f + (0.6f * AmbientAnimator.Hash01(passSeed, 4))) * size);
        Vector2 carried = new Vector2(MathF.Cos(angle), MathF.Sin(angle) * 0.5f) * (Drift * Seconds * (age - 0.5f));
        int cells = FewestCells + (int)(AmbientAnimator.Hash01(passSeed, 5) * (MostCells - FewestCells + 1));
        return new SeaBedLight(start + carried, passSeed, Math.Min(cells, MostCells), MathF.Sin(age * MathF.PI));
    }

    /// <summary>Gets where cell <paramref name="index"/> is from the first, in cells: a flat, ragged patch.</summary>
    public (int Column, int Row) Cell(int index)
    {
        int column = index - (this.Cells / 2);
        int row = (int)(AmbientAnimator.Hash01(this.Seed, 20 + index) * 2.999f) - 1;
        return (column, row);
    }
}
