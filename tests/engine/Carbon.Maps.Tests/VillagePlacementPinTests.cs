// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Linq;
using System.Text;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Villages;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Hashing;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// What a village places without its signs: where every tile stands, what it is and who owns it. A sign (ADR-152) is added
/// beside the streets and takes nothing from the village, so this number is the same with and without it.
/// </summary>
public sealed class VillagePlacementPinTests
{
    private const ulong Seed = 1337UL;
    private const byte VillageSignKind = 61;

    [Fact]
    public void VillagePlacements_WithoutSigns_MatchTheGoldenFingerprint()
    {
        StructureCatalog structures = TestStructures.Shipped;
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed, structures: structures));
        VillageMaterializer villages = new(world, TestStructures.Villages, structures);
        for (int siteY = -4; siteY <= 4; siteY++)
        {
            for (int siteX = -4; siteX <= 4; siteX++)
            {
                _ = villages.Materialize(siteX, siteY);
            }
        }

        StringBuilder text = new();
        int tiles = 0;
        foreach (((int x, int y), StructureTile tile) in world.Buildings.PlacedStructures.OrderBy(p => p.Key.Y).ThenBy(p => p.Key.X))
        {
            if ((byte)tile.Type == VillageSignKind)
            {
                continue;
            }

            tiles++;
            world.Records.TryGetRecord(x, y, out StructureRecord record).Should().BeTrue("a village owns what it places");
            _ = text.Append(CultureInfo.InvariantCulture, $"{x},{y} {tile.Type} {record.OwnerId}\n");
        }

        (tiles, Fnv1a64.Hash(Encoding.UTF8.GetBytes(text.ToString()))).Should().Be((17689, 1059874469313175312UL));
    }
}
