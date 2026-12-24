// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;
using static Carbon.Host.Tests.DefenceWorldFixture;

namespace Carbon.Host.Tests;

/// <summary>Farm plots broken in a defence battle (ADR-113).</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class FarmingDefenceTests
{
    private const int Grown = 5 * 60;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task APlotBrokenInABattle_KeepsItsCropAndDoesNotGrowUntilItIsRebuilt(bool won)
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        (Guid owner, int x, int y) = await PlantedAsync(f).ConfigureAwait(true);
        await f.EnterDistantGuardAsync(owner).ConfigureAwait(true);
        f.Blow();

        f.Break(x, y);
        f.Clock.Now = f.Clock.Now.AddMinutes(10);

        Sync(f, x, y).Removed.Should().BeTrue("the plot is in ruins");
        f.World.TryFarmAction(Conn, FarmActionKind.Harvest, x, y).Should().Be(OpStatus.NotFound);
        if (won)
        {
            f.Win();
        }
        else
        {
            f.Break(f.Post.X, f.Post.Y);
            f.Step(TickRate);
        }

        f.World.Defence.Battles.Should().BeEmpty();
        Sync(f, x, y).Should().Be((CropKind.Wheat, Grown, false));
        f.Clock.Now = f.Clock.Now.AddSeconds(10);
        Sync(f, x, y).Grown.Should().Be(Grown + 10, "the water lasts 30 minutes from when it was poured");
    }

    [Fact]
    public async Task APlotInRuins_WhenTheServerStops_KeepsItsCropAndDidNotGrow()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        (Guid owner, int x, int y) = await PlantedAsync(f).ConfigureAwait(true);
        f.Blow();
        f.Break(x, y);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        f.Clock.Now = f.Clock.Now.AddMinutes(10);

        await f.RestartAsync().ConfigureAwait(true);
        f.Reenter(Conn, bag);

        Sync(f, x, y).Should().Be((CropKind.Wheat, Grown, false));
    }

    [Fact]
    public async Task APlotWhoseTileIsTaken_LosesItsCropWithTheRuin()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        (Guid owner, int x, int y) = await PlantedAsync(f).ConfigureAwait(true);
        await f.EnterDistantGuardAsync(owner).ConfigureAwait(true);
        f.Blow();
        f.Break(x, y);
        f.World.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodWall);

        f.Win();

        using FarmPlotSync packet = new();
        f.World.TryPopulateFarmPlotSync(Conn, Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), 0, packet)
            .Should().BeFalse("the chunk holds no plot");
    }

    [Fact]
    public async Task APlotInRuins_StillCountsTowardTheLimitOfSixtyFour()
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        (Guid owner, int x, int y) = await PlantedAsync(f).ConfigureAwait(true);
        // Natural obstacles are skipped until the other 63 stand.
        int placed = 0;
        for (int i = 0; placed < 63 && i < 1_000; i++)
        {
            BuildOutcomeCode code = f.World.PlaceOwnedStructure(
                owner, f.SpawnX - 12 + (i % 24), f.SpawnY + 4 + (i / 24), StructureKind.FarmPlot, StructureRotation.North);
            placed += code == BuildOutcomeCode.Ok ? 1 : 0;
        }

        placed.Should().Be(63);

        (int nx, int ny) = (f.SpawnX, f.SpawnY - 2);
        f.World.Chunks.SetTileAtWorld(nx, ny, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
        f.World.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
        state!.Inventory.SetSlot(3, new ItemSlot(f.Economy.Items.ResolveId("wood_log"), 10));
        f.Blow();
        f.Break(x, y);

        f.World.TryPlaceStructure(Conn, nx, ny, StructureKind.FarmPlot).Status.Should().NotBe(OpStatus.Ok);
    }

    [Theory]
    [InlineData("none", Grown)]
    [InlineData("own", 3 * Grown)]
    [InlineData("trusted", 3 * Grown)]
    [InlineData("stranger", Grown)]
    public async Task ASprinklerRebuiltAtBoot_LosesOnlyTheTimeNoOtherServedThePlot(string second, int grown)
    {
        using DefenceWorldFixture f = await CreateAsync().ConfigureAwait(true);
        Guid owner = await f.EnterWithPostAsync().ConfigureAwait(true);
        (int x, int y) = (f.SpawnX, f.SpawnY + 2);
        for (int dx = -1; dx <= 1; dx++)
        {
            f.World.Chunks.SetTileAtWorld(x + dx, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
        }

        f.Place(owner, x, y, StructureKind.FarmPlot);
        f.World.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
        InventoryContainer bag = state!.Inventory;
        bag.SetSlot(1, new ItemSlot(f.Economy.Items.ResolveId("wheat_seed"), 1));
        _ = f.World.TrySelectHotbarSlot(Conn, 1);
        f.World.TryFarmAction(Conn, FarmActionKind.Plant, x, y).Should().Be(OpStatus.Ok);
        _ = f.World.TrySelectHotbarSlot(Conn, 0);
        f.Place(owner, x - 1, y, StructureKind.Sprinkler);
        Guid other = second == "own" ? owner : Guid.NewGuid();
        if (second != "none")
        {
            f.Place(other, x + 1, y, StructureKind.Sprinkler);
        }

        (ulong, ulong)[] grants = second == "trusted" ? [(StructureOwners.OwnerIdOf(other), StructureOwners.OwnerIdOf(owner))] : [];
        f.World.LoadBuildPermissions(grants);
        f.Clock.Now = f.Clock.Now.AddSeconds(Grown);
        f.Blow();
        f.Break(x - 1, y);
        f.Clock.Now = f.Clock.Now.AddSeconds(2 * Grown);

        await f.RestartAsync().ConfigureAwait(true);
        f.World.LoadBuildPermissions(grants);
        f.Reenter(Conn, bag);

        Sync(f, x, y).Grown.Should().Be(grown);
    }

    // A wheat plot in the post's plot, watered and five minutes grown.
    private static async Task<(Guid Owner, int X, int Y)> PlantedAsync(DefenceWorldFixture f)
    {
        Guid owner = await f.EnterWithPostAsync().ConfigureAwait(false);
        (int x, int y) = (f.SpawnX, f.SpawnY + 2);
        f.World.Chunks.SetTileAtWorld(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
        f.Place(owner, x, y, StructureKind.FarmPlot);

        f.World.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
        InventoryContainer bag = state!.Inventory;
        bag.SetSlot(1, new ItemSlot(f.Economy.Items.ResolveId("wheat_seed"), 1));
        bag.SetSlot(2, new ItemSlot(f.Economy.Items.ResolveId("watering_can"), 1) with { InstanceId = 7UL, Durability = 20f });
        _ = f.World.TrySelectHotbarSlot(Conn, 1);
        f.World.TryFarmAction(Conn, FarmActionKind.Plant, x, y).Should().Be(OpStatus.Ok);
        _ = f.World.TrySelectHotbarSlot(Conn, 2);
        f.World.TryFarmAction(Conn, FarmActionKind.Water, x, y).Should().Be(OpStatus.Ok);
        _ = f.World.TrySelectHotbarSlot(Conn, 0);
        f.Clock.Now = f.Clock.Now.AddSeconds(Grown);
        return (owner, x, y);
    }

    private static (CropKind Crop, int Grown, bool Removed) Sync(DefenceWorldFixture f, int x, int y)
    {
        using FarmPlotSync packet = new();
        f.World.TryPopulateFarmPlotSync(Conn, Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), 0, packet).Should().BeTrue();
        int i = Enumerable.Range(0, packet.TileXs.Length).Single(n => packet.TileXs[n] == x && packet.TileYs[n] == y);
        return ((CropKind)packet.Crops[i], packet.GrownSeconds[i], (packet.PlotFlags[i] & FarmPlotSync.FlagRemoved) != 0);
    }
}
