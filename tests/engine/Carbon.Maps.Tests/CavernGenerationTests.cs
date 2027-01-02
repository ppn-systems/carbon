// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class CavernGenerationTests
{
    [Fact]
    public void CaveEntranceResolver_PlacesSparseDeterministicSitesAwayFromOriginAndVillages()
    {
        ProceduralWorldGenerator genA = new(1337UL);
        ProceduralWorldGenerator genB = new(1337UL);

        int activeCount = 0;
        int totalCells = 0;
        for (int cy = -4; cy <= 4; cy++)
        {
            for (int cx = -4; cx <= 4; cx++)
            {
                totalCells++;
                CaveEntranceSite a = genA.Caves.GetCell(cx, cy);
                CaveEntranceSite b = genB.Caves.GetCell(cx, cy);
                a.Should().Be(b, "cave placement must be deterministic per seed");

                if (!a.Exists)
                {
                    continue;
                }

                activeCount++;
                long distSq = ((long)a.TileX * a.TileX) + ((long)a.TileY * a.TileY);
                distSq.Should().BeGreaterThanOrEqualTo((long)CaveEntranceResolver.MinOriginDistanceTiles * CaveEntranceResolver.MinOriginDistanceTiles);
                genA.Landmarks.IsNearAny(a.TileX, a.TileY, CaveEntranceResolver.VillageClearanceTiles - 1).Should().BeFalse();

                MapTile tile = genA.SampleTile(a.TileX, a.TileY);
                tile.IsSolid.Should().BeFalse();
                tile.Biome.Should().NotBe(BiomeKind.DeepOcean).And.NotBe(BiomeKind.ShallowWater).And.NotBe(BiomeKind.BeachSand);
            }
        }

        activeCount.Should().BeGreaterThan(0).And.BeLessThan(totalCells, "cave entrances should be sparse rather than in every cell");
    }

    [Fact]
    public void CavernWorldGenerator_CarvesConnectedMultiChamberCavernWithMineralsAndZeroWarmAllocation()
    {
        CavernWorldGenerator cavern = new(1337UL);
        CaveEntranceSite site = FindFirstActiveSite(cavern.Caves);
        site.Exists.Should().BeTrue();

        MapTile center = cavern.SampleTile(site.TileX, site.TileY);
        center.Biome.Should().Be(BiomeKind.Cavern);
        center.IsSolid.Should().BeFalse();
        center.HeightLevel.Should().Be(0);

        MapTile outsidePocket = cavern.SampleTile(site.TileX + 90, site.TileY);
        outsidePocket.Biome.Should().Be(BiomeKind.Cavern);
        outsidePocket.IsSolid.Should().BeTrue();
        outsidePocket.HeightLevel.Should().Be(2);

        // Verify 100% walkability connectivity from (site.TileX, site.TileY) across the entire pocket.
        const int Half = CavernPocketPlan.HalfExtent;
        const int Size = CavernPocketPlan.GridSize;
        bool[] walkable = new bool[Size * Size];
        int walkableCount = 0;
        for (int ly = 0; ly < Size; ly++)
        {
            for (int lx = 0; lx < Size; lx++)
            {
                MapTile t = cavern.SampleTile(site.TileX + lx - Half, site.TileY + ly - Half);
                if (!t.IsSolid)
                {
                    walkable[(ly * Size) + lx] = true;
                    walkableCount++;
                }
            }
        }

        walkableCount.Should().BeGreaterThanOrEqualTo(1200, "cavern pockets should have substantial multi-chamber floor area");

        bool[] visited = new bool[Size * Size];
        Queue<int> queue = new();
        int startIdx = (Half * Size) + Half;
        visited[startIdx] = true;
        queue.Enqueue(startIdx);
        int reached = 0;
        while (queue.Count > 0)
        {
            int cur = queue.Dequeue();
            reached++;
            int x = cur % Size;
            int y = cur / Size;
            TryEnqueue(x - 1, y);
            TryEnqueue(x + 1, y);
            TryEnqueue(x, y - 1);
            TryEnqueue(x, y + 1);
        }

        reached.Should().Be(walkableCount, "every walkable cavern tile must be reachable from the CaveExit ladder");

        // Verify mineral props spawn inside the cavern while keeping the 4-tile exit pad clear.
        int minCx = Chunk2D.ToChunkCoord(site.TileX - Half);
        int maxCx = Chunk2D.ToChunkCoord(site.TileX + Half);
        int minCy = Chunk2D.ToChunkCoord(site.TileY - Half);
        int maxCy = Chunk2D.ToChunkCoord(site.TileY + Half);
        int mineralCount = 0;
        for (int cy = minCy; cy <= maxCy; cy++)
        {
            for (int cx = minCx; cx <= maxCx; cx++)
            {
                Chunk2D chunk = cavern.GenerateChunk(cx, cy);
                int originX = cx * Chunk2D.Size;
                int originY = cy * Chunk2D.Size;
                for (int i = 0; i < chunk.Props.Count; i++)
                {
                    MapProp p = chunk.Props[i];
                    int wx = originX + p.LocalTileX;
                    int wy = originY + p.LocalTileY;
                    long distSq = ((long)(wx - site.TileX) * (wx - site.TileX)) + ((long)(wy - site.TileY) * (wy - site.TileY));
                    distSq.Should().BeGreaterThan(20, "exit landing pad must remain clear of natural props");
                    if (p.Category == PropCategory.Mineral)
                    {
                        mineralCount++;
                    }
                }
            }
        }

        mineralCount.Should().BeGreaterThanOrEqualTo(25, "caverns should be rich in ore veins and stone");

        // Warm PopulateChunk must allocate 0 bytes.
        int siteChunkX = Chunk2D.ToChunkCoord(site.TileX);
        int siteChunkY = Chunk2D.ToChunkCoord(site.TileY);
        Chunk2D warmChunk = new(siteChunkX, siteChunkY);
        AllocationResult alloc = AllocationProbe.Measure(8, warmupIterations: 4, _ => cavern.PopulateChunk(warmChunk, siteChunkX, siteChunkY));
        alloc.Bytes.Should().Be(0);

        void TryEnqueue(int nx, int ny)
        {
            if ((uint)nx >= Size || (uint)ny >= Size)
            {
                return;
            }

            int idx = (ny * Size) + nx;
            if (walkable[idx] && !visited[idx])
            {
                visited[idx] = true;
                queue.Enqueue(idx);
            }
        }
    }

    [Fact]
    public void Overworld_HasLowerMineralDensityThanCavernInterior()
    {
        ProceduralWorldGenerator overworld = new(1337UL);
        CavernWorldGenerator cavern = new(1337UL);
        CaveEntranceSite site = FindFirstActiveSite(cavern.Caves);

        int surfaceMinerals = 0;
        int surfaceWalkable = 0;
        for (int cy = -3; cy <= 3; cy++)
        {
            for (int cx = -3; cx <= 3; cx++)
            {
                Chunk2D chunk = overworld.GenerateChunk(cx, cy);
                for (int ly = 0; ly < Chunk2D.Size; ly++)
                {
                    for (int lx = 0; lx < Chunk2D.Size; lx++)
                    {
                        if (!chunk.GetTile(lx, ly).IsSolid)
                        {
                            surfaceWalkable++;
                        }
                    }
                }

                for (int i = 0; i < chunk.Props.Count; i++)
                {
                    if (chunk.Props[i].Category == PropCategory.Mineral)
                    {
                        surfaceMinerals++;
                    }
                }
            }
        }

        int cavernMinerals = 0;
        int cavernWalkable = 0;
        int minCx = Chunk2D.ToChunkCoord(site.TileX - CavernPocketPlan.HalfExtent);
        int maxCx = Chunk2D.ToChunkCoord(site.TileX + CavernPocketPlan.HalfExtent);
        int minCy = Chunk2D.ToChunkCoord(site.TileY - CavernPocketPlan.HalfExtent);
        int maxCy = Chunk2D.ToChunkCoord(site.TileY + CavernPocketPlan.HalfExtent);
        for (int cy = minCy; cy <= maxCy; cy++)
        {
            for (int cx = minCx; cx <= maxCx; cx++)
            {
                Chunk2D chunk = cavern.GenerateChunk(cx, cy);
                for (int ly = 0; ly < Chunk2D.Size; ly++)
                {
                    for (int lx = 0; lx < Chunk2D.Size; lx++)
                    {
                        if (!chunk.GetTile(lx, ly).IsSolid)
                        {
                            cavernWalkable++;
                        }
                    }
                }

                for (int i = 0; i < chunk.Props.Count; i++)
                {
                    if (chunk.Props[i].Category == PropCategory.Mineral)
                    {
                        cavernMinerals++;
                    }
                }
            }
        }

        float surfaceDensity = surfaceMinerals / (float)surfaceWalkable;
        float cavernDensity = cavernMinerals / (float)cavernWalkable;
        cavernDensity.Should().BeGreaterThan(surfaceDensity * 2f);
    }

    [Fact]
    public void CavernWorldGenerator_PlacesAtmosphericAndCreepyUndergroundDecorations()
    {
        CavernWorldGenerator cavern = new(1337UL);
        CaveEntranceSite site = FindFirstActiveSite(cavern.Caves);
        site.Exists.Should().BeTrue();

        int minCx = Chunk2D.ToChunkCoord(site.TileX - CavernPocketPlan.HalfExtent);
        int maxCx = Chunk2D.ToChunkCoord(site.TileX + CavernPocketPlan.HalfExtent);
        int minCy = Chunk2D.ToChunkCoord(site.TileY - CavernPocketPlan.HalfExtent);
        int maxCy = Chunk2D.ToChunkCoord(site.TileY + CavernPocketPlan.HalfExtent);

        MineRow row = MineCatalog.Shipped[MineCatalog.Shipped.KindOf(site.SurfaceBiome)];
        HashSet<MapPropKind> found = [];
        int soulBraziers = 0;
        int stalagmites = 0;
        for (int cy = minCy; cy <= maxCy; cy++)
        {
            for (int cx = minCx; cx <= maxCx; cx++)
            {
                Chunk2D chunk = cavern.GenerateChunk(cx, cy);
                int originX = cx * Chunk2D.Size;
                int originY = cy * Chunk2D.Size;
                for (int i = 0; i < chunk.Props.Count; i++)
                {
                    MapProp p = chunk.Props[i];
                    MapTile tile = cavern.SampleTile(originX + p.LocalTileX, originY + p.LocalTileY);
                    tile.IsSolid.Should().BeFalse($"cavern prop {p.Type} must sit on a walkable tile");

                    _ = found.Add(p.Type);
                    if (p.Type == MapPropKind.SoulBrazier)
                    {
                        soulBraziers++;
                    }
                    else if (p.Type == MapPropKind.StalagmiteSpire)
                    {
                        stalagmites++;
                    }
                }
            }
        }

        found.Should().Contain(row.Scatter.Select(item => item.Prop), "what the kind has lying about lies in its mine");
        soulBraziers.Should().BeGreaterThan(0);
        stalagmites.Should().BeGreaterThan(0);
    }

    [Fact]
    public void CavernWorldGenerator_ExposesGrandHallBossAndChestSitesAndMaterializesCryptChest()
    {
        CavernWorldGenerator cavern = new(1337UL);
        CaveEntranceSite site = FindFirstActiveSite(cavern.Caves);
        site.Exists.Should().BeTrue();

        CavernWorldGenerator sites = cavern;
        sites.PocketStride.Should().Be(CaveEntranceResolver.CellSize);
        sites.TryGetPocketGrandHall(site.CellX, site.CellY, out (int TileX, int TileY) bossTile, out (int TileX, int TileY) chestTile)
            .Should().BeTrue();

        bossTile.Should().NotBe(chestTile);
        cavern.SampleTile(bossTile.TileX, bossTile.TileY).IsSolid.Should().BeFalse();
        cavern.SampleTile(chestTile.TileX, chestTile.TileY).IsSolid.Should().BeFalse();

        int exitDxBoss = bossTile.TileX - site.TileX;
        int exitDyBoss = bossTile.TileY - site.TileY;
        ((exitDxBoss * exitDxBoss) + (exitDyBoss * exitDyBoss)).Should().BeGreaterThanOrEqualTo(12 * 12);

        int exitDxChest = chestTile.TileX - site.TileX;
        int exitDyChest = chestTile.TileY - site.TileY;
        ((exitDxChest * exitDxChest) + (exitDyChest * exitDyChest)).Should().BeGreaterThanOrEqualTo(12 * 12);

        ChunkWorld2D world = new(cavern);
        (int TileX, int TileY)? callbackChest = null;
        CavePortalStreamer streamer = new(world, (tx, ty) => callbackChest = (tx, ty));
        int placed = streamer.EnsureCellForChunk(
            Chunk2D.ToChunkCoord(site.TileX),
            Chunk2D.ToChunkCoord(site.TileY));

        placed.Should().Be(3 + cavern.MinerCachesOf(site.CellX, site.CellY).Length, "the ladder, the chest, the shaft and the miner's caches");
        callbackChest.Should().Be(chestTile);
        world.Buildings.TryGetStructure(chestTile.TileX, chestTile.TileY, out StructureTile chest).Should().BeTrue();
        chest.Type.Should().Be(StructureKind.CryptChest);
    }

    private static CaveEntranceSite FindFirstActiveSite(CaveEntranceResolver resolver)
    {
        for (int cy = -5; cy <= 5; cy++)
        {
            for (int cx = -5; cx <= 5; cx++)
            {
                CaveEntranceSite site = resolver.GetCell(cx, cy);
                if (site.Exists)
                {
                    return site;
                }
            }
        }

        return default;
    }
}
