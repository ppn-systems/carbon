// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Sprinklers water the plots around them (ADR-125).</summary>
public sealed partial class FarmingWorldTests
{
    [Theory]
    [InlineData(StructureKind.Sprinkler, 1, 1, true)]
    [InlineData(StructureKind.Sprinkler, 2, 0, false)]
    [InlineData(StructureKind.SteelSprinkler, 2, 2, true)]
    [InlineData(StructureKind.SteelSprinkler, 3, 0, false)]
    public void Sprinkler_WatersThePlotsWithinItsReachOnly(StructureKind kind, int dx, int dy, bool watered)
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithWheat();
        f.Place(Owner, x + dx, y + dy, kind).Should().Be(BuildOutcomeCode.Ok);

        f.Clock.Advance(TimeSpan.FromSeconds(100));

        f.Grown(x, y).Should().Be(watered ? 100 : 0);
        f.Sprinkled(x, y).Should().Be(watered);
    }

    [Fact]
    public void SprinklerBuiltThenDestroyed_GrowsThePlotOnlyWhileItStood()
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithWheat();
        f.Clock.Advance(TimeSpan.FromSeconds(600));
        f.Place(Owner, x + 1, y, StructureKind.Sprinkler).Should().Be(BuildOutcomeCode.Ok);
        f.Grown(x, y).Should().Be(0, "the soil was dry until the sprinkler stood");
        f.Clock.Advance(TimeSpan.FromSeconds(100));

        _ = f.World.DamageStructureFromMonster(x + 1, y, 1_000_000f);
        f.Clock.Advance(TimeSpan.FromSeconds(600));

        f.Grown(x, y).Should().Be(100);
        f.Sprinkled(x, y).Should().BeFalse();
    }

    [Fact]
    public void SprinklerDemolished_KeepsTheGrowthSoFar()
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithWheat();
        f.Place(Owner, x + 1, y, StructureKind.Sprinkler).Should().Be(BuildOutcomeCode.Ok);
        f.Clock.Advance(TimeSpan.FromSeconds(100));

        f.Demolish(x + 1, y);
        f.Clock.Advance(TimeSpan.FromSeconds(600));

        f.Grown(x, y).Should().Be(100);
    }

    [Fact]
    public async Task SprinkledPlot_GrowsAcrossARestartWithNobodyThere()
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithWheat();
        f.Place(Owner, x + 1, y, StructureKind.Sprinkler).Should().Be(BuildOutcomeCode.Ok);
        await f.Restart().ConfigureAwait(true);

        f.Clock.Advance(TimeSpan.FromSeconds(WheatSeconds));

        f.Sprinkled(x, y).Should().BeTrue();
        f.Act(FarmActionKind.Harvest, x, y, Fixture.EmptySlot).Should().Be(OpStatus.Ok);
    }

    [Fact]
    public void Watering_ASprinkledPlot_IsRefusedAndKeepsTheWater()
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithWheat();
        f.Place(Owner, x + 1, y, StructureKind.Sprinkler).Should().Be(BuildOutcomeCode.Ok);

        f.Act(FarmActionKind.Water, x, y, Fixture.CanSlot).Should().Be(OpStatus.Conflict);

        f.State(Owner).Inventory.GetSlot(Fixture.CanSlot).Durability.Should().Be(20f);
    }

    [Fact]
    public void Blueprint_OfASprinkler_WatersNothing()
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithWheat();
        f.State(Owner).Inventory.SetSlot(6, f.Stack("iron_ingot", 2));
        f.State(Owner).Inventory.SetSlot(7, f.Stack("stone_chunk", 4));
        f.State(Owner).Inventory.SetSlot(8, f.Stack("rope", 1));

        f.World.TryPlaceStructure(Owner, x + 1, y, StructureKind.Sprinkler).Status.Should().Be(OpStatus.Ok);
        f.Clock.Advance(TimeSpan.FromSeconds(100));

        f.Grown(x, y).Should().Be(0);
    }

    [Fact]
    public void SprinklerOfAnother_WatersOnlyWhileItsOwnerTrustsThePlotsOwner()
    {
        Fixture f = new();
        (int x, int y) = f.PlotWithWheat();
        f.Place(Other, x + 1, y, StructureKind.Sprinkler).Should().Be(BuildOutcomeCode.Ok);
        f.Clock.Advance(TimeSpan.FromSeconds(100));
        f.Grown(x, y).Should().Be(0, "a stranger's sprinkler");

        f.World.TryUpdateBuildPermission(Other, "Owner", allow: true).Should().Be(OpStatus.Ok);
        f.Clock.Advance(TimeSpan.FromSeconds(100));
        f.Grown(x, y).Should().Be(100);

        f.World.TryUpdateBuildPermission(Other, "Owner", allow: false).Should().Be(OpStatus.Ok);
        f.Clock.Advance(TimeSpan.FromSeconds(100));
        f.Grown(x, y).Should().Be(100);
    }

    [Fact]
    public void Sprinklers_AreLimitedToEightAnOwner()
    {
        Fixture f = new();
        for (int i = 0; i < 8; i++)
        {
            f.Place(Owner, f.StandX - 4 + i, f.StandY + 4, i % 2 == 0 ? StructureKind.Sprinkler : StructureKind.SteelSprinkler)
                .Should().Be(BuildOutcomeCode.Ok);
        }

        f.Place(Owner, f.StandX - 4, f.StandY + 5, StructureKind.Sprinkler).Should().Be(BuildOutcomeCode.PermissionDenied);
        f.Place(Other, f.StandX - 4, f.StandY + 5, StructureKind.Sprinkler).Should().Be(BuildOutcomeCode.Ok);
    }

    [Fact]
    public void Sprinkler_OffFarmSoil_IsRefused()
    {
        Fixture f = new();
        f.SetTile(f.StandX, f.StandY + 4, BiomeKind.BeachSand);

        f.Place(Owner, f.StandX, f.StandY + 4, StructureKind.Sprinkler).Should().Be(BuildOutcomeCode.InsufficientAffordance);
    }

    private sealed partial class Fixture
    {
        public BuildOutcomeCode Place(ulong connection, int x, int y, StructureKind kind) =>
            this.World.PlaceOwnedStructure(_ids[connection], x, y, kind, StructureRotation.North);

        public bool Sprinkled(int x, int y)
        {
            using FarmPlotsChangedEvent packet = new();
            this.World.TryPopulateFarmPlotSync(Owner, Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), 0, packet).Should().BeTrue();
            int i = Enumerable.Range(0, packet.TileXs.Length).Single(n => packet.TileXs[n] == x && packet.TileYs[n] == y);
            return (packet.PlotFlags[i] & FarmPlotsChangedEvent.FlagSprinkled) != 0;
        }
    }
}
