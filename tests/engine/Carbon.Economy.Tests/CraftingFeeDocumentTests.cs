// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Economy.Config;
using Carbon.Economy.Vendor;
using Carbon.Items.Crafting;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Progression.Actors;
using Carbon.Testing;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

public sealed class CraftingFeeDocumentTests
{
    [Theory]
    [InlineData("{ \"forge\": -1 }")]
    [InlineData("{ \"outputValueRateBps\": 10001 }")]
    [InlineData("{ \"forgeFee\": 2 }")]
    [InlineData("not json")]
    public void LoadFromJson_BadDocument_Throws(string json)
    {
        Action load = () => CraftingFeeConfig.LoadFromJson(json);

        load.Should().Throw<InvalidDataException>().WithMessage("crafting_fees.json*");
    }

    [Fact]
    public void EconomyLoad_FeeBlockLeftInEconomyJson_Throws()
    {
        string old = ShippedConfig.Read("economy.json").Replace("\"version\"", "\"craftingFees\": { \"forge\": 9 }, \"version\"", StringComparison.Ordinal);

        Action load = () => EconomyConfig.LoadFromJson(old);

        load.Should().Throw<InvalidDataException>("a server that tuned its fees must move them to crafting_fees.json (ADR-115)");
    }

    [Theory]
    [InlineData(CraftingStation.Workbench, StructureKind.Workbench)]
    [InlineData(CraftingStation.Forge, StructureKind.ForgeAnvil)]
    [InlineData(CraftingStation.Stove, StructureKind.Campfire)]
    [InlineData(CraftingStation.Stove, StructureKind.CookingPot)]
    [InlineData(CraftingStation.Alchemy, StructureKind.AlchemyBench)]
    public void IsAvailable_StationBuilt_IsReachedUpToFiveTiles(CraftingStation station, StructureKind built)
    {
        ChunkWorld2D world = Flat();
        world.Buildings.ForcePlaceStructure(5, 0, built);
        Vector2 origin = new(16f, 16f);

        CraftingVenueRule.IsAvailable(station, world.Hand, origin, static (_, _, _) => false).Should().BeTrue();
        CraftingVenueRule.IsAvailable(station, world.Hand, new Vector2(-16f, 16f), static (_, _, _) => false).Should().BeFalse();
    }

    [Theory]
    [InlineData(CraftingStation.Forge, NpcCapabilities.ForgeArtisan)]
    [InlineData(CraftingStation.Alchemy, NpcCapabilities.Shrine)]
    public void IsAvailable_StationNpcInReach_Serves(CraftingStation station, NpcCapabilities serving)
    {
        ChunkWorld2D world = Flat();

        CraftingVenueRule.IsAvailable(station, world.Hand, Vector2.Zero, (_, radiusSquared, asked) =>
            asked == serving && radiusSquared == InteractionReach.TalkPx * InteractionReach.TalkPx).Should().BeTrue();
        CraftingVenueRule.IsAvailable(station, world.Hand, Vector2.Zero, static (_, _, _) => false).Should().BeFalse();
    }

    [Fact]
    public void IsAvailable_HandAndFurnace_NeedNothingAndNeverServe()
    {
        ChunkWorld2D world = Flat();

        CraftingVenueRule.IsAvailable(CraftingStation.None, world.Hand, Vector2.Zero, static (_, _, _) => false).Should().BeTrue();
        CraftingVenueRule.IsAvailable(CraftingStation.Furnace, world.Hand, Vector2.Zero, static (_, _, _) => true).Should().BeFalse();
    }

    // Level, open ground round the origin: nothing stands between a hand and what is built there.
    private static ChunkWorld2D Flat()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(42UL), tileSize: 32f);
        for (int y = -2; y <= 2; y++)
        {
            for (int x = -2; x <= 6; x++)
            {
                world.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0, 0));
            }
        }

        return world;
    }
}
