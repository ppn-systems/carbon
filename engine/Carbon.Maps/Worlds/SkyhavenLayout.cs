// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Worlds;

/// <summary>
/// Materializes Skyhaven's hand-crafted architecture from <see cref="HandCraftedMapCatalog.Skyhaven"/> and
/// Overworld's return Airship Balloon into <see cref="ChunkWorld2D.Buildings"/> (ADR-050).
/// </summary>
public static class SkyhavenLayout
{
    /// <summary>Materializes every floor, wall, door, building, and pier from <c>skyhaven.json</c>.</summary>
    public static void MaterializeSkyhaven(ChunkWorld2D world, StructureCatalog structures)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(structures);

        IReadOnlyList<HandCraftedStructurePlacement> placements = HandCraftedMapCatalog.Skyhaven.Structures;
        for (int i = 0; i < placements.Count; i++)
        {
            HandCraftedStructurePlacement p = placements[i];
            PlaceStructure(world, structures, p.TileX, p.TileY, p.Type, p.FloorBeneath);
        }
    }

    /// <summary>
    /// Materializes the anchored return Hot-Air Balloon near Overworld spawn on a flat, prop-free 3x3 patch
    /// so cliff edges never slice diagonally across the wooden launch deck.
    /// </summary>
    public static void MaterializeOverworldSpawnBalloon(ChunkWorld2D world, StructureCatalog structures, (int X, int Y) spawnTile)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(structures);

        (int bx, int by) = FindFlatBalloonPad(world, spawnTile);

        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                PlaceStructure(world, structures, bx + dx, by + dy, StructureType.PlankDeck);
            }
        }

        PlaceStructure(world, structures, bx, by, StructureType.AirshipBalloon);
    }

    private static (int X, int Y) FindFlatBalloonPad(ChunkWorld2D world, (int X, int Y) spawnTile)
    {
        for (int radius = 4; radius <= 12; radius++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius)
                    {
                        continue;
                    }

                    int cx = spawnTile.X + dx;
                    int cy = spawnTile.Y + dy;
                    if (IsFlatDryPad(world, cx, cy))
                    {
                        return (cx, cy);
                    }
                }
            }
        }

        return (spawnTile.X + 4, spawnTile.Y);
    }

    private static bool IsFlatDryPad(ChunkWorld2D world, int cx, int cy)
    {
        MapTile center = world.Generator.SampleTile(cx, cy);
        if (center.IsSolid || center.Biome is BiomeType.DeepOcean or BiomeType.ShallowWater or BiomeType.SkyAbyss)
        {
            return false;
        }

        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int tx = cx + dx;
                int ty = cy + dy;
                MapTile t = world.Generator.SampleTile(tx, ty);
                if (t.IsSolid || t.HeightLevel != center.HeightLevel || t.Biome is BiomeType.DeepOcean or BiomeType.ShallowWater or BiomeType.SkyAbyss)
                {
                    return false;
                }

                Chunk2D chunk = world.GetOrCreateChunk(Chunk2D.ToChunkCoord(tx), Chunk2D.ToChunkCoord(ty));
                if (chunk.HasActivePropAt(Chunk2D.ToLocalCoord(tx), Chunk2D.ToLocalCoord(ty)))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static void PlaceStructure(
        ChunkWorld2D world,
        StructureCatalog structures,
        int tileX,
        int tileY,
        StructureType type,
        StructureType? floorBeneath = null)
    {
        if (!structures.TryGet(type, out StructureDefinition def))
        {
            StructureTile fallback = BuildingGrid.CreateBlueprint(type);
            if (!fallback.IsOccupied)
            {
                return;
            }

            world.Buildings.PlaceStructure(tileX, tileY, in fallback);
            if (floorBeneath.HasValue)
            {
                world.Construction.SetRecord(tileX, tileY, new StructureRecord(
                    StructureOwners.Village,
                    0,
                    0,
                    StructureRotation.North,
                    floorBeneath.Value));
            }

            return;
        }

        int width = Math.Max(1, def.Width);
        int height = Math.Max(1, def.Height);
        for (int dy = 0; dy < height; dy++)
        {
            for (int dx = 0; dx < width; dx++)
            {
                int px = tileX + dx;
                int py = tileY + dy;
                StructureTile tile = def.CreateTile();
                if (!tile.IsOccupied)
                {
                    continue;
                }

                StructureType existingFloor = floorBeneath
                    ?? (world.Buildings.TryGetStructure(px, py, out StructureTile existing) && existing.Category == StructureCategory.Floor
                        ? existing.Type
                        : StructureType.None);
                world.Buildings.PlaceStructure(px, py, in tile);
                if (existingFloor != StructureType.None || width > 1 || height > 1)
                {
                    world.Construction.SetRecord(px, py, new StructureRecord(
                        StructureOwners.Village,
                        (byte)dx,
                        (byte)dy,
                        StructureRotation.North,
                        existingFloor));
                }
            }
        }
    }
}
