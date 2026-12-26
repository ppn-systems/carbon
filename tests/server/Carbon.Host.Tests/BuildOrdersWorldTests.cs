// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Every frame a builder orders gets finished, and the builder is told why when it cannot be (prompt 227).</summary>
public sealed class BuildOrdersWorldTests
{
    [Fact]
    public async Task Place_ASecondFrameWhileAtTheFirst_FinishesBothTheNewOneFirst()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong builder, _) = home.EnterWith(4, 4, creative: false, ("wood_hammer", 1), ("wood_log", 20));
        Order(home, builder, 3, 3, StructureKind.WoodWall);
        Order(home, builder, 5, 3, StructureKind.WoodWall);

        home.Pass(3);

        home.IsBuilt(5, 3, StructureKind.WoodWall).Should().BeTrue("the new order goes to the front");
        home.IsFrame(3, 3).Should().BeTrue("the first frame waits its turn");

        home.Pass(3);

        home.IsBuilt(3, 3, StructureKind.WoodWall).Should().BeTrue("a replaced frame is taken up again");
    }

    [Fact]
    public async Task Demolish_TheFrameAtWork_GoesOnWithTheNext()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong builder, _) = home.EnterWith(4, 4, creative: false, ("wood_hammer", 1), ("wood_log", 20));
        Order(home, builder, 3, 3, StructureKind.WoodWall);
        Order(home, builder, 5, 3, StructureKind.WoodWall);
        (int x, int y) = home.Tile(5, 3);

        home.World.TryDemolishStructure(builder, x, y).Status.Should().Be(OpStatus.Ok);
        home.Pass(3);

        home.IsBuilt(3, 3, StructureKind.WoodWall).Should().BeTrue();
    }

    [Fact]
    public async Task Place_TheSamePieceOnAnOpenFrame_TakesUpTheWork()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong owner, Guid ownerId) = home.EnterWith(2, 4, creative: false, ("wood_hammer", 1));
        (ulong guest, Guid guestId) = home.EnterWith(4, 4, creative: false, ("wood_hammer", 1), ("wood_log", 20));
        home.Trust(ownerId, guestId);
        Order(home, owner, 3, 3, StructureKind.WoodWall);

        Order(home, guest, 3, 3, StructureKind.WoodWall);
        home.Pass(3);

        home.IsBuilt(3, 3, StructureKind.WoodWall).Should().BeTrue();
    }

    [Theory]
    [InlineData("peach_blossom", StructureKind.PeachBlossom)]
    [InlineData("kumquat_tree", StructureKind.KumquatTree)]
    [InlineData("bronze_drum", StructureKind.BronzeDrum)]
    [InlineData("star_lantern", StructureKind.StarLantern)]
    [InlineData("lion_head", StructureKind.LionHead)]
    [InlineData("jack_o_lantern", StructureKind.JackOLantern)]
    [InlineData("christmas_tree", StructureKind.ChristmasTree)]
    [InlineData("snowman", StructureKind.Snowman)]
    public async Task Place_ADecorationFromItsKitWithoutAHammer_IsBuilt(string kit, StructureKind type)
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong builder, _) = home.EnterWith(4, 4, creative: false, (kit, 1));
        Order(home, builder, 4, 3, type);

        home.Pass(3);

        home.IsBuilt(4, 3, type).Should().BeTrue();
    }

    [Fact]
    public async Task Place_WithoutTheMaterial_TellsTheBuilderOnce()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong builder, _) = home.EnterWith(4, 4, creative: false, ("wood_hammer", 1));
        Order(home, builder, 3, 3, StructureKind.WoodWall);

        home.Pass(3);

        home.Sink.BuildRefusals.Should().ContainSingle().Which.ConnectionId.Should().Be(builder);
    }

    [Fact]
    public async Task Place_GoingToAnotherFrameAndBack_TellsEachSiteOnce()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong builder, _) = home.EnterWith(4, 4, creative: false, ("wood_hammer", 1));
        Order(home, builder, 3, 3, StructureKind.WoodWall);
        home.Pass(1);
        Order(home, builder, 5, 3, StructureKind.WoodWall);
        home.Pass(1);
        (int x, int y) = home.Tile(5, 3);
        home.World.TryDemolishStructure(builder, x, y).Status.Should().Be(OpStatus.Ok);

        home.Pass(1);

        home.Sink.BuildRefusals.Should().HaveCount(2);
    }

    [Fact]
    public async Task Place_TheDecorationWhoseKitLiesInTheFrame_TakesItUpWithoutAHammer()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong owner, Guid ownerId) = home.EnterWith(2, 4, creative: false, ("snowman", 1));
        (ulong guest, Guid guestId) = home.Enter(4, 4);
        home.Trust(ownerId, guestId);
        (int x, int y) = home.Tile(3, 3);
        home.World.TryPlaceStructure(owner, x, y, StructureKind.Snowman, requireBuildTool: true).Status.Should().Be(OpStatus.Ok);
        home.IsFrame(3, 3).Should().BeTrue();

        home.World.TryPlaceStructure(guest, x, y, StructureKind.Snowman, requireBuildTool: true).Status.Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task Place_AgainWhereAFrameWasTakenAway_TellsThePauseAgain()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong builder, _) = home.EnterWith(4, 4, creative: false, ("wood_hammer", 1));
        Order(home, builder, 3, 3, StructureKind.WoodWall);
        home.Pass(1);
        (int x, int y) = home.Tile(3, 3);
        home.World.TryDemolishStructure(builder, x, y).Status.Should().Be(OpStatus.Ok);

        Order(home, builder, 3, 3, StructureKind.WoodWall);
        home.Pass(1);

        home.Sink.BuildRefusals.Should().HaveCount(2);
    }

    [Fact]
    public async Task ToggleNoRoof_APlayerNearby_SeesItSetAndTakenBack()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong builder, _) = home.Enter(2, 4);
        (ulong onlooker, _) = home.Enter(6, 4);
        (int x, int y) = home.Tile(4, 4);

        home.World.TryToggleNoRoof(builder, x, y, noRoof: true).Status.Should().Be(OpStatus.Ok);
        home.World.StepFixedTick();
        home.World.TryToggleNoRoof(builder, x, y, noRoof: false).Status.Should().Be(OpStatus.Ok);
        home.World.StepFixedTick();

        home.Sink.RoofMarkChanges.Where(c => (c.X, c.Y) == (x, y) && c.Recipients.Contains(onlooker))
            .Select(c => c.NoRoof).Should().Equal(true, false);
    }

    [Fact]
    public async Task ToggleDoor_OnAMarkedTile_KeepsTheMark()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        (ulong owner, Guid ownerId) = home.Enter(2, 4);
        home.Place(ownerId, 3, 3, StructureKind.WoodWall);
        home.Place(ownerId, 3, 5, StructureKind.WoodWall);
        home.Place(ownerId, 3, 4, StructureKind.WoodDoor);
        (int x, int y) = home.Tile(3, 4);
        home.World.TryToggleNoRoof(owner, x, y, noRoof: true).Status.Should().Be(OpStatus.Ok);
        home.World.StepFixedTick();
        int before = home.Sink.RoofMarkChanges.Count;

        home.World.TryToggleDoor(owner, x, y).Status.Should().Be(OpStatus.Ok);
        home.World.StepFixedTick();

        home.Sink.RoofMarkChanges.Skip(before).Where(c => (c.X, c.Y) == (x, y))
            .Should().NotBeEmpty().And.OnlyContain(c => c.NoRoof);
    }

    [Fact]
    public async Task ToggleNoRoof_AStrangerOnTheBareFloorOfAClosedRoom_IsRefused()
    {
        HouseWorld home = await HouseWorld.CreateAsync().ConfigureAwait(true);
        Guid ownerId = Guid.NewGuid();
        for (int i = 3; i <= 5; i++)
        {
            home.Place(ownerId, i, 3, StructureKind.WoodWall);
            home.Place(ownerId, i, 5, StructureKind.WoodWall);
        }

        home.Place(ownerId, 3, 4, StructureKind.WoodWall);
        home.Place(ownerId, 5, 4, StructureKind.WoodWall);
        (ulong stranger, _) = home.Enter(4, 4);
        (int x, int y) = home.Tile(4, 4);

        home.World.TryToggleNoRoof(stranger, x, y, noRoof: true).Status.Should().Be(OpStatus.Forbidden);

        home.World.Chunks.Buildings.Roofs.IsNoRoofAt(x, y).Should().BeFalse();
    }

    private static void Order(HouseWorld home, ulong connection, int dx, int dy, StructureKind type)
    {
        (int x, int y) = home.Tile(dx, dy);
        home.World.TryPlaceStructure(connection, x, y, type).Status.Should().Be(OpStatus.Ok);
    }
}
