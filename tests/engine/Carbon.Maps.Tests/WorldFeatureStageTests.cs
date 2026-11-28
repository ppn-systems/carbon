// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Generators.Stages;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Props;
using Carbon.Maps.Roads;
using Carbon.Maps.Streaming;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class WorldFeatureStageTests
{
    [Fact]
    public void Roads_MarkDryTilesAlongLinks_AndStayClearOfSolidProps()
    {
        ProceduralWorldGenerator generator = new(7UL);
        List<RoadLink> links = new();
        generator.Roads.Query(-4 * 224, -4 * 224, 4 * 224, 4 * 224, links);
        Assert.NotEmpty(links);

        RoadLink link = links[0];
        int roadTiles = 0;
        for (int i = 0; i + 1 < link.Points.Length; i += 8)
        {
            int tx = (int)MathF.Floor(link.Points[i]);
            int ty = (int)MathF.Floor(link.Points[i + 1]);
            Chunk2D chunk = generator.GenerateChunk(Chunk2D.ToChunkCoord(tx), Chunk2D.ToChunkCoord(ty));
            for (int y = 0; y < Chunk2D.Size; y++)
            {
                for (int x = 0; x < Chunk2D.Size; x++)
                {
                    if (!chunk.IsRoad(x, y))
                    {
                        continue;
                    }

                    roadTiles++;
                    MapTile tile = chunk.GetTile(x, y);
                    Assert.False(tile.IsSolid);
                    Assert.NotEqual(BiomeType.ShallowWater, tile.Biome);
                    Assert.Equal(link.Level, tile.HeightLevel);
                    Assert.False(chunk.HasSolidPropAt(x, y), "Roads are kept clear of trees and rocks.");
                }
            }
        }

        Assert.True(roadTiles > 0, "The chunks along a road link contain road tiles.");
    }

    [Fact]
    public void SpawnClearing_LeavesClearingEmptyOfPropsAroundSpawn()
    {
        foreach (ulong seed in new[] { 1UL, 42UL, 1337UL })
        {
            ProceduralWorldGenerator generator = new(seed);
            (int sx, int sy) = generator.SpawnTile;
            for (int cy = Chunk2D.ToChunkCoord(sy - SpawnClearingStage.Radius); cy <= Chunk2D.ToChunkCoord(sy + SpawnClearingStage.Radius); cy++)
            {
                for (int cx = Chunk2D.ToChunkCoord(sx - SpawnClearingStage.Radius); cx <= Chunk2D.ToChunkCoord(sx + SpawnClearingStage.Radius); cx++)
                {
                    Chunk2D chunk = generator.GenerateChunk(cx, cy);
                    foreach (MapProp prop in chunk.Props)
                    {
                        int dx = (cx * Chunk2D.Size) + prop.LocalTileX - sx;
                        int dy = (cy * Chunk2D.Size) + prop.LocalTileY - sy;
                        if ((dx * dx) + (dy * dy) > SpawnClearingStage.Radius * SpawnClearingStage.Radius)
                        {
                            continue;
                        }

                        Assert.Fail($"Unexpected prop {prop.Type} inside empty spawn clearing at offset ({dx},{dy}).");
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(42UL)]
    [InlineData(1337UL)]
    public void SpawnClearing_IsDeterministicallyEmpty_AcrossGenerations(ulong seed)
    {
        Assert.Empty(CollectSpawnProps(new ProceduralWorldGenerator(seed)));
        Assert.Empty(CollectSpawnProps(new ProceduralWorldGenerator(seed)));
    }

    [Fact]
    public void BuildingService_RejectsPlacementOverNonSolidActiveProp_UntilCleared()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), 32f, 0.0008f);
        BuildingService service = BuildingService.ForWorld(world, StructureCatalog.LoadEmbedded(), new BuildPermissionTable());
        (int sx, int sy) = world.SpawnTile;

        int propX = 0;
        int propY = 0;
        bool found = false;
        for (int r = SpawnClearingStage.Radius + 1; r <= 96 && !found; r++)
        {
            for (int dy = -r; dy <= r && !found; dy++)
            {
                for (int dx = -r; dx <= r && !found; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r)
                    {
                        continue;
                    }

                    int wx = sx + dx;
                    int wy = sy + dy;
                    if (!world.TryGetPropAt(wx, wy, out MapProp prop) || prop.IsSolid || prop.Destructibility.IsDestroyed)
                    {
                        continue;
                    }

                    MapTile tile = world.PeekTileAtWorld(wx, wy);
                    if (!tile.IsSolid &&
                        tile.Biome is not (BiomeType.ShallowWater or BiomeType.DeepOcean) &&
                        !world.Generator.Landmarks.IsTileBlocked(wx, wy))
                    {
                        propX = wx;
                        propY = wy;
                        found = true;
                    }
                }
            }
        }

        Assert.True(found, "seeded world has a non-solid prop on buildable ground");
        Assert.Equal(BuildResultCode.BlockedByNaturalObstacle, service.ValidatePlacement(propX, propY, StructureType.WoodWall, StructureRotation.North));

        Assert.True(world.TryDamagePropAt(propX, propY, float.MaxValue, byte.MaxValue, respawnAtTick: 0UL, out MapProp cleared));
        Assert.True(cleared.Destructibility.IsDestroyed);
        Assert.Equal(BuildResultCode.Ok, service.ValidatePlacement(propX, propY, StructureType.WoodWall, StructureRotation.North));
    }

    private static List<(MapPropType Type, int Dx, int Dy)> CollectSpawnProps(ProceduralWorldGenerator generator)
    {
        (int sx, int sy) = generator.SpawnTile;
        List<(MapPropType Type, int Dx, int Dy)> props = [];
        for (int cy = Chunk2D.ToChunkCoord(sy - SpawnClearingStage.Radius); cy <= Chunk2D.ToChunkCoord(sy + SpawnClearingStage.Radius); cy++)
        {
            for (int cx = Chunk2D.ToChunkCoord(sx - SpawnClearingStage.Radius); cx <= Chunk2D.ToChunkCoord(sx + SpawnClearingStage.Radius); cx++)
            {
                foreach (MapProp prop in generator.GenerateChunk(cx, cy).Props)
                {
                    int dx = (cx * Chunk2D.Size) + prop.LocalTileX - sx;
                    int dy = (cy * Chunk2D.Size) + prop.LocalTileY - sy;
                    if ((dx * dx) + (dy * dy) <= SpawnClearingStage.Radius * SpawnClearingStage.Radius)
                    {
                        props.Add((prop.Type, dx, dy));
                    }
                }
            }
        }

        props.Sort();
        return props;
    }

    [Fact]
    public void MineEntrance_SitsOnPlateauRock_WithPortal()
    {
        ProceduralWorldGenerator generator = new(42UL);
        int mines = 0;
        for (int sy = -6; sy < 6; sy++)
        {
            for (int sx = -6; sx < 6; sx++)
            {
                PointOfInterest poi = generator.Landmarks.GetSite(sx, sy);
                if (poi.Type != PointOfInterestType.MineEntrance)
                {
                    continue;
                }

                mines++;
                Assert.Equal(1, generator.SampleTile(poi.TileX, poi.TileY).HeightLevel);
                LandmarkLayout layout = generator.Landmarks.GetLayout(sx, sy);
                Assert.Equal(LandmarkPieceKind.MineEntrance, layout.Pieces[0].Kind);
            }
        }

        Assert.True(mines > 0, "A 12x12 site area of seed 42 holds a mine.");
    }
}
