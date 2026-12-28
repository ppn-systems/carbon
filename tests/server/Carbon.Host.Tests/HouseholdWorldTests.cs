// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-204: the owner's heroes are one owner for what is built, planted and locked; a guest is a stranger.</summary>
public sealed class HouseholdWorldTests
{
    public enum Keeper
    {
        SecondHero,
        Guest,
    }

    [Theory]
    [InlineData(Keeper.SecondHero, OpStatus.Ok)]
    [InlineData(Keeper.Guest, OpStatus.Forbidden)]
    public async Task Chest_OfTheFirstHero_OpensForTheSecondAndNotForAGuest(Keeper who, OpStatus expected)
    {
        (HouseWorld home, Guid first, ulong visitor) = await HomeAsync(who).ConfigureAwait(true);
        home.Place(first, 3, 4, StructureKind.WoodChest);
        (int x, int y) = home.Tile(3, 4);

        OpStatus status = await RunAsync(home, home.World.Storage.SubmitChestOpenAsync(visitor, x, y, true)).ConfigureAwait(true);

        status.Should().Be(expected);
    }

    [Theory]
    [InlineData(Keeper.SecondHero, DoorState.Open)]
    [InlineData(Keeper.Guest, DoorState.Closed)]
    public async Task Door_OfTheFirstHero_SwingsOpenForTheSecondAndNotForAGuest(Keeper who, DoorState expected)
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (Guid first, Guid second) = TwoHeroes(home);
        home.Place(first, 3, 3, StructureKind.WoodWall);
        home.Place(first, 3, 5, StructureKind.WoodWall);
        home.Place(first, 3, 4, StructureKind.WoodDoor);
        _ = home.EnterAs(who == Keeper.SecondHero ? second : Guid.NewGuid(), 4, 4, creative: false);

        home.Pass(1);

        home.At(3, 4)!.Value.DoorState.Should().Be(expected);
    }

    [Theory]
    [InlineData(Keeper.SecondHero, OpStatus.Ok)]
    [InlineData(Keeper.Guest, OpStatus.Forbidden)]
    public async Task Furnace_OfTheFirstHero_ServesTheSecondAndNotAGuest(Keeper who, OpStatus expected)
    {
        (HouseWorld home, Guid first, ulong visitor) = await HomeAsync(who).ConfigureAwait(true);
        home.Place(first, 3, 4, StructureKind.Furnace);
        (int x, int y) = home.Tile(3, 4);

        OpStatus status = await RunAsync(home, home.World.Smelting.SubmitFurnaceOpenAsync(visitor, x, y, open: true)).ConfigureAwait(true);

        status.Should().Be(expected);
    }

    [Theory]
    [InlineData(Keeper.SecondHero, OpStatus.Ok)]
    [InlineData(Keeper.Guest, OpStatus.Forbidden)]
    public async Task Base_OfTheFirstHero_IsTakenDownByTheSecondAndNotByAGuest(Keeper who, OpStatus expected)
    {
        (HouseWorld home, Guid first, ulong visitor) = await HomeAsync(who).ConfigureAwait(true);
        home.Place(first, 3, 4, StructureKind.WoodWall);
        (int x, int y) = home.Tile(3, 4);

        home.World.TryDemolishStructure(visitor, x, y).Status.Should().Be(expected);
    }

    [Fact]
    public async Task Chest_OfTheSecondHero_IsTheFirstHerosToo()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (Guid first, Guid secondHero) = TwoHeroes(home);
        (ulong owner, _) = home.EnterAs(first, 2, 4, creative: false);
        (ulong second, _) = home.EnterAs(secondHero, 4, 4, creative: true);
        (int x, int y) = home.Tile(3, 4);
        home.World.TryPlaceStructure(second, x, y, StructureKind.WoodChest).Status.Should().Be(OpStatus.Ok);

        OpStatus status = await RunAsync(home, home.World.Storage.SubmitChestOpenAsync(owner, x, y, true)).ConfigureAwait(true);

        status.Should().Be(OpStatus.Ok);
    }

    // The visitor stands beside what the first hero owns.
    private static async Task<(HouseWorld Home, Guid First, ulong Visitor)> HomeAsync(Keeper who)
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (Guid first, Guid second) = TwoHeroes(home);
        (ulong visitor, _) = home.EnterAs(who == Keeper.SecondHero ? second : Guid.NewGuid(), 4, 4, creative: false);
        return (home, first, visitor);
    }

    private static (Guid First, Guid Second) TwoHeroes(HouseWorld home)
    {
        (Guid first, Guid second) = (Guid.NewGuid(), Guid.NewGuid());
        home.World.Shared.Household.Join(first);
        home.World.Shared.Household.Join(second);
        return (first, second);
    }

    private static async Task<OpStatus> RunAsync(HouseWorld home, ValueTask<WorldMutationOutcome> pending)
    {
        Task<WorldMutationOutcome> task = pending.AsTask();
        for (int tick = 0; tick < 5 && !task.IsCompleted; tick++)
        {
            home.World.StepFixedTick();
        }

        return (await task.ConfigureAwait(true)).Status;
    }
}
