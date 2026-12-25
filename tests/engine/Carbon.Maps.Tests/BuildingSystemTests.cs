// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class BuildingSystemTests
{
    [Fact]
    public void BuildingFoundation_RatesWaterSandAndLand()
    {
        // 1. Water bodies have zero load-bearing affordance
        Assert.Equal(TerrainAffordance.None, BuildingFoundation.GetAffordance(BiomeKind.DeepOcean));
        Assert.Equal(TerrainAffordance.None, BuildingFoundation.GetAffordance(BiomeKind.ShallowWater));

        // 2. Sand/swamp biomes have medium affordance
        Assert.Equal(TerrainAffordance.Medium, BuildingFoundation.GetAffordance(BiomeKind.DuneDesert));
        Assert.Equal(TerrainAffordance.Medium, BuildingFoundation.GetAffordance(BiomeKind.MistySwamp));

        // 3. Solid land biomes have heavy affordance
        Assert.Equal(TerrainAffordance.Heavy, BuildingFoundation.GetAffordance(BiomeKind.LushPlains));
        Assert.Equal(TerrainAffordance.Heavy, BuildingFoundation.GetAffordance(BiomeKind.AncientForest));
    }

    [Fact]
    public void BuildingGrid_PlacesWallsAndUpdatesNeighborConnectivity()
    {
        BuildingGrid grid = new(TestStructures.Shipped);

        // 1. Place central wall at (10, 10)
        grid.ForcePlaceStructure(10, 10, StructureKind.WoodWall);
        Assert.True(grid.TryGetStructure(10, 10, out StructureTile center));
        Assert.Equal(WallConnectivityMask.None, center.Connectivity);

        // 2. Place South neighbor at (10, 11) -> Center becomes EndSouth
        grid.ForcePlaceStructure(10, 11, StructureKind.WoodWall);
        Assert.True(grid.TryGetStructure(10, 11, out StructureTile south));
        Assert.Equal(WallConnectivityMask.North, south.Connectivity);

        Assert.True(grid.TryGetStructure(10, 10, out center));
        Assert.Equal(WallConnectivityMask.South, center.Connectivity);

        // 3. Place East neighbor at (11, 10) -> Center becomes CornerEastSouth
        grid.ForcePlaceStructure(11, 10, StructureKind.WoodWall);
        Assert.True(grid.TryGetStructure(10, 10, out center));
        Assert.Equal(WallConnectivityMask.East | WallConnectivityMask.South, center.Connectivity);

        // 4. Place North neighbor at (10, 9) -> Center becomes TJunctionNES
        grid.ForcePlaceStructure(10, 9, StructureKind.WoodWall);
        Assert.True(grid.TryGetStructure(10, 10, out center));
        Assert.Equal(WallConnectivityMask.North | WallConnectivityMask.East | WallConnectivityMask.South, center.Connectivity);

        // 5. Place West neighbor at (9, 10) -> Center becomes CrossIntersection
        grid.ForcePlaceStructure(9, 10, StructureKind.WoodWall);
        Assert.True(grid.TryGetStructure(10, 10, out center));
        Assert.Equal(WallConnectivityMask.North | WallConnectivityMask.East | WallConnectivityMask.South | WallConnectivityMask.West, center.Connectivity);

        // 6. Demolish West neighbor -> Center reverts to TJunctionNES
        bool demolished = grid.TryDemolishStructure(9, 10);
        Assert.True(demolished);
        Assert.True(grid.TryGetStructure(10, 10, out center));
        Assert.Equal(WallConnectivityMask.North | WallConnectivityMask.East | WallConnectivityMask.South, center.Connectivity);
    }

    [Fact]
    public void BuildingGrid_ApplyDamage_DestroysStructureAndUpdatesConnectivity()
    {
        BuildingGrid grid = new(TestStructures.Shipped);

        // Place two adjacent walls at (5, 5) and (5, 6)
        grid.ForcePlaceStructure(5, 5, StructureKind.WoodWall);
        grid.ForcePlaceStructure(5, 6, StructureKind.WoodWall);
        Assert.True(grid.TryGetStructure(5, 6, out StructureTile wall2));

        Assert.Equal(150f, wall2.CurrentDurability);
        Assert.False(wall2.IsDestroyed);

        // Inflict partial damage (50 HP)
        bool damaged = grid.ApplyDamage(5, 6, 50f, out StructureTile damagedWall);
        Assert.True(damaged);
        Assert.Equal(100f, damagedWall.CurrentDurability);
        Assert.False(damagedWall.IsDestroyed);
        Assert.True(damagedWall.IsSolid);

        // Inflict lethal damage (120 HP)
        bool destroyed = grid.ApplyDamage(5, 6, 120f, out StructureTile destroyedWall);
        Assert.True(destroyed);
        Assert.Equal(0f, destroyedWall.CurrentDurability);
        Assert.True(destroyedWall.IsDestroyed);
        Assert.False(destroyedWall.IsSolid); // Destroyed wall no longer blocks movement

        // Adjacent wall at (5, 5) automatically disconnects from the collapsed wall
        Assert.True(grid.TryGetStructure(5, 5, out StructureTile wall1));
        Assert.Equal(WallConnectivityMask.None, wall1.Connectivity);
    }

    [Fact]
    public void BuildingGrid_DoorState_ChangesPassageCollision()
    {
        BuildingGrid grid = new(TestStructures.Shipped);

        grid.ForcePlaceStructure(20, 20, StructureKind.WoodDoor);
        Assert.True(grid.TryGetStructure(20, 20, out StructureTile door));
        Assert.Equal(DoorState.Closed, door.DoorState);
        Assert.True(grid.IsSolidAt(20, 20));

        // Open the door
        bool opened = grid.SetDoorState(20, 20, DoorState.Open, out StructureTile openDoor);
        Assert.True(opened);
        Assert.Equal(DoorState.Open, openDoor.DoorState);
        Assert.False(grid.IsSolidAt(20, 20)); // Passable!

        // Close the door again
        bool shut = grid.SetDoorState(20, 20, DoorState.Closed, out StructureTile closedDoor);
        Assert.True(shut);
        Assert.Equal(DoorState.Closed, closedDoor.DoorState);
        Assert.True(grid.IsSolidAt(20, 20)); // Impassable again!
    }

    [Fact]
    public void RoomDetector_WalledRoom_IsRoofSupported()
    {
        BuildingGrid grid = new(TestStructures.Shipped);

        // Build a 4x4 wall perimeter (interior is a 2x2 room at (1, 1), (1, 2), (2, 1), (2, 2))
        // Perimeter walls:
        // (0,0) (1,0) (2,0) (3,0)
        // (0,1)             (3,1)
        // (0,2)             (3,2)
        // (0,3) (1,3) (2,3) (3,3)
        for (int x = 0; x <= 3; x++)
        {
            grid.ForcePlaceStructure(x, 0, StructureKind.StoneWall);
            grid.ForcePlaceStructure(x, 3, StructureKind.StoneWall);
        }

        for (int y = 1; y <= 2; y++)
        {
            grid.ForcePlaceStructure(0, y, StructureKind.StoneWall);
            grid.ForcePlaceStructure(3, y, StructureKind.StoneWall);
        }

        // All interior tiles are within 6 tiles of walls, so they are roofed
        Assert.True(RoomDetector.IsTileRoofed(1, 1, grid.SupportsRoofAt));
        Assert.True(grid.IsRoofedAt(1, 1));

    }

    [Fact]
    public void ChunkWorld2D_ResolveCollision_BlocksPlayerAgainstConstructedWalls()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        ChunkWorld2D world = new(generator, tileSize: 32f);

        // Load chunks around origin
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 3);

        // Place a solid stone wall at tile (4, 4) -> world box [128..160, 128..160]
        world.Buildings.ForcePlaceStructure(4, 4, StructureKind.StoneWall);

        // Player with radius 10 approaching wall from the left at (120, 144) (collides with box at x=128)
        Vector2 playerPos = new(125f, 144f);
        bool collided = world.ResolveEntityCollision(ref playerPos, radius: 10f, out Vector2 pushNormal);

        Assert.True(collided);
        // Player should be pushed out to the left (X <= 118f)
        Assert.True(playerPos.X <= 118.01f);
        Assert.True(pushNormal.X < -0.5f);
    }

    [Fact]
    public void IsRoofedAt_IsolatedOutdoorWall_DoesNotRoofWilderness_WhileEnclosedRoomWithOpenDoorIsRoofed()
    {
        BuildingGrid grid = new(TestStructures.Shipped);
        grid.ForcePlaceStructure(50, 50, StructureKind.StoneWall);

        Assert.False(grid.IsRoofedAt(50, 50));
        Assert.False(grid.IsRoofedAt(51, 50));
        Assert.False(grid.IsRoofedAt(49, 50));

        // 4x4 room around (1..2, 1..2) with a WoodDoor at (1, 0) opened
        for (int x = 0; x <= 3; x++)
        {
            StructureKind topType = x == 1 ? StructureKind.WoodDoor : StructureKind.StoneWall;
            grid.ForcePlaceStructure(x, 0, topType);
            grid.ForcePlaceStructure(x, 3, StructureKind.StoneWall);
        }

        for (int y = 1; y <= 2; y++)
        {
            grid.ForcePlaceStructure(0, y, StructureKind.StoneWall);
            grid.ForcePlaceStructure(3, y, StructureKind.StoneWall);
        }

        Assert.True(grid.SetDoorState(1, 0, DoorState.Open, out _));
        Assert.True(grid.IsRoofedAt(1, 1));
        Assert.True(grid.IsRoofedAt(2, 2));
        Assert.True(grid.IsRoofedAt(1, 0)); // Open doorway stays roofed
        Assert.False(grid.IsRoofedAt(-1, 1)); // Exterior outside wall stays unroofed

        // Breaching a wall opens the room to sky and invalidates the cached roof
        Assert.True(grid.TryDemolishStructure(2, 0));
        Assert.False(grid.IsRoofedAt(1, 1));
    }

    [Fact]
    public void HarvestTier_PreventsLowTierToolsFromDamagingHighTierWallsAndProps()
    {
        BuildingGrid grid = new(TestStructures.Shipped);
        grid.ForcePlaceStructure(2, 2, StructureKind.StoneWall);
        Assert.True(grid.TryGetStructure(2, 2, out StructureTile placed));
        Assert.Equal(2, placed.Destructibility.HarvestTier);

        Assert.False(grid.ApplyDamage(2, 2, 100f, toolHarvestTier: 1, out StructureTile tier1Result));
        Assert.Equal(400f, tier1Result.CurrentDurability);

        Assert.True(grid.ApplyDamage(2, 2, 100f, toolHarvestTier: 2, out StructureTile tier2Result));
        Assert.Equal(300f, tier2Result.CurrentDurability);
    }

    [Fact]
    public void ChunkWorld2D_ResolveAabbCollision_BlocksWallAndAllowsOpenDoor()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        ChunkWorld2D world = new(generator, tileSize: 32f);
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 3);

        world.Buildings.ForcePlaceStructure(4, 4, StructureKind.StoneWall);
        world.Buildings.ForcePlaceStructure(4, 5, StructureKind.WoodDoor);
        Assert.True(world.Buildings.SetDoorState(4, 5, DoorState.Open, out _));

        Carbon.Physics.Shapes.Aabb2D box = Carbon.Physics.Shapes.Aabb2D.FromCenterSize(Vector2.Zero, new Vector2(16f, 16f));
        Vector2 againstWall = new(124f, 144f);
        Assert.True(world.ResolveAabbCollision(ref againstWall, in box, out Vector2 wallNormal));
        Assert.True(againstWall.X <= 120.01f);
        Assert.True(wallNormal.X < -0.5f);

        Vector2 throughDoor = new(144f, 176f);
        Assert.False(world.ResolveAabbCollision(ref throughDoor, in box, out _));
    }
}
