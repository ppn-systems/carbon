// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Villages;
using Carbon.Maps.Settlements;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using Xunit;

namespace Carbon.Maps.Tests;

// ADR-027 revision 3: streets lead somewhere and are paved with a player-buildable floor from the square to every door.
public sealed class VillageStreetTests
{
    private static readonly (int X, int Y)[] s_cardinal = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    // A lane with no building on it used to run on to the beach (the desert "fan" of door paths and empty lanes).
    [Theory]
    [InlineData(42UL)]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(1337UL)]
    public void Plan_Streets_EveryStreetLeadsToABuildingAndStopsPastItsLastJunction(ulong seed)
    {
        int streets = 0;
        foreach ((_, PointOfInterest poi, LandmarkLayout layout) in VillageGenerationTests.Villages(seed))
        {
            ReadOnlySpan<LandmarkPath> paths = layout.Paths;
            for (int i = 0; i < paths.Length; i++)
            {
                LandmarkPath street = paths[i];
                if (VillageGenerationTests.DoorPathOwner(layout, street) >= 0)
                {
                    continue;
                }

                streets++;
                float last = -1f;
                for (int k = 0; k < paths.Length; k++)
                {
                    LandmarkPath other = paths[k];
                    bool doorPath = VillageGenerationTests.DoorPathOwner(layout, other) >= 0;
                    float along = doorPath ? Along(street, other.X1, other.Y1) : k == i ? -1f : Along(street, other.X0, other.Y0);
                    if (!doorPath && along < 0.01f)
                    {
                        continue; // another street starting at the exact same origin is not a junction
                    }

                    last = MathF.Max(last, along);
                }

                float length = MathF.Sqrt(((street.X1 - street.X0) * (street.X1 - street.X0)) + ((street.Y1 - street.Y0) * (street.Y1 - street.Y0)));
                Assert.True(last >= 0f, $"a street of {poi.TileX},{poi.TileY} from {street.X0:F1},{street.Y0:F1} leads to no building");
                Assert.True(length - last <= 1.05f, $"a street of {poi.TileX},{poi.TileY} runs {length - last:F1} tiles past its last junction");
            }
        }

        Assert.True(streets > 100, $"only {streets} streets");
    }

    [Theory]
    [InlineData(42UL)]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(1337UL)]
    public void Plan_StreetsAndDoorSpurs_AreStrictlyOrthogonalWithSquarePlaza(ulong seed)
    {
        foreach ((ProceduralWorldGenerator gen, PointOfInterest poi, LandmarkLayout layout) in VillageGenerationTests.Villages(seed))
        {
            Assert.False(layout.Paths.IsEmpty);
            foreach (LandmarkPath p in layout.Paths)
            {
                bool orthogonal = MathF.Abs(p.X1 - p.X0) < 1e-4f || MathF.Abs(p.Y1 - p.Y0) < 1e-4f;
                Assert.True(orthogonal, $"Path ({p.X0},{p.Y0})->({p.X1},{p.Y1}) at {poi.TileX},{poi.TileY} is not axis-aligned.");
            }

            HashSet<(int X, int Y)> paved = [.. layout.PavedTiles];
            byte level = gen.SampleTile(poi.TileX, poi.TileY).HeightLevel;
            for (int y = poi.TileY - 3; y <= poi.TileY + 3; y++)
            {
                for (int x = poi.TileX - 3; x <= poi.TileX + 3; x++)
                {
                    MapTile t = gen.SampleTile(x, y);
                    bool dry = !t.IsSolid && t.HeightLevel == level && t.Biome is not (Biomes.BiomeKind.ShallowWater or Biomes.BiomeKind.DeepOcean);
                    if (dry && !InPlot(layout, x, y))
                    {
                        Assert.Contains((x, y), paved);
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData(42UL)]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(1337UL)]
    public void Plan_PavedTiles_FormOneNetworkFromTheSquareToEveryDoorAlongEveryPath(ulong seed)
    {
        foreach ((ProceduralWorldGenerator gen, PointOfInterest poi, LandmarkLayout layout) in VillageGenerationTests.Villages(seed))
        {
            HashSet<(int X, int Y)> paved = [];
            foreach ((int X, int Y) tile in layout.PavedTiles)
            {
                Assert.True(paved.Add(tile), $"{tile} is paved twice");
            }

            // The plaza center is part of the walkable network; every front step and every dry path tile outside plots is paved.
            foreach (VillagePlot plot in layout.Plots)
            {
                Assert.Contains(VillageBlueprint.FrontTile(plot), paved);
            }

            byte level = gen.SampleTile(poi.TileX, poi.TileY).HeightLevel;
            foreach (LandmarkPath path in layout.Paths)
            {
                float length = MathF.Sqrt(((path.X1 - path.X0) * (path.X1 - path.X0)) + ((path.Y1 - path.Y0) * (path.Y1 - path.Y0)));
                int steps = Math.Max(1, (int)MathF.Ceiling(length * 4f));
                for (int k = 0; k <= steps; k++)
                {
                    int x = (int)MathF.Floor(path.X0 + ((path.X1 - path.X0) * k / steps));
                    int y = (int)MathF.Floor(path.Y0 + ((path.Y1 - path.Y0) * k / steps));
                    MapTile t = gen.SampleTile(x, y);
                    bool dry = !t.IsSolid && t.HeightLevel == level && t.Biome is not (Biomes.BiomeKind.ShallowWater or Biomes.BiomeKind.DeepOcean);
                    if (dry && !InPlot(layout, x, y))
                    {
                        Assert.Contains((x, y), paved);
                    }
                }
            }

            // One 4-connected network: a player walks the paving from the central plaza to every door without stepping on grass.
            HashSet<(int X, int Y)> walkable = [.. paved];
            foreach (VillagePlot plot in layout.Plots)
            {
                for (int y = plot.OriginY; y < plot.OriginY + plot.Height; y++)
                {
                    for (int x = plot.OriginX; x < plot.OriginX + plot.Width; x++)
                    {
                        if (plot.CellAtWorld(x, y) is VillageBuildingTemplate.PorchCell or VillageBuildingTemplate.YardCell)
                        {
                            _ = walkable.Add((x, y));
                        }
                    }
                }
            }

            Assert.Contains((poi.TileX, poi.TileY), walkable);

            HashSet<(int X, int Y)> reached = [(poi.TileX, poi.TileY)];
            Queue<(int X, int Y)> queue = new([(poi.TileX, poi.TileY)]);
            while (queue.Count > 0)
            {
                (int x, int y) = queue.Dequeue();
                foreach ((int dx, int dy) in s_cardinal)
                {
                    if (walkable.Contains((x + dx, y + dy)) && reached.Add((x + dx, y + dy)))
                    {
                        queue.Enqueue((x + dx, y + dy));
                    }
                }
            }

            paved.ExceptWith(reached);
            Assert.True(paved.Count == 0, $"{paved.Count} paved tiles of {poi.TileX},{poi.TileY} are cut off from the square");
        }
    }

    [Fact]
    public void Materialize_PavedTiles_AreBuildableVillageFloorsInTheStyleOfTheVillage()
    {
        StructureCatalog catalog = StructureCatalog.LoadEmbedded();
        int checkedTiles = 0;
        foreach ((ProceduralWorldGenerator gen, PointOfInterest poi, LandmarkLayout layout) in VillageGenerationTests.Villages(42UL))
        {
            if (layout.Plots.Length == 0 || checkedTiles > 2000)
            {
                continue;
            }

            ChunkWorld2D world = new(gen);
            VillageMaterializer materializer = VillageGenerationTests.NewMaterializer(world);
            (int sx, int sy) = VillageMaterializer.SiteOfChunk(Chunk2D.ToChunkCoord(poi.TileX), Chunk2D.ToChunkCoord(poi.TileY));
            _ = materializer.Materialize(sx, sy);
            StructureKind paving = VillageBlueprint.PavingType(TestStructures.Villages, layout.Plots[0].Style);
            foreach ((int x, int y) in layout.PavedTiles)
            {
                Assert.True(world.Buildings.TryGetStructure(x, y, out StructureTile tile), $"{x},{y} of {poi.TileX},{poi.TileY} is not paved");
                Assert.Equal(StructureCategory.Floor, tile.Category);
                Assert.True(catalog.TryGet(tile.Type, out StructureDefinition def) && def.Cost.Count > 0, $"{tile.Type} is not a buildable catalog floor");
                Assert.True(world.Records.TryGetRecord(x, y, out StructureRecord record));
                Assert.Equal(StructureOwners.Village, record.OwnerId);
                if (!InPlot(layout, x, y))
                {
                    Assert.Equal(paving, tile.Type);
                }

                checkedTiles++;
            }
        }

        Assert.True(checkedTiles > 500, $"only {checkedTiles} paved tiles checked");
    }

    private static float Along(in LandmarkPath street, float x, float y)
    {
        if (street.DistanceSquaredTo(x, y) > 0.01f)
        {
            return -1f;
        }

        return MathF.Sqrt(((x - street.X0) * (x - street.X0)) + ((y - street.Y0) * (y - street.Y0)));
    }

    private static bool InPlot(LandmarkLayout layout, int x, int y)
    {
        foreach (VillagePlot plot in layout.Plots)
        {
            if (x >= plot.OriginX && x < plot.OriginX + plot.Width && y >= plot.OriginY && y < plot.OriginY + plot.Height)
            {
                return true;
            }
        }

        return false;
    }
}
