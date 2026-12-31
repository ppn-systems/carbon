// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Whoever stops taking a piece down says so: nobody keeps a bar over a wall nobody works on (prompt 327).</summary>
public sealed class BuilderLeavesTests
{
    [Fact]
    public async Task A_builder_who_dies_ends_the_bar_of_the_others() =>
        await LeavingEndsTheBar((home, builder) =>
        {
            home.World.Players.TryGetByConnection(builder, out PlayerState? state).Should().BeTrue();
            home.World.Death.KillPlayerLocked(state!, 0UL, home.Centre(4, 4), DeathCause.Unknown);
        }).ConfigureAwait(true);

    [Fact]
    public async Task A_builder_who_loses_the_link_ends_the_bar_of_the_others() =>
        await LeavingEndsTheBar((home, builder) =>
        {
            home.World.Players.TryGetByConnection(builder, out PlayerState? state).Should().BeTrue();
            state!.LastCombatDamageTick = home.World.CurrentTick;
            home.World.LeaveWorld(builder).Should().BeTrue();
            state.IsLingering.Should().BeTrue("a fight holds them in the world");
        }).ConfigureAwait(true);

    [Fact]
    public async Task A_builder_who_signs_out_ends_the_bar_of_the_others() =>
        await LeavingEndsTheBar((home, builder) => home.World.LeaveWorld(builder).Should().BeTrue()).ConfigureAwait(true);

    [Fact]
    public async Task A_builder_who_goes_on_a_journey_ends_the_bar_of_the_others() =>
        await LeavingEndsTheBar((home, builder) =>
            home.World.TrySnapshotAndLeaveForTransfer(builder, out CharacterRecord? _, out _, out _).Should().BeTrue()).ConfigureAwait(true);

    [Fact]
    public async Task A_piece_uninstalled_on_bare_ground_takes_its_bar_with_it_while_a_frame_waits()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong builder, Guid owner) = home.EnterWith(4, 4, creative: false, ("wood_hammer", 1));
        home.Place(owner, 3, 3, StructureKind.ForgeAnvil);
        (int x, int y) = home.Tile(3, 3);
        (int frameX, int frameY) = home.Tile(5, 3);
        home.World.TryPlaceStructure(builder, frameX, frameY, StructureKind.WoodWall).Status.Should().Be(OpStatus.Ok);
        home.World.TryDemolishStructure(builder, x, y).Status.Should().Be(OpStatus.Ok);
        home.World.StepFixedTick();
        home.At(3, 3).Should().NotBeNull("the work is not done yet");
        int before = home.Sink.ConstructionChanges.Count;

        home.World.TryUninstallStructure(builder, x, y).Status.Should().Be(OpStatus.Ok);
        home.World.StepFixedTick();

        home.At(3, 3).Should().BeNull();
        home.IsFrame(5, 3).Should().BeTrue("the builder went on to it");
        home.Sink.ConstructionChanges.Skip(before).Should().Contain(
            c => c.TileX == x && c.TileY == y && c.IsDeconstruction && c.Stage == (byte)ConstructionStage.Removed);
    }

    [Fact]
    public async Task With_two_builders_the_bar_stays()
    {
        (HouseWorld home, ulong builder, Guid owner, int x, int y) = await StartedAsync().ConfigureAwait(true);
        (ulong second, Guid guest) = home.EnterWith(3, 4, creative: false, ("wood_hammer", 1));
        home.Trust(owner, guest);
        home.World.TryDemolishStructure(second, x, y).Status.Should().Be(OpStatus.Ok);
        home.World.StepFixedTick();
        int before = home.Sink.ConstructionChanges.Count;

        home.World.LeaveWorld(builder).Should().BeTrue();
        home.World.StepFixedTick();

        home.Sink.ConstructionChanges.Skip(before).Should().NotContain(
            c => c.IsDeconstruction && c.Stage == (byte)ConstructionStage.Removed, "the second builder is still at it");
    }

    [Fact]
    public async Task With_two_builders_the_bar_stays_when_one_goes_to_other_work()
    {
        (HouseWorld home, ulong builder, Guid owner, int x, int y) = await StartedAsync().ConfigureAwait(true);
        (ulong second, Guid guest) = home.EnterWith(3, 4, creative: false, ("wood_hammer", 1));
        home.Trust(owner, guest);
        home.World.TryDemolishStructure(second, x, y).Status.Should().Be(OpStatus.Ok);
        home.Place(owner, 5, 3, StructureKind.WoodWall);
        (int otherX, int otherY) = home.Tile(5, 3);
        int before = home.Sink.ConstructionChanges.Count;

        home.World.TryDemolishStructure(builder, otherX, otherY).Status.Should().Be(OpStatus.Ok);
        home.World.StepFixedTick();

        home.Sink.ConstructionChanges.Skip(before).Should().NotContain(
            c => c.TileX == x && c.TileY == y && c.Stage == (byte)ConstructionStage.Removed, "the second builder is still at it");
    }

    [Fact]
    public async Task A_take_down_begun_again_goes_on_from_where_it_was()
    {
        (HouseWorld home, ulong builder, Guid owner, int x, int y) = await StartedAsync().ConfigureAwait(true);
        float before = home.Sink.ConstructionChanges.Last(c => c.IsDeconstruction).Progress;
        home.World.LeaveWorld(builder).Should().BeTrue();
        home.World.StepFixedTick();
        (ulong again, Guid guest) = home.EnterWith(3, 4, creative: false, ("wood_hammer", 1));
        home.Trust(owner, guest);
        int told = home.Sink.ConstructionChanges.Count;

        home.World.TryDemolishStructure(again, x, y).Status.Should().Be(OpStatus.Ok);
        home.World.StepFixedTick();

        home.Sink.ConstructionChanges.Skip(told).First(c => c.IsDeconstruction).Progress.Should().BeGreaterThan(before);
    }

    // A builder with a wall of their own half taken down, an onlooker beside, and the bar told.
    private static async Task<(HouseWorld Home, ulong Builder, Guid Owner, int X, int Y)> StartedAsync()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong builder, Guid owner) = home.EnterWith(4, 4, creative: false, ("wood_hammer", 1));
        _ = home.Enter(6, 4);
        home.Place(owner, 3, 3, StructureKind.WoodWall);
        (int x, int y) = home.Tile(3, 3);
        home.World.TryDemolishStructure(builder, x, y).Status.Should().Be(OpStatus.Ok);
        for (int tick = 0; tick < 5; tick++)
        {
            home.World.StepFixedTick();
        }

        home.IsBuilt(3, 3, StructureKind.WoodWall).Should().BeTrue("the work is not done yet");
        home.Sink.ConstructionChanges.Should().Contain(c => c.IsDeconstruction && c.Stage == (byte)ConstructionStage.Complete);
        return (home, builder, owner, x, y);
    }

    private static async Task LeavingEndsTheBar(Action<HouseWorld, ulong> leave)
    {
        (HouseWorld home, ulong builder, _, int x, int y) = await StartedAsync().ConfigureAwait(true);
        int before = home.Sink.ConstructionChanges.Count;

        leave(home, builder);
        home.World.StepFixedTick();

        home.Sink.ConstructionChanges.Skip(before).Should().ContainSingle(c => c.TileX == x && c.TileY == y && c.IsDeconstruction)
            .Which.Stage.Should().Be((byte)ConstructionStage.Removed);
    }
}
