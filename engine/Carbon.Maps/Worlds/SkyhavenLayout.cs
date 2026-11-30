// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Worlds;

/// <summary>
/// Deterministically places Skyhaven's architectural landmarks and Overworld's return Airship Balloon
/// into <see cref="ChunkWorld2D.Buildings"/> so server and client share identical portal/hub geometry (ADR-050).
/// </summary>
public static class SkyhavenLayout
{
    /// <summary>Materializes Skyhaven's grand plaza, crescent bridges, stalls, smithy, ramparts, and South Airship Pier.</summary>
    public static void MaterializeSkyhaven(ChunkWorld2D world, StructureCatalog structures)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(structures);

        // 1. Paved Royal Plaza (-6..6, -6..6) and 3-wide Cardinal Avenues out to the Citadel Gates.
        for (int y = -6; y <= 6; y++)
        {
            for (int x = -6; x <= 6; x++)
            {
                PlaceStructure(world, structures, x, y, StructureType.StoneFloor);
            }
        }

        for (int d = 7; d <= 31; d++)
        {
            for (int w = -1; w <= 1; w++)
            {
                PlaceStructure(world, structures, w, -d, StructureType.StoneFloor);
                PlaceStructure(world, structures, w, d, StructureType.StoneFloor);
                PlaceStructure(world, structures, -d, w, StructureType.StoneFloor);
                PlaceStructure(world, structures, d, w, StructureType.StoneFloor);
            }
        }

        // 2. Wooden bridges crossing the Northern Jade Crescent Ponds.
        for (int y = -15; y <= -12; y++)
        {
            PlaceStructure(world, structures, -7, y, StructureType.WoodBridge);
            PlaceStructure(world, structures, -6, y, StructureType.WoodBridge);
            PlaceStructure(world, structures, 6, y, StructureType.WoodBridge);
            PlaceStructure(world, structures, 7, y, StructureType.WoodBridge);
        }

        // 3. Clean 5-wide South Airship Pier (-2..2, 32..43) — flush PlankDeck with corner lanterns & AirshipBalloon at (0, 39).
        for (int y = 32; y <= 43; y++)
        {
            for (int x = -2; x <= 2; x++)
            {
                PlaceStructure(world, structures, x, y, StructureType.PlankDeck);
            }

            if (y is >= 33 and <= 42)
            {
                PlaceStructure(world, structures, -2, y, StructureType.WoodFence);
                PlaceStructure(world, structures, 2, y, StructureType.WoodFence);
            }
        }

        PlaceStructure(world, structures, -1, 33, StructureType.Campfire);
        PlaceStructure(world, structures, 1, 33, StructureType.Campfire);
        PlaceStructure(world, structures, -2, 43, StructureType.RoofPillar);
        PlaceStructure(world, structures, 2, 43, StructureType.RoofPillar);
        PlaceStructure(world, structures, SkyhavenGenerator.BalloonDockTileX, SkyhavenGenerator.BalloonDockTileY, StructureType.AirshipBalloon);

        // 4. Plaza pillars, central hearth campfire, merchant stalls, smithy, and stash.
        PlaceStructure(world, structures, -5, -5, StructureType.RoofPillar);
        PlaceStructure(world, structures, 5, -5, StructureType.RoofPillar);
        PlaceStructure(world, structures, -5, 5, StructureType.RoofPillar);
        PlaceStructure(world, structures, 5, 5, StructureType.RoofPillar);

        PlaceStructure(world, structures, 0, -2, StructureType.Campfire);
        PlaceStructure(world, structures, -5, -2, StructureType.MarketStall);
        PlaceStructure(world, structures, 4, -2, StructureType.MarketStall);
        PlaceStructure(world, structures, -5, 3, StructureType.ForgeAnvil);
        PlaceStructure(world, structures, -4, 3, StructureType.Workbench);
        PlaceStructure(world, structures, 5, 3, StructureType.WoodChest);

        // 5. Citadel StoneWall ramparts around radius 34..35 with 4 wide Cardinal Gates.
        for (int y = -35; y <= 35; y++)
        {
            for (int x = -35; x <= 35; x++)
            {
                if (Math.Abs(x) <= 2 || Math.Abs(y) <= 2)
                {
                    continue;
                }

                int r2 = (x * x) + (y * y);
                if (r2 is >= 34 * 34 and <= 35 * 35)
                {
                    PlaceStructure(world, structures, x, y, StructureType.StoneWall);
                }
            }
        }
    }

    /// <summary>
    /// Materializes the anchored return Hot-Air Balloon near Overworld spawn on a flat 3x3 patch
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
        StructureType type)
    {
        StructureTile tile = structures.TryGet(type, out StructureDefinition def)
            ? def.CreateTile()
            : BuildingGrid.CreateBlueprint(type);
        world.Buildings.PlaceStructure(tileX, tileY, in tile);
    }
}
