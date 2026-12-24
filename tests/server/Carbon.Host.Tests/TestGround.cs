// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World;
using Carbon.Maps.Hydrology;

namespace Carbon.Host.Tests;

/// <summary>Picks a monster a test can walk up to and fight.</summary>
internal static class TestGround
{
    private const float TileSize = 32f;

    /// <summary>
    /// Whether the monster is of the common rank and no prop or water lies within two tiles of it, so a test hero placed
    /// beside it can stand, follow it in a straight line and fight an ordinary monster.
    /// </summary>
    public static bool IsFightable(AuthoritativeWorld world, in EntitySpawnSnapshot monster)
    {
        if (monster.MonsterRank != 0)
        {
            return false;
        }

        int centerX = (int)MathF.Floor(monster.PositionX / TileSize);
        int centerY = (int)MathF.Floor(monster.PositionY / TileSize);
        for (int y = centerY - 2; y <= centerY + 2; y++)
        {
            for (int x = centerX - 2; x <= centerX + 2; x++)
            {
                if (world.Chunks.TryGetPropAt(x, y, out _) || WaterWading.IsWater(world.Chunks.PeekTileAtWorld(x, y).Biome))
                {
                    return false;
                }
            }
        }

        return true;
    }
}
