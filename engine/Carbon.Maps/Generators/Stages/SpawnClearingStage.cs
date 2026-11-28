// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Data;
using Carbon.Maps.Props;

namespace Carbon.Maps.Generators.Stages;

/// <summary>
/// Keeps a clearing around the world spawn so trees, ores, rocks, and bushes never block new players on arrival.
/// </summary>
public sealed class SpawnClearingStage : IChunkStage
{
    /// <summary>Clearing radius in tiles.</summary>
    public const int Radius = 9;

    private readonly Lazy<(int X, int Y)> _spawn;

    /// <summary>
    /// Gets whether <paramref name="type"/> is classified as loose starter forage (loose stones, fallen branches, dry
    /// bushes).
    /// </summary>
    /// <param name="type">The prop type.</param>
    /// <returns><see langword="true"/> for a loose forage prop type.</returns>
    public static bool IsStarterForage(MapPropType type) =>
        type is MapPropType.LooseStones or MapPropType.FallenBranch or MapPropType.DryBush;

    /// <summary>Gets whether a world tile lies inside the clearing around <paramref name="spawn"/>.</summary>
    /// <param name="spawn">The spawn tile.</param>
    /// <param name="tileX">World tile X.</param>
    /// <param name="tileY">World tile Y.</param>
    /// <returns><see langword="true"/> within <see cref="Radius"/> tiles of the spawn tile.</returns>
    public static bool IsInClearing((int X, int Y) spawn, int tileX, int tileY)
    {
        long dx = (long)tileX - spawn.X;
        long dy = (long)tileY - spawn.Y;
        return (dx * dx) + (dy * dy) <= Radius * Radius;
    }

    /// <summary>Initializes a new instance of the <see cref="SpawnClearingStage"/> class.</summary>
    /// <param name="spawn">The spawn tile, computed lazily once.</param>
    public SpawnClearingStage(Lazy<(int X, int Y)> spawn) => _spawn = spawn ?? throw new ArgumentNullException(nameof(spawn));

    /// <inheritdoc/>
    public void Populate(Chunk2D chunk, ChunkContext context)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        int x0 = context.ChunkX * Chunk2D.Size;
        int y0 = context.ChunkY * Chunk2D.Size;

        // Cheap reject: only the few chunks near the origin can hold the spawn (it is searched outward from 0,0).
        if (Math.Max(Math.Abs(x0), Math.Abs(y0)) > 2400 + Chunk2D.Size)
        {
            return;
        }

        (int sx, int sy) = _spawn.Value;
        if (sx + Radius < x0 || sx - Radius >= x0 + Chunk2D.Size || sy + Radius < y0 || sy - Radius >= y0 + Chunk2D.Size)
        {
            return;
        }

        if (chunk.Props.Count > 0)
        {
            ClearAround(chunk, x0 - sx, y0 - sy);
        }
    }

    // Kept out of Populate: a lambda capturing its locals makes the compiler allocate the closure on entry to
    // Populate, for every chunk, not only the few around the spawn.
    private static void ClearAround(Chunk2D chunk, int offsetX, int offsetY) =>
        _ = chunk.RemoveProps(p =>
        {
            int dx = offsetX + p.LocalTileX;
            int dy = offsetY + p.LocalTileY;
            return (dx * dx) + (dy * dy) <= Radius * Radius;
        });
}
