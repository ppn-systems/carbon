// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Villages;
using Carbon.Maps.Navigation;
using Carbon.Maps.Settlements;
using Carbon.Maps.Streaming;
using Xunit;
using Carbon.Maps.Settlements.Buildings;

namespace Carbon.Maps.Tests;

public sealed class LandmarkCollisionTests
{
    private const float TileSize = 32f;

    // Village houses are real building-grid structures (ADR-025): walls collide, a closed door blocks, an open one lets
    // characters in, and the ground in front of the house stays free.
    [Fact]
    public void ResolveCircleCollision_StandingInAWall_IsPushedOut()
    {
        (ChunkWorld2D world, VillagePlot plot, VillageBuildingTemplate template) = FindHouse();
        (int wx, int wy) = plot.ToWorld(0, template.Height / 2);
        Vector2 inWall = TileCenter(wx, wy);
        Vector2 before = inWall;
        bool collided = world.Physics.ResolveCircleCollision(ref inWall, radius: 7f, uint.MaxValue, out _);

        Assert.True(collided);
        Assert.True(Vector2.Distance(before, inWall) > 3f);
    }

    [Fact]
    public void ResolveCircleCollision_WalkingThroughTheDoor_EntersTheHouseOnlyWhenOpen()
    {
        (ChunkWorld2D world, VillagePlot plot, VillageBuildingTemplate template) = FindHouse();
        (int dx, int dy) = VillageBlueprint.EntranceTile(plot);
        Vector2 start = TileCenter(dx, dy + 1);

        Vector2 closed = WalkNorth(world, start, steps: 48);
        Assert.True(closed.Y > dy * TileSize, "A closed door must stop an entity walking into it.");

        Assert.True(world.Buildings.SetDoorState(dx, dy, Carbon.Maps.Building.Structures.DoorState.Open, out _));
        Vector2 open = WalkNorth(world, start, steps: 48);
        int insideY = (int)MathF.Floor(open.Y / TileSize);
        Assert.True(insideY < dy, $"Ended at {open}, not inside the house.");
        Assert.True(world.Buildings.Roofs.IsRoofedAt(dx, insideY), "the interior of a village house is a roofed room");
        _ = template;
    }

    [Fact]
    public void ResolveCollision_CircleCenteredOnClosedDoor_PushesToNearestExteriorFaceInsteadOfInward()
    {
        (ChunkWorld2D world, VillagePlot plot, _) = FindHouse();
        (int dx, int dy) = VillageBlueprint.EntranceTile(plot);
        float doorSouthY = (dy + 1) * TileSize;
        Vector2 nearSouthEdge = new((dx + 0.5f) * TileSize, doorSouthY - 1.5f);

        bool collided = new BuildingCollision(world.Buildings.Pieces, TileSize).Push(ref nearSouthEdge, radius: 7f, out Vector2 normal);

        Assert.True(collided);
        Assert.Equal(new Vector2(0f, 1f), normal);
        Assert.True(nearSouthEdge.Y >= doorSouthY + 7f - 0.01f, "must push out through the nearest south face, not +X through the frame");
    }

    [Fact]
    public void PointOfInterestResolver_IsNearAny_RespectsRadiusPlusMarginAcrossVillages()
    {
        foreach ((ProceduralWorldGenerator gen, PointOfInterest poi, _) in VillageGenerationTests.Villages(42UL))
        {
            Assert.True(gen.Landmarks.IsNearAny(poi.TileX, poi.TileY, marginTiles: 20));
            Assert.True(gen.Landmarks.IsNearAny(poi.TileX + poi.Radius + 10, poi.TileY, marginTiles: 20));
            Assert.False(gen.Landmarks.IsNearAny(poi.TileX + poi.Radius + 25, poi.TileY, marginTiles: 20));
            return;
        }

        throw new InvalidOperationException("No village found near origin.");
    }

    [Fact]
    public void ResolveCircleCollision_WalkingIntoTheSideWall_IsStoppedOutside()
    {
        (ChunkWorld2D world, VillagePlot plot, _) = FindHouse();
        float left = plot.OriginX * TileSize;
        Vector2 position = new(left - 20f, (plot.OriginY + (plot.Height * 0.5f)) * TileSize);

        for (int i = 0; i < 30; i++)
        {
            position += new Vector2(1.5f, 0f);
            _ = world.Physics.ResolveCircleCollision(ref position, radius: 7f, uint.MaxValue, out _);
        }

        Assert.True(position.X < left, "The side wall must stop an entity walking into it.");
    }

    [Fact]
    public void ResolveCircleCollision_InFrontOfHouse_IsNotBlockedByTheHouse()
    {
        (ChunkWorld2D world, VillagePlot plot, _) = FindHouse();
        (int fx, int fy) = VillageBlueprint.FrontTile(plot);
        Vector2 inFront = TileCenter(fx, fy + 1);
        Vector2 before = inFront;
        _ = world.Physics.ResolveCircleCollision(ref inFront, radius: 7f, uint.MaxValue, out _);

        Assert.True(Vector2.Distance(before, inFront) < 0.01f, "The house must not push an entity standing in front of it.");
    }

    [Fact]
    public void Walkability_WallTile_IsImpassable()
    {
        (ChunkWorld2D world, VillagePlot plot, _) = FindHouse();
        (int tx, int ty) = plot.ToWorld(0, 0);

        Assert.Equal(TileWalkability.Impassable, world.NavGrid.GetWalkability(tx, ty));
    }

    [Fact]
    public void GetLayout_SameSeed_IsIdenticalAcrossGenerators()
    {
        ProceduralWorldGenerator a = new(42UL);
        ProceduralWorldGenerator b = new(42UL);
        for (int sy = -3; sy <= 3; sy++)
        {
            for (int sx = -3; sx <= 3; sx++)
            {
                LandmarkLayout la = a.Landmarks.GetLayout(sx, sy);
                LandmarkLayout lb = b.Landmarks.GetLayout(sx, sy);
                Assert.Equal(la.Plots.Length, lb.Plots.Length);
                Assert.True(la.PavedTiles.SequenceEqual(lb.PavedTiles));
            }
        }
    }

    [Fact]
    public void GetLayout_Structures_StandOnDryGroundAtTheSiteLevel()
    {
        ProceduralWorldGenerator generator = new(42UL);
        for (int sy = -4; sy <= 4; sy++)
        {
            for (int sx = -4; sx <= 4; sx++)
            {
                PointOfInterest poi = generator.Landmarks.GetSite(sx, sy);
                if (poi.Type is PointOfInterestKind.None)
                {
                    continue;
                }

                byte level = generator.SampleTile(poi.TileX, poi.TileY).HeightLevel;
                foreach (VillagePlot plot in generator.Landmarks.GetLayout(sx, sy).Plots)
                {
                    MapTile t = generator.SampleTile(plot.OriginX + (plot.Width / 2), plot.OriginY + (plot.Height / 2));
                    Assert.False(t.Biome is BiomeKind.ShallowWater or BiomeKind.DeepOcean, $"{plot.Role} in water at ({plot.OriginX}, {plot.OriginY}).");
                    Assert.Equal(level, t.HeightLevel);
                }
            }
        }
    }

    private static Vector2 TileCenter(int x, int y) => new((x + 0.5f) * TileSize, (y + 0.5f) * TileSize);

    private static Vector2 WalkNorth(ChunkWorld2D world, Vector2 position, int steps)
    {
        for (int i = 0; i < steps; i++)
        {
            position += new Vector2(0f, -1.5f);
            _ = world.Physics.ResolveCircleCollision(ref position, radius: 7f, uint.MaxValue, out _);
        }

        return position;
    }

    // A materialized village house whose entrance faces south.
    private static (ChunkWorld2D World, VillagePlot Plot, VillageBuildingTemplate Template) FindHouse()
    {
        foreach ((ProceduralWorldGenerator gen, PointOfInterest poi, LandmarkLayout layout) in VillageGenerationTests.Villages(42UL))
        {
            foreach (VillagePlot plot in layout.Plots)
            {
                if (plot.Role != VillageBuildingRole.House || plot.Turns != 0)
                {
                    continue;
                }

                ChunkWorld2D world = new(gen, TileSize);
                world.UpdateAroundPosition(new Vector2(poi.TileX * TileSize, poi.TileY * TileSize), chunkRadius: 1, evictionRadius: 3);
                (int sx, int sy) = VillageMaterializer.SiteOfChunk(Chunk2D.ToChunkCoord(poi.TileX), Chunk2D.ToChunkCoord(poi.TileY));
                _ = VillageGenerationTests.NewMaterializer(world).Materialize(sx, sy);
                return (world, plot, plot.Template);
            }
        }

        throw new InvalidOperationException("No south-facing village house found near the origin.");
    }
}
