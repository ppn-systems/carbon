// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Props;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class LandmarkAndHydrologyRulesTests
{
    [Theory]
    [InlineData(42UL)]
    [InlineData(7UL)]
    public void PointsOfInterest_FollowTheirPlacementRules(ulong seed)
    {
        ProceduralWorldGenerator generator = new(seed);
        int villages = 0;
        for (int sy = -4; sy <= 4; sy++)
        {
            for (int sx = -4; sx <= 4; sx++)
            {
                PointOfInterest poi = generator.Landmarks.GetSite(sx, sy);
                if (poi.Type == PointOfInterestType.None)
                {
                    continue;
                }

                MapTile tile = generator.SampleTile(poi.TileX, poi.TileY);
                float river = generator.GetRiverDistance(poi.TileX, poi.TileY);
                Assert.False(tile.IsSolid);

                switch (poi.Type)
                {
                    case PointOfInterestType.RiverVillage:
                        villages++;
                        Assert.Equal(0, tile.HeightLevel);
                        Assert.InRange(river, 10f, 22f); // near water, but far enough that the spacious village stays dry (ADR-027)
                        break;
                    case PointOfInterestType.MountainShrine:
                        Assert.Equal(2, tile.HeightLevel);
                        Assert.True(generator.Landmarks.GetLayout(sx, sy).Plots.Length > 0);
                        break;
                    case PointOfInterestType.DesertVillage:
                    case PointOfInterestType.SnowVillage:
                    case PointOfInterestType.SwampVillage:
                        villages++;
                        Assert.Equal(0, tile.HeightLevel);
                        Assert.InRange(river, 10f, 22f);
                        break;
                    case PointOfInterestType.None:
                    default:
                        break;
                }
            }
        }

        Assert.True(villages > 0, "A 2000x2000 tile area should hold at least one river village.");
    }

    [Theory]
    [InlineData(1337UL)]
    [InlineData(2UL)]
    public void GetSite_PointsOfInterestInNeighbouringSites_AreAtLeastMinSpacingApart(ulong seed)
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(seed);
        const int Half = 4;
        int placed = 0;
        for (int sy = -Half; sy < Half; sy++)
        {
            for (int sx = -Half; sx < Half; sx++)
            {
                PointOfInterest a = generator.Landmarks.GetSite(sx, sy);
                if (a.Type == PointOfInterestType.None)
                {
                    continue;
                }

                placed++;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        PointOfInterest b = generator.Landmarks.GetSite(sx + dx, sy + dy);
                        if ((dx == 0 && dy == 0) || b.Type == PointOfInterestType.None)
                        {
                            continue;
                        }

                        long ddx = a.TileX - b.TileX;
                        long ddy = a.TileY - b.TileY;
                        Assert.True(
                            (ddx * ddx) + (ddy * ddy) >= (long)PointOfInterestResolver.MinSpacing * PointOfInterestResolver.MinSpacing,
                            $"{a.Type} at {a.TileX},{a.TileY} and {b.Type} at {b.TileX},{b.TileY} are closer than {PointOfInterestResolver.MinSpacing} tiles");
                    }
                }
            }
        }

        Assert.True(placed >= 10, $"only {placed} points of interest in 64 sites");
    }

    [Fact]
    public void GenerateChunk_PointOfInterestFootprint_HasNoNaturalProps()
    {
        ProceduralWorldGenerator generator = new(42UL);
        for (int sy = -4; sy <= 4; sy++)
        {
            for (int sx = -4; sx <= 4; sx++)
            {
                PointOfInterest poi = generator.Landmarks.GetSite(sx, sy);
                if (poi.Type == PointOfInterestType.None)
                {
                    continue;
                }

                Chunk2D chunk = generator.GenerateChunk(Chunk2D.ToChunkCoord(poi.TileX), Chunk2D.ToChunkCoord(poi.TileY));
                Assert.Contains(poi, chunk.PointsOfInterest);
                for (int i = 0; i < chunk.Props.Count; i++)
                {
                    MapProp p = chunk.Props[i];
                    int wx = (chunk.ChunkX * Chunk2D.Size) + p.LocalTileX;
                    int wy = (chunk.ChunkY * Chunk2D.Size) + p.LocalTileY;
                    Assert.False(poi.Contains(wx, wy), $"{p.Type} inside {poi.Type} footprint at ({wx}, {wy}).");
                }

                return;
            }
        }
    }
}
