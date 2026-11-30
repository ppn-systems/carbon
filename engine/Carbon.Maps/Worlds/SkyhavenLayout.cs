// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Worlds;

/// <summary>
/// Deterministically places Skyhaven's architectural landmarks and Overworld's return Airship Balloon
/// into <see cref="ChunkWorld2D.Buildings"/> so server and client share identical portal/hub geometry (ADR-050).
/// </summary>
public static class SkyhavenLayout
{
    /// <summary>Materializes Skyhaven's plaza, stalls, smithy, perimeter ramparts, and South Balloon Dock.</summary>
    public static void MaterializeSkyhaven(ChunkWorld2D world, StructureCatalog structures)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(structures);

        // 1. Paved central plaza (-5..5, -5..5) and cardinal avenues.
        for (int y = -5; y <= 5; y++)
        {
            for (int x = -5; x <= 5; x++)
            {
                PlaceStructure(world, structures, x, y, StructureType.StoneFloor);
            }
        }

        for (int d = 6; d <= 13; d++)
        {
            for (int w = -1; w <= 1; w++)
            {
                PlaceStructure(world, structures, w, -d, StructureType.StoneFloor);
                PlaceStructure(world, structures, w, d, StructureType.StoneFloor);
                PlaceStructure(world, structures, -d, w, StructureType.StoneFloor);
                PlaceStructure(world, structures, d, w, StructureType.StoneFloor);
            }
        }

        // 2. South Airship Pier (-2..2, 14..22) + guard railings + Airship Balloon at (0, 20).
        for (int y = 14; y <= 22; y++)
        {
            for (int x = -2; x <= 2; x++)
            {
                PlaceStructure(world, structures, x, y, StructureType.PlankDeck);
            }

            if (y <= 21)
            {
                PlaceStructure(world, structures, -2, y, StructureType.WoodFence);
                PlaceStructure(world, structures, 2, y, StructureType.WoodFence);
            }
        }

        PlaceStructure(world, structures, SkyhavenGenerator.BalloonDockTileX, SkyhavenGenerator.BalloonDockTileY, StructureType.AirshipBalloon);

        // 3. Plaza pillars, central hearth campfire, merchant stalls, smithy, and stash.
        PlaceStructure(world, structures, -4, -4, StructureType.RoofPillar);
        PlaceStructure(world, structures, 4, -4, StructureType.RoofPillar);
        PlaceStructure(world, structures, -4, 4, StructureType.RoofPillar);
        PlaceStructure(world, structures, 4, 4, StructureType.RoofPillar);

        PlaceStructure(world, structures, 0, -2, StructureType.Campfire);
        PlaceStructure(world, structures, -4, -1, StructureType.MarketStall);
        PlaceStructure(world, structures, 3, -1, StructureType.MarketStall);
        PlaceStructure(world, structures, -4, 2, StructureType.ForgeAnvil);
        PlaceStructure(world, structures, -3, 2, StructureType.Workbench);
        PlaceStructure(world, structures, 4, 2, StructureType.WoodChest);

        // 4. Perimeter StoneWall ramparts along radius 24..25 with South Gate open for the Airship Pier.
        for (int y = -25; y <= 25; y++)
        {
            for (int x = -25; x <= 25; x++)
            {
                if (y > 0 && Math.Abs(x) <= 2)
                {
                    continue;
                }

                int r2 = (x * x) + (y * y);
                if (r2 is >= 24 * 24 and <= 25 * 25)
                {
                    PlaceStructure(world, structures, x, y, StructureType.StoneWall);
                }
            }
        }
    }

    /// <summary>Materializes the anchored return Hot-Air Balloon near Overworld spawn.</summary>
    public static void MaterializeOverworldSpawnBalloon(ChunkWorld2D world, StructureCatalog structures, (int X, int Y) spawnTile)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(structures);

        int bx = spawnTile.X + 4;
        int by = spawnTile.Y;

        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                PlaceStructure(world, structures, bx + dx, by + dy, StructureType.PlankDeck);
            }
        }

        PlaceStructure(world, structures, bx, by, StructureType.AirshipBalloon);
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
