// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;

namespace Carbon.Maps.Tests;

/// <summary>One made mine, read back as the shaft's functions see it.</summary>
internal sealed class DeepShaftMine : IDisposable
{
    public const float TileSize = 32f;

    private DeepShaftMine(ulong seed, CaveEntranceSite site)
    {
        this.Site = site;
        CavernPocketPlan plan = CavernPocketPlan.Build(seed, in site, TileSize, MineCatalog.Shipped, clearShaftWay: false);
        this.Floor = FloorOf(plan, in site);
        this.Reserved = ReservedOf(plan, in site);
        this.Props = PropsOf(plan, in site);
    }

    public CaveEntranceSite Site { get; }

    public CavernFloor Floor { get; }

    public CavernReservedSpots Reserved { get; }

    public List<CavernPropEntry> Props { get; }

    public static IEnumerable<(ulong Seed, DeepShaftMine Mine)> Sample(int reach, params ulong[] seeds)
    {
        foreach (ulong seed in seeds)
        {
            ProceduralWorldGenerator surface = new(seed);
            for (int cy = -reach; cy <= reach; cy++)
            {
                for (int cx = -reach; cx <= reach; cx++)
                {
                    CaveEntranceSite site = surface.Caves.GetCell(cx, cy);
                    if (site.Exists)
                    {
                        using DeepShaftMine mine = new(seed, site);
                        yield return (seed, mine);
                    }
                }
            }
        }
    }

    /// <summary>
    /// The steps from the ladder to every tile a walker reaches: open floor on the ladder's level, with no chest, cache or
    /// solid thing on it. -1 where none leads.
    /// </summary>
    public int[] Walk(List<CavernPropEntry> props)
    {
        const int Grid = CavernPocketPlan.GridSize;
        DeepShaftFloor floor = DeepShaftFloor.From(this.Floor, this.Site, this.Reserved);
        bool[] solid = new bool[CavernPocketPlan.TileCount];
        foreach (CavernPropEntry entry in props)
        {
            if (entry.Prop.IsSolid)
            {
                (int x, int y) = DeepShaftFloor.Local(
                    this.Site,
                    (TileSpace.TileOf(entry.Prop.WorldPositionX, TileSize), TileSpace.TileOf(entry.Prop.WorldPositionY, TileSize)));
                solid[(y * Grid) + x] = true;
            }
        }

        int[] steps = new int[CavernPocketPlan.TileCount];
        Array.Fill(steps, -1);
        steps[DeepShaftFloor.Ladder] = 0;
        Queue<int> open = new([DeepShaftFloor.Ladder]);
        while (open.TryDequeue(out int at))
        {
            foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(-1, 0), (1, 0), (0, -1), (0, 1)])
            {
                int x = (at % Grid) + dx;
                int y = (at / Grid) + dy;
                int next = (y * Grid) + x;
                if (floor.IsOpen(x, y) && !solid[next] && steps[next] < 0)
                {
                    steps[next] = steps[at] + 1;
                    open.Enqueue(next);
                }
            }
        }

        return steps;
    }

    public void Dispose() => this.Floor.Dispose();

    // The floor of a made plan, read back as it was when the shaft was chosen: a hidden chamber is carved after that.
    private static CavernFloor FloorOf(CavernPocketPlan plan, in CaveEntranceSite site)
    {
        HashSet<(int X, int Y)> chamber = plan.HiddenChamber is { } hidden ? [.. hidden.Floor, .. hidden.Wall] : [];
        CavernFloor floor = new();
        for (int y = 0; y < CavernPocketPlan.GridSize; y++)
        {
            for (int x = 0; x < CavernPocketPlan.GridSize; x++)
            {
                _ = plan.TrySampleTile(
                    site.TileX + x - CavernPocketPlan.HalfExtent, site.TileY + y - CavernPocketPlan.HalfExtent, out MapTile tile);
                if (!tile.IsSolid && !chamber.Contains((site.TileX + x - CavernPocketPlan.HalfExtent, site.TileY + y - CavernPocketPlan.HalfExtent)))
                {
                    floor.Open(x, y, default);
                }

                floor.SetHeight(x, y, tile.HeightLevel);
            }
        }

        return floor;
    }

    private static CavernReservedSpots ReservedOf(CavernPocketPlan plan, in CaveEntranceSite site)
    {
        GrandHallSites? hall = plan.HasGrandHall ? new GrandHallSites(plan.GrandHallBossTile, plan.GrandHallChestTile) : null;
        (int X, int Y)[] caches = new (int X, int Y)[plan.MinerCaches.Length];
        for (int i = 0; i < caches.Length; i++)
        {
            caches[i] = DeepShaftFloor.Local(in site, plan.MinerCaches[i]);
        }

        (int X, int Y)? lode = plan.Motherlode is { } mass ? DeepShaftFloor.Local(in site, (mass.TileX, mass.TileY)) : null;
        return new CavernReservedSpots(hall, caches, lode);
    }

    private static List<CavernPropEntry> PropsOf(CavernPocketPlan plan, in CaveEntranceSite site)
    {
        List<CavernPropEntry> props = [];
        int first = Chunk2D.ToChunkCoord(site.TileX - CavernPocketPlan.HalfExtent);
        int last = Chunk2D.ToChunkCoord(site.TileX + CavernPocketPlan.HalfExtent - 1);
        int top = Chunk2D.ToChunkCoord(site.TileY - CavernPocketPlan.HalfExtent);
        int bottom = Chunk2D.ToChunkCoord(site.TileY + CavernPocketPlan.HalfExtent - 1);
        for (int cy = top; cy <= bottom; cy++)
        {
            for (int cx = first; cx <= last; cx++)
            {
                Chunk2D chunk = new(cx, cy);
                plan.CopyPropsForChunk(chunk, cx, cy);
                foreach (MapProp prop in chunk.Props)
                {
                    props.Add(new CavernPropEntry(cx, cy, prop));
                }
            }
        }

        return props;
    }
}
