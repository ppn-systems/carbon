// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Maps.Tower;

/// <summary>
/// The places of an arena of <see cref="TowerArenaLayout.ArenaSize"/> tiles, for tower and rift alike, as tiles from its
/// top left walkable tile: where players come in, the rows a wave is raised in and where a boss stands (ADR-134).
/// </summary>
public static class ArenaPlaces
{
    /// <summary>How near to anybody a boss is not born, in tiles, while it has a choice.</summary>
    public const float BossClearanceTiles = 4f;

    private const int PerRow = 5;

    /// <summary>Gets the tile players come in at: the south side.</summary>
    public static (int X, int Y) Entry => (TowerArenaLayout.ArenaSize / 2, TowerArenaLayout.ArenaSize - 3);

    // Ordered by preference. The first is in sight of the entry at the lean of the camera, head and feet.
    private static ReadOnlySpan<int> BossColumns => [10, 10, 5, 15];

    private static ReadOnlySpan<int> BossRows => [13, 7, 10, 10];

    /// <summary>Gets how many places a boss can take.</summary>
    public static int BossPlaceCount => BossColumns.Length;

    /// <summary>Gets one place of a boss, by preference.</summary>
    public static (int X, int Y) BossPlace(int index) => (BossColumns[index], BossRows[index]);

    /// <summary>Gets the tile of spawn point <paramref name="ordinal"/>: rows across the north half.</summary>
    public static (int X, int Y) SpawnPoint(int ordinal)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ordinal);
        int column = ordinal % PerRow;
        int row = ordinal / PerRow % 3;
        return (2 + (column * 4), 2 + (row * 3));
    }

    /// <summary>
    /// Gets the place a boss takes: the first that is at least <see cref="BossClearanceTiles"/> from everybody, else the
    /// one farthest from the nearest of them.
    /// </summary>
    /// <param name="everybody">Where the people in the arena are, in tiles from its top left walkable tile.</param>
    public static (int X, int Y) BossTile(ReadOnlySpan<Vector2> everybody)
    {
        int best = 0;
        float bestNearest = -1f;
        for (int place = 0; place < BossPlaceCount; place++)
        {
            (int x, int y) = BossPlace(place);
            Vector2 centre = new(x + 0.5f, y + 0.5f);
            float nearest = float.MaxValue;
            for (int i = 0; i < everybody.Length; i++)
            {
                nearest = MathF.Min(nearest, Vector2.Distance(centre, everybody[i]));
            }

            if (nearest >= BossClearanceTiles)
            {
                return (x, y);
            }

            if (nearest > bestNearest)
            {
                (best, bestNearest) = (place, nearest);
            }
        }

        return BossPlace(best);
    }
}
