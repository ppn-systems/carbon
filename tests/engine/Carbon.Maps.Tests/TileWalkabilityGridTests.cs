// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Navigation;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Maps.Topography;
using System.Linq;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class TileWalkabilityGridTests
{
    [Fact]
    public void TileWalkabilityGrid_ClassifiesNaturalTerrainAndWater()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        ChunkWorld2D world = new(generator, tileSize: 32f);

        // Load chunks around origin
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 3);
        Chunk2D chunk = world.GetOrCreateChunk(0, 0);

        // Only the painted terrain is under test: generated trees or rocks on these tiles would block them.
        chunk.ClearProps();

        // 1. Deep Ocean -> Impassable, infinite cost
        chunk.SetTile(0, 0, new MapTile(BiomeKind.DeepOcean, 0.1f, 0.5f, 0.5f, true, 0));
        Assert.Equal(TileWalkability.Impassable, world.NavGrid.GetWalkability(0, 0));
        Assert.False(world.NavGrid.IsWalkable(0, 0));
        Assert.True(float.IsPositiveInfinity(world.NavGrid.GetMoveCost(0, 0)));

        // 2. Shallow Water -> WalkableSlow, higher cost
        chunk.SetTile(1, 0, new MapTile(BiomeKind.ShallowWater, 0.3f, 0.5f, 0.5f, false, 0));
        Assert.Equal(TileWalkability.WalkableSlow, world.NavGrid.GetWalkability(1, 0));
        Assert.True(world.NavGrid.IsWalkable(1, 0));
        Assert.True(world.NavGrid.GetMoveCost(1, 0) > 1.2f);

        // 3. Normal Plains -> WalkableNormal, cost = 1.0f (on a tile without a generated tree or boulder)
        int plain = 2;
        while (world.HasSolidPropAt(plain, 0))
        {
            plain++;
        }

        chunk.SetTile(plain, 0, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
        Assert.Equal(TileWalkability.WalkableNormal, world.NavGrid.GetWalkability(plain, 0));
        Assert.True(world.NavGrid.IsWalkable(plain, 0));
        Assert.Equal(1.0f, world.NavGrid.GetMoveCost(plain, 0));
    }

    [Fact]
    public void TileWalkabilityGrid_IntegratesNaturalPropsAndChoppingDestruction()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        ChunkWorld2D world = new(generator, tileSize: 32f);

        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 3);
        Chunk2D chunk = world.GetOrCreateChunk(0, 0);

        chunk.SetTile(5, 5, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));

        // Place an active oak tree at (5, 5)
        MapProp oakTree = MapProp.Create(
            type: MapPropKind.OakTree,
            category: PropCategory.Flora,
            destructibility: PropDestructibility.Create(100f, 1),
            localX: 5,
            localY: 5,
            worldX: 5 * 32f,
            worldY: 5 * 32f,
            radius: 42f,
            collisionRadius: 8f,
            canopyRadius: 42f,
            canopyOffsetY: -22f,
            isSolid: true,
            colorPrimary: 0x166534FF,
            colorSecondary: 0x78350FFF);
        chunk.AddProp(oakTree);

        // Tree is alive -> Impassable!
        Assert.Equal(TileWalkability.Impassable, world.NavGrid.GetWalkability(5, 5));
        Assert.False(world.NavGrid.IsWalkable(5, 5));

        // Simulate chopping tree down (IsDestroyed = true)
        chunk.ClearProps();
        MapProp choppedTree = oakTree with
        {
            Destructibility = oakTree.Destructibility.ApplyDamage(100f)
        };
        chunk.AddProp(choppedTree);
        Assert.True(choppedTree.Destructibility.IsDestroyed);
        Assert.False(choppedTree.HasCollision);

        // Chopped tree -> Automatically becomes WalkableNormal!
        Assert.Equal(TileWalkability.WalkableNormal, world.NavGrid.GetWalkability(5, 5));
        Assert.True(world.NavGrid.IsWalkable(5, 5));
        Assert.Equal(1.0f, world.NavGrid.GetMoveCost(5, 5));
    }

    [Fact]
    public void TileWalkabilityGrid_IntegratesBuildingsFloorsAndDoors()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        ChunkWorld2D world = new(generator, tileSize: 32f);

        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 3);

        // 1. Solid stone wall at (10, 10) -> Impassable
        _ = world.Buildings.TryPlaceStructure(10, 10, StructureKind.StoneWall, BiomeKind.LushPlains, false, out _);
        Assert.Equal(TileWalkability.Impassable, world.NavGrid.GetWalkability(10, 10));
        Assert.False(world.NavGrid.IsWalkable(10, 10));

        // 2. Closed door at (10, 11) -> Impassable
        _ = world.Buildings.TryPlaceStructure(10, 11, StructureKind.WoodDoor, BiomeKind.LushPlains, false, out _);
        Assert.Equal(TileWalkability.Impassable, world.NavGrid.GetWalkability(10, 11));

        // Open the door -> Walkable
        _ = world.Buildings.ToggleDoor(10, 11, out _);
        Assert.True(world.NavGrid.IsWalkable(10, 11));

        // 3. Wood floor at (10, 12) -> WalkableFast with speed boost (cost < 1.0f)
        _ = world.Buildings.TryPlaceStructure(10, 12, StructureKind.WoodFloor, BiomeKind.LushPlains, false, out _);
        Assert.Equal(TileWalkability.WalkableFast, world.NavGrid.GetWalkability(10, 12));
        Assert.True(world.NavGrid.GetMoveCost(10, 12) < 0.9f);
    }

    [Fact]
    public void TileWalkabilityGrid_PreventsCornerCuttingThroughWalls()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        ChunkWorld2D world = new(generator, tileSize: 32f);

        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 3);

        // Build a corner: Wall at (20, 19) and Wall at (19, 20)
        _ = world.Buildings.TryPlaceStructure(20, 19, StructureKind.StoneWall, BiomeKind.LushPlains, false, out _);
        _ = world.Buildings.TryPlaceStructure(19, 20, StructureKind.StoneWall, BiomeKind.LushPlains, false, out _);

        // Trying to walk diagonally from (19, 19) to (20, 20) through the squeeze point
        bool canSqueezeThroughCorner = world.NavGrid.CanTraverse(19, 19, 20, 20);

        // Must be blocked!
        Assert.False(canSqueezeThroughCorner);

        // But straight cardinal movement to an open tile is allowed
        Assert.True(world.NavGrid.CanTraverse(19, 19, 18, 19));
    }

    [Fact]
    public void TileWalkabilityGrid_RampAllowsCrossingPlateauCliffs()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        ChunkWorld2D world = new(generator, tileSize: 32f);

        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 3);
        Chunk2D chunk = world.GetOrCreateChunk(0, 0);

        // Pick a lowland/plateau pair without solid props.
        int x = 0;
        int y = 1;
        while (world.HasSolidPropAt(x, y) ||
               world.HasSolidPropAt(x, y - 1))
        {
            x++;
            if (x >= Chunk2D.Size)
            {
                x = 0;
                y++;
            }
        }

        // Tile (x, y) is Level 0 (Lowland)
        chunk.SetTile(x, y, new MapTile(BiomeKind.LushPlains, 0.4f, 0.5f, 0.5f, false, 0, HeightLevel: 0));

        // Tile (x, y - 1) is Level 1 (Plateau)
        chunk.SetTile(x, y - 1, new MapTile(BiomeKind.LushPlains, 0.72f, 0.5f, 0.5f, false, 0, HeightLevel: 1));

        // Without ramp -> Cannot traverse from Level 0 to Level 1
        Assert.False(world.NavGrid.CanTraverse(x, y, x, y - 1));

        // Add North ramp at (x, y)
        world.NavGrid.SetRamp(x, y, RampDirection.North);
        Assert.Equal(TileWalkability.WalkableRamp, world.NavGrid.GetWalkability(x, y));

        // With ramp -> Can traverse smoothly across the height levels!
        Assert.True(world.NavGrid.CanTraverse(x, y, x, y - 1));
        Assert.True(world.NavGrid.CanTraverse(x, y - 1, x, y));
    }

    [Fact]
    public void CanTraverse_EveryHeightPair_WalkerStaysLevelAndJumperCrossesOneLevel()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), tileSize: 32f);
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 3);
        Chunk2D chunk = world.GetOrCreateChunk(0, 0);
        (int x, int y) = Enumerable.Range(1, Chunk2D.Size - 2)
            .SelectMany(ty => Enumerable.Range(0, Chunk2D.Size).Select(tx => (tx, ty)))
            .First(tile => !world.HasSolidPropAt(tile.tx, tile.ty) && !world.HasSolidPropAt(tile.tx, tile.ty - 1));
        uint jumper = uint.MaxValue & ~Carbon.Physics.Obstacles.TerrainMask.Grounded;

        for (byte from = 0; from <= 2; from++)
        {
            for (byte to = 0; to <= 2; to++)
            {
                chunk.SetTile(x, y, new MapTile(BiomeKind.LushPlains, 0.4f, 0.5f, 0.5f, false, 0, HeightLevel: from));
                chunk.SetTile(x, y - 1, new MapTile(BiomeKind.LushPlains, 0.4f, 0.5f, 0.5f, false, 0, HeightLevel: to));

                Assert.Equal(from == to, world.NavGrid.CanTraverse(x, y, x, y - 1));
                Assert.Equal(System.Math.Abs(from - to) <= 1, world.NavGrid.CanTraverse(x, y, x, y - 1, jumper));
                Assert.Equal(TileWalkability.WalkableNormal, world.NavGrid.GetWalkability(x, y));
                Assert.Equal(1f, world.NavGrid.GetMoveCost(x, y));
            }
        }
    }

    [Fact]
    public void TileWalkabilityGrid_RetiresProceduralRampsAndRequiresJumpMaskAcrossCliffs()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        ChunkWorld2D world = new(generator, tileSize: 32f);
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 3);
        Chunk2D chunk = world.GetOrCreateChunk(0, 0);

        for (int ty = 0; ty < Chunk2D.Size; ty++)
        {
            for (int tx = 0; tx < Chunk2D.Size; tx++)
            {
                Assert.Equal(RampDirection.None, world.NavGrid.GetRamp(tx, ty));
            }
        }

        const int x = 4;
        const int y = 6;
        chunk.SetTile(x, y, new MapTile(BiomeKind.LushPlains, 0.4f, 0.5f, 0.5f, false, 0, HeightLevel: 0));
        chunk.SetTile(x, y - 1, new MapTile(BiomeKind.LushPlains, 0.62f, 0.5f, 0.5f, false, 0, HeightLevel: 1));
        chunk.SetTile(x, y - 2, new MapTile(BiomeKind.AlpinePeaks, 0.85f, 0.5f, 0.5f, false, 0, HeightLevel: 2));

        // Grounded walking cannot step onto plateau.
        Assert.False(world.NavGrid.CanTraverse(x, y, x, y - 1, uint.MaxValue));

        // Airborne jump crosses a single-level cliff, but not a 2-level sheer cliff directly.
        uint jumpMask = uint.MaxValue & ~Carbon.Physics.Obstacles.TerrainMask.Grounded;
        Assert.True(world.NavGrid.CanTraverse(x, y, x, y - 1, jumpMask));
        Assert.True(world.NavGrid.CanTraverse(x, y - 1, x, y, jumpMask));
        Assert.False(world.NavGrid.CanTraverse(x, y, x, y - 2, jumpMask));

        // Diagonal jump corner onto plateau stays passable when one adjacent cardinal side is clear.
        chunk.SetTile(x + 1, y, new MapTile(BiomeKind.LushPlains, 0.85f, 0.5f, 0.5f, false, 0, HeightLevel: 2));
        chunk.SetTile(x + 1, y - 1, new MapTile(BiomeKind.LushPlains, 0.62f, 0.5f, 0.5f, false, 0, HeightLevel: 1));
        Assert.True(world.NavGrid.CanTraverse(x, y, x + 1, y - 1, jumpMask));

        // Standing flush against the East cliff (pos.X = (x+1)*32 - 7) is blocked while grounded, but clears while jumping.
        chunk.SetTile(x + 1, y, new MapTile(BiomeKind.LushPlains, 0.62f, 0.5f, 0.5f, false, 0, HeightLevel: 1));
        float tileSize = world.TileSize;
        Vector2 flushPos = new(((x + 1) * tileSize) - 7f, (y + 0.5f) * tileSize);
        Vector2 blockedPos = flushPos + new Vector2(2.5f, 0f);
        Assert.True(world.ResolveCircleCollision(ref blockedPos, 7f, uint.MaxValue, out _));
        Assert.True(blockedPos.X <= ((x + 1) * tileSize) - 6.99f);

        Vector2 jumpingPos = flushPos;
        for (int step = 0; step < 4; step++)
        {
            jumpingPos.X += 8.33f / 4f;
            Assert.False(world.ResolveCircleCollision(ref jumpingPos, 7f, jumpMask, out _));
        }

        Assert.True(jumpingPos.X > (x + 1) * tileSize);
    }
}
