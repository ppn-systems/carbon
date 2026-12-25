// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Settlements.Buildings;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class RoomReachTests
{
    [Fact]
    public void EveryFreeFloorReachable_BlockedInteriorDoor_CutsOffTheRoomBehind()
    {
        (VillageBuildingShell shell, FloorOccupancy occupancy, RoomReach reach) = TwoRooms();
        bool before = reach.EveryFreeFloorReachable();

        occupancy.Block(4, 2, 1, 1);

        before.Should().BeTrue("the two rooms are joined by a door");
        reach.EveryFreeFloorReachable().Should().BeFalse();
        reach.IsReachable(5, 2).Should().BeFalse();
        reach.IsReachable(shell.InsideEntrance.X, shell.InsideEntrance.Y).Should().BeTrue();
    }

    [Fact]
    public void EveryFreeApronReachable_PieceOnTheWholeApronRow_LeavesNothingCutOff()
    {
        (VillageBuildingShell shell, FloorOccupancy occupancy, RoomReach reach) = TwoRooms();

        occupancy.Block(0, shell.Height - 1, shell.Width, 1);

        reach.EveryFreeApronReachable().Should().BeTrue("the row above is still open at both sides");
        occupancy.Block(0, shell.BodyHeight, 1, 1);
        occupancy.Block(shell.Width - 1, shell.BodyHeight, 1, 1);
        reach.EveryFreeApronReachable().Should().BeFalse("the middle of that row now has no way out");
    }

    // A 9 by 5 body with a wall down the middle, a door in it, and two rows of yard; the entrance falls in the left room.
    private static (VillageBuildingShell Shell, FloorOccupancy Occupancy, RoomReach Reach) TwoRooms()
    {
        VillageBuildingShell shell = new(9, 5, 2, VillageBuildingTemplate.YardCell);
        shell.BuildWalls();
        shell.DrawWall(4, 1, 0, 1, 3);
        shell.CutDoor(4, 2);
        Carbon.Primitives.Random.DeterministicRandom rng = new(1UL);
        shell.PlaceEntrance(ref rng);
        FloorOccupancy occupancy = new(shell);
        return (shell, occupancy, new RoomReach(shell, occupancy));
    }
}
