// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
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
    public async Task Swing_TheOwnerAtTheirOwnChest_DamagesIt()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong owner, Guid character) = home.Enter(2, 4, "stone_axe");
        home.Place(character, 3, 4, StructureKind.WoodChest);

        home.Swing(owner, 3, 4);

        home.IsWhole(3, 4).Should().BeFalse();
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
        home.World.Chunks.Construction.TryGetSiteAt(sx, sy, out _, out _, out _).Should().BeFalse();
    }
}
