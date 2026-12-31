// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Atmospherics.Weather;

namespace Carbon.Desktop.Rendering.Water;

/// <summary>
/// The glint of one block of twelve water tiles: two to four runs of light, one art pixel high and two to five long,
/// each a row under the last, alive for 0.7 s. A pure function of the block and the time.
/// </summary>
/// <param name="At">Where the first run starts, in world units.</param>
/// <param name="Seed">What shapes the runs.</param>
/// <param name="Runs">How many there are.</param>
/// <param name="Strength">How bright it is now, 0 to 1; zero between two glints.</param>
internal readonly record struct WaterGlint(Vector2 At, uint Seed, int Runs, float Strength)
{
    public const int BlockColumns = 4;
    public const int BlockRows = 3;
    public const float Seconds = 0.7f;
    public const int FewestRuns = 2;
    public const int MostRuns = 4;
    public const int ShortestRun = 2;
    public const int LongestRun = 5;

    private const float Every = 1.3f;

    /// <summary>Resolves the glint of a block; still water keeps each where it is, at half strength.</summary>
    public static WaterGlint Of(int blockX, int blockY, float tileSize, float time, bool still)
    {
        uint seed = WildGrid.Seed(blockX, blockY, 0x474C4Eu);
        float turn = still ? 0f : (time / Every) + AmbientAnimator.Hash01(seed, 1);
        int pass = (int)MathF.Floor(turn);
        float age = (turn - pass) * Every;
        uint passSeed = seed + ((uint)pass * 2654435761u);
        Vector2 at = new(
            (blockX + AmbientAnimator.Hash01(passSeed, 2)) * BlockColumns * tileSize,
            (blockY + AmbientAnimator.Hash01(passSeed, 3)) * BlockRows * tileSize);
        int runs = FewestRuns + (int)(AmbientAnimator.Hash01(passSeed, 4) * (MostRuns - FewestRuns + 0.999f));
        float strength = still ? 0.5f : age < Seconds ? MathF.Sin(age / Seconds * MathF.PI) : 0f;
        return new WaterGlint(at, passSeed, runs, strength);
    }

    /// <summary>Gets run <paramref name="index"/>: how far it starts from the first, and its length, in art pixels.</summary>
    public (int Column, int Length) Run(int index)
    {
        int length = ShortestRun + (int)(AmbientAnimator.Hash01(this.Seed, 10 + index) * (LongestRun - ShortestRun + 0.999f));
        int column = (int)(AmbientAnimator.Hash01(this.Seed, 30 + index) * 5f) - 2 + index;
        return (column, length);
    }
}
