// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>What the generators build comes from the catalog of the world, never from the shipped one behind its back.</summary>
public sealed class GeneratedStructureCatalogTests
{
    [Fact]
    public void Skyhaven_KindTheCatalogOfTheWorldLacks_IsNotBuilt()
    {
        StructureCatalog without = Without(StructureKind.AirshipBalloon);
        ChunkWorld2D world = new(new SkyhavenGenerator(structures: without));

        SkyhavenLayout.MaterializeSkyhaven(world, without);

        world.Buildings.StructureCount.Should().BePositive();
        world.Buildings.PlacedStructures.Should().NotContain(p => p.Value.Type == StructureKind.AirshipBalloon);
    }

    [Fact]
    public void VillagePalettes_KindTheCatalogOfTheWorldLacks_AreRefused()
    {
        StructureCatalog without = Without(TestStructures.Villages.Palette(default).Wall);

        Action load = () => VillageBuildingCatalog.LoadEmbedded(without);

        load.Should().Throw<InvalidDataException>().WithMessage($"*{TestStructures.Villages.Palette(default).Wall}*");
    }

    private static StructureCatalog Without(StructureKind kind)
    {
        JsonNode root = JsonNode.Parse(VillageStructureCatalogTests.ShippedJson())!;
        JsonArray entries = root["structures"]!.AsArray();
        TestStructures.Shipped.TryGet(kind, out StructureDefinition definition).Should().BeTrue();
        entries.Remove(entries.Single(e => (string?)e!["id"] == definition.Id));
        return StructureCatalog.Parse(root.ToJsonString());
    }
}
