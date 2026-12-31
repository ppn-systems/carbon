// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Villages;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Primitives.Hashing;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// One number over every structure world generation puts into a world: villages, cave entrances and exits with their
/// crypt chests, Skyhaven and the return balloon. Each tile counts with its state and its ownership record.
/// </summary>
public sealed class PlacedStructureFingerprintTests
{
    private const ulong Seed = 1337UL;

    [Fact]
    public void GeneratedStructures_MatchTheGoldenFingerprint()
    {
        StructureCatalog structures = TestStructures.Shipped;
        StringBuilder text = new();

        ChunkWorld2D overworld = new(new ProceduralWorldGenerator(Seed, structures: structures));
        VillageMaterializer villages = new(overworld, TestStructures.Villages, structures);
        for (int siteY = -4; siteY <= 4; siteY++)
        {
            for (int siteX = -4; siteX <= 4; siteX++)
            {
                _ = villages.Materialize(siteX, siteY);
            }
        }

        Append(text, "villages", overworld);

        ChunkWorld2D surface = new(new ProceduralWorldGenerator(Seed, structures: structures));
        CavernWorldGenerator cavernGenerator = new(Seed, structures: structures);
        ChunkWorld2D caverns = new(cavernGenerator);
        CaveEntranceResolver caves = cavernGenerator.Caves;
        for (int cellY = -3; cellY <= 3; cellY++)
        {
            for (int cellX = -3; cellX <= 3; cellX++)
            {
                CaveEntranceSite site = caves.GetCell(cellX, cellY);
                _ = CavePortalMaterializer.MaterializeSite(surface, structures, in site, StructureKind.CaveEntrance);
                _ = CavePortalMaterializer.MaterializeSite(caverns, structures, in site, StructureKind.CaveExit);
                _ = CavernCryptChestMaterializer.TryMaterialize(caverns, cavernGenerator, structures, in site, null, out _);
            }
        }

        Append(text, "entrances", surface);
        Append(text, "caverns", caverns);

        ChunkWorld2D skyhaven = new(new SkyhavenGenerator(structures: structures));
        SkyhavenLayout.MaterializeSkyhaven(skyhaven, structures);
        Append(text, "skyhaven", skyhaven);

        ChunkWorld2D spawn = new(new ProceduralWorldGenerator(Seed, structures: structures));
        SkyhavenLayout.MaterializeOverworldSpawnBalloon(spawn, structures, spawn.SpawnTile);
        Append(text, "balloon", spawn);

        Fnv1a64.Hash(Encoding.UTF8.GetBytes(text.ToString())).Should().Be(187101488773153517UL);
    }

    private static void Append(StringBuilder text, string name, ChunkWorld2D world)
    {
        List<KeyValuePair<(int X, int Y), StructureTile>> placed =
            [.. world.Buildings.PlacedStructures.OrderBy(p => p.Key.Y).ThenBy(p => p.Key.X)];
        placed.Should().NotBeEmpty(name);

        _ = text.Append(name).Append('\n');
        foreach (((int x, int y), StructureTile tile) in placed)
        {
            _ = text.Append(CultureInfo.InvariantCulture, $"{x},{y} {tile.Type} {tile.Connectivity} {tile.DoorState} {tile.CurrentDurability}");
            if (world.Records.TryGetRecord(x, y, out StructureRecord record))
            {
                _ = text.Append(CultureInfo.InvariantCulture, $" {record.OwnerId} {record.AnchorOffsetX},{record.AnchorOffsetY} {record.Rotation} {record.FloorBeneath}");
            }

            _ = text.Append('\n');
        }
    }
}
