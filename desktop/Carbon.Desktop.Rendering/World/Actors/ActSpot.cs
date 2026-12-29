// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>What stands where an act reaches.</summary>
internal static class ActSpot
{
    /// <summary>Gets whether a chest stands within two tiles of <paramref name="from"/> along <paramref name="aim"/>.</summary>
    public static bool IsChest(ChunkWorld2D world, Vector2 from, Vector2 aim)
    {
        if (aim.LengthSquared() <= 1e-4f)
        {
            return false;
        }

        float size = world.TileSize;
        Vector2 step = Vector2.Normalize(aim) * size;
        for (int i = 1; i <= 2; i++)
        {
            Vector2 at = from + (step * i);
            if (world.Buildings.TryGetStructure((int)MathF.Floor(at.X / size), (int)MathF.Floor(at.Y / size), out StructureTile tile) &&
                tile.IsOccupied)
            {
                return tile.Type is StructureKind.WoodChest or StructureKind.CryptChest or StructureKind.MinerCache or StructureKind.OldChest or StructureKind.SeaChest;
            }
        }

        return false;
    }
}
