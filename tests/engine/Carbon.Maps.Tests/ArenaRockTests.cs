// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Rift;
using Carbon.Maps.Streaming;
using Carbon.Maps.Topography;
using Carbon.Maps.Tower;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// An arena stands in rock and not in a blue void. The void it stood in before is rebuilt here as heights, so that where a
/// body stops and what blocks sight can be held against it.
/// </summary>
public sealed class ArenaRockTests
{
    private const float TileSize = 32f;
    private const float Radius = 7f;
    private const int Steps = 90;
    private const float Step = 1.5f;

    // A walk that ends on the south edge or in a south corner of an arena was held back by the lip or the cut corner of
    // the raised floor over the void; with rock around it there is neither.
    private const float EdgeShift = TopographyRules.CliffFaceHeight;
    private const float CornerShift = 33f;

    private static readonly Vector2[] s_headings = [new(1f, 0f), new(-1f, 0f), new(0f, 1f), new(0f, -1f)];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SampleTile_AroundAnArena_IsSolidCavernRockAndNoSky(bool rift)
    {
        TowerGenerator generator = new(1337UL, 0.0008f, TileSize, StructureCatalog.LoadEmbedded(), rift);

        for (int y = -40; y < 60; y++)
        {
            for (int x = -40; x < 60; x++)
            {
                MapTile tile = generator.SampleTile(x, y);
                bool floor = IsFloor(x, y, rift);
                Assert.Equal(BiomeKind.Cavern, tile.Biome);
                Assert.Equal(!floor, tile.IsSolid);
                Assert.Equal(floor ? 1 : 2, tile.HeightLevel);
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Walking_InAnArenaInRock_StopsWhereItDidOrAtTheSouthEdgeALittleFurther(bool rift)
    {
        ChunkWorld2D rock = World(rift);
        ChunkWorld2D before = CliffCollisionAlignmentTests.CreateWorld(
            (x, y) => (byte)(IsFloor(x, y, rift) ? 1 : 0),
            (x, y) => IsFloor(x, y, rift) ? BiomeKind.Cavern : BiomeKind.SkyAbyss,
            (x, y) => !IsFloor(x, y, rift));

        int moved = 0;
        for (int ty = 0; ty < TowerArenaLayout.ArenaSize; ty++)
        {
            for (int tx = 0; tx < TowerArenaLayout.ArenaSize; tx++)
            {
                foreach (Vector2 heading in s_headings)
                {
                    // From a place a body could stand in before: the cut corners were out of bounds.
                    Vector2 start = new((tx + 0.5f) * TileSize, (ty + 0.5f) * TileSize);
                    _ = before.Physics.ResolveCircleCollision(ref start, Radius, TerrainMask.Grounded | TerrainMask.LandWalker, out _);
                    Vector2 old = Walk(before, start, heading);
                    Vector2 now = Walk(rock, start, heading);
                    // A walk along the south row or down an outer column ends in one of those corners.
                    bool corner = tx is 0 or TowerArenaLayout.ArenaSize - 1 ||
                        (ty == TowerArenaLayout.ArenaSize - 1 && heading.Y == 0f);
                    float shift = Vector2.Distance(old, now);
                    moved += shift > 0.01f ? 1 : 0;

                    // Only the south edge moved, by the lip; and in its two corners the cut of the raised floor went with it.
                    Assert.True(shift <= (corner ? CornerShift : EdgeShift + Step), $"{tx},{ty} {heading}: {shift:0.0} units.");
                    Assert.True(shift <= 0.01f || now.Y >= old.Y, $"{tx},{ty} {heading}: a body stops further from the south edge.");
                }
            }
        }

        Assert.True(moved > 0, "The south lip of the floor is gone with the void under it.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sight_InAnArenaInRock_IsBlockedWhereItWas(bool rift)
    {
        ChunkWorld2D rock = World(rift);
        ChunkWorld2D before = CliffCollisionAlignmentTests.CreateWorld(
            (x, y) => (byte)(IsFloor(x, y, rift) ? 1 : 0),
            (x, y) => IsFloor(x, y, rift) ? BiomeKind.Cavern : BiomeKind.SkyAbyss,
            (x, y) => !IsFloor(x, y, rift));

        Vector2 eye = new(10.5f * TileSize, 10.5f * TileSize);
        for (int ty = -4; ty < 26; ty++)
        {
            for (int tx = -4; tx < 26; tx++)
            {
                Vector2 to = new((tx + 0.5f) * TileSize, (ty + 0.5f) * TileSize);
                Assert.Equal(LineOfSight.IsClear(before.Physics, eye, to), LineOfSight.IsClear(rock.Physics, eye, to));
            }
        }
    }

    private static bool IsFloor(int x, int y, bool rift) =>
        rift ? RiftArenaLayout.TryGetRoom(x, y, out _, out _) : TowerArenaLayout.TryGetArena(x, y, out _);

    private static ChunkWorld2D World(bool rift) =>
        new(new TowerGenerator(1337UL, 0.0008f, TileSize, StructureCatalog.LoadEmbedded(), rift), tileSize: TileSize);

    private static Vector2 Walk(ChunkWorld2D world, Vector2 position, Vector2 heading)
    {
        for (int i = 0; i < Steps * 5; i++)
        {
            position += heading * Step;
            _ = world.Physics.ResolveCircleCollision(ref position, Radius, TerrainMask.Grounded | TerrainMask.LandWalker, out _);
        }

        return position;
    }
}
