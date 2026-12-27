// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-136: what a player builds stays theirs.</summary>
public sealed class BuildingRightsWorldTests
{
    [Fact]
    public async Task Swing_AStrangerOutsideAClosedHouseAtTheChest_LeavesItStanding()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        Guid owner = Guid.NewGuid();
        for (int x = 2; x <= 6; x++)
        {
            home.Place(owner, x, 2, StructureKind.WoodWall);
            home.Place(owner, x, 6, StructureKind.WoodWall);
        }

        for (int y = 3; y <= 5; y++)
        {
            home.Place(owner, 2, y, StructureKind.WoodWall);
            home.Place(owner, 6, y, StructureKind.WoodWall);
        }

        home.Place(owner, 3, 4, StructureKind.WoodChest);
        (ulong stranger, _) = home.Enter(1, 4, "stone_axe");

        home.Swing(stranger, 3, 4);
        home.Swing(stranger, 3, 4);

        home.IsWhole(3, 4).Should().BeTrue("the wall stands between the axe and the chest");
    }

    [Fact]
    public async Task Swing_AStrangerAtAChestInTheOpen_LeavesItWholeAndTellsOnlyThem()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        home.Place(Guid.NewGuid(), 3, 4, StructureKind.WoodChest);
        (ulong stranger, _) = home.Enter(2, 4, "stone_axe");
        (ulong onlooker, _) = home.Enter(4, 4);
        (int x, int y) = home.Tile(3, 4);
        int before = home.Sink.StructureChanges.Count;

        home.Swing(stranger, 3, 4);
        home.Swing(stranger, 3, 4);

        home.IsWhole(3, 4).Should().BeTrue();
        int[] told = [.. Enumerable.Range(before, home.Sink.StructureChanges.Count - before)
            .Where(i => (home.Sink.StructureChanges[i].TileX, home.Sink.StructureChanges[i].TileY) == (x, y))];
        told.Should().HaveCount(2, "every refused blow answers");
        foreach (int i in told)
        {
            home.Sink.StructureChanges[i].StructureType.Should().Be((byte)StructureKind.WoodChest);
            home.Sink.StructureChangeRecipients[i].Should().Equal(stranger).And.NotContain(onlooker);
        }
    }

    [Fact]
    public async Task Swing_AWalledInPlayerAtTheStrangersWall_BreaksIt()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        Guid jailer = Guid.NewGuid();
        for (int i = 3; i <= 5; i++)
        {
            home.Place(jailer, i, 3, StructureKind.WoodWall);
            home.Place(jailer, i, 5, StructureKind.WoodWall);
        }

        home.Place(jailer, 3, 4, StructureKind.WoodWall);
        home.Place(jailer, 5, 4, StructureKind.WoodWall);
        (ulong prisoner, _) = home.Enter(4, 4, "stone_axe");

        home.Swing(prisoner, 4, 3);

        home.IsWhole(4, 3).Should().BeFalse("the wall holds them in");
    }

    [Fact]
    public async Task Swing_TheOwnerAtTheirChestThroughTheirWall_LeavesItWhole()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong owner, Guid character) = home.Enter(1, 4, "stone_axe");
        home.Place(character, 2, 4, StructureKind.WoodWall);
        home.Place(character, 3, 4, StructureKind.WoodChest);

        home.Swing(owner, 3, 4);

        home.IsWhole(3, 4).Should().BeTrue("a blow needs sight, the owner's too");
    }

    [Fact]
    public async Task Swing_TheOwnerAtTheirOwnChest_DamagesIt()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong owner, Guid character) = home.Enter(2, 4, "stone_axe");
        home.Place(character, 3, 4, StructureKind.WoodChest);

        home.Swing(owner, 3, 4);

        home.IsWhole(3, 4).Should().BeFalse();
    }

    [Fact]
    public async Task Upgrade_AGuestsStoneWallOverTheHostsWall_StaysTheHosts()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong host, Guid hostId) = home.Enter(2, 4);
        (ulong guest, Guid guestId) = home.Enter(4, 4);
        home.Place(hostId, 3, 4, StructureKind.WoodWall);
        home.Trust(hostId, guestId);

        home.Place(guestId, 3, 4, StructureKind.StoneWall);
        home.RecordAt(3, 4).OwnerId.Should().Be(StructureOwners.OwnerIdOf(hostId));
        home.World.TryShareWithCharacter(host, guestId, allow: false).Should().Be(OpStatus.Ok);
        (int x, int y) = home.Tile(3, 4);

        home.World.TryDemolishStructure(guest, x, y).Status.Should().Be(OpStatus.Forbidden);
        home.World.TryDemolishStructure(host, x, y).Status.Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task Floor_AStrangersTorchOnIt_IsRefused()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        home.Place(Guid.NewGuid(), 3, 4, StructureKind.WoodFloor);

        home.TryPlace(Guid.NewGuid(), 3, 4, StructureKind.StandingTorch).Should().Be(BuildOutcomeCode.PermissionDenied);

        home.At(3, 4)!.Value.Type.Should().Be(StructureKind.WoodFloor);
    }

    [Fact]
    public async Task Floor_AGuestsTorchTakenAway_StaysTheOwners()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        Guid hostId = Guid.NewGuid();
        (ulong guest, Guid guestId) = home.Enter(2, 4);
        home.Place(hostId, 3, 4, StructureKind.WoodFloor);
        home.Trust(hostId, guestId);
        home.Place(guestId, 3, 4, StructureKind.StandingTorch);
        (int x, int y) = home.Tile(3, 4);
        home.RecordAt(3, 4).FloorOwnerId.Should().Be(StructureOwners.OwnerIdOf(hostId));

        home.World.TryUninstallStructure(guest, x, y).Status.Should().Be(OpStatus.Ok);

        home.At(3, 4)!.Value.Type.Should().Be(StructureKind.WoodFloor);
        home.RecordAt(3, 4).OwnerId.Should().Be(StructureOwners.OwnerIdOf(hostId));
    }

    [Fact]
    public async Task Demolish_AnOperatorInCreativeMode_ClearsAStrangersWallAndSite()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong stranger, _) = home.Enter(2, 7);
        home.Place(Guid.NewGuid(), 3, 4, StructureKind.WoodWall);
        (ulong builder, _) = home.Enter(5, 6);
        (int sx, int sy) = home.Tile(5, 4);
        home.World.TryPlaceStructure(builder, sx, sy, StructureKind.WoodWall).Status.Should().Be(OpStatus.Ok);
        (ulong op, _) = home.Enter(4, 5, creative: true);
        (int wx, int wy) = home.Tile(3, 4);

        home.World.TryDemolishStructure(stranger, wx, wy).Status.Should().NotBe(OpStatus.Ok);
        home.World.TryDemolishStructure(op, wx, wy).Status.Should().Be(OpStatus.Ok);
        home.World.TryDemolishStructure(op, sx, sy).Status.Should().Be(OpStatus.Ok);

        home.At(3, 4).Should().BeNull();
        home.World.Chunks.SiteBook.TryGetSiteAt(sx, sy, out _, out _, out _).Should().BeFalse();
    }
}
