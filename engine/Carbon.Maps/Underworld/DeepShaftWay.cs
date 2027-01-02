// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;

namespace Carbon.Maps.Underworld;

/// <summary>
/// Clears the way from the ladder to the shaft (ADR-227 D1): it takes the way with the fewest things on it that stop a
/// walker, removes those and the traps on it, and leaves the shaft and the tiles round it bare. The motherlode is never
/// removed; the way goes round it.
/// </summary>
internal static class DeepShaftWay
{
    /// <summary>The widest a walker's body is taken to be, in world units, on each side of the middle of the way.</summary>
    public const float WalkerRadius = 12f;

    private const int TrapCost = 1;
    private const int SolidCost = 1000;

    /// <summary>Removes what is in the way and gives the tiles of the way, the shaft first.</summary>
    public static List<(int X, int Y)> Clear(
        CavernFloor floor,
        MineCatalog mines,
        in CaveEntranceSite site,
        in CavernReservedSpots reserved,
        float tileSize,
        List<CavernPropEntry> props,
        (int X, int Y) shaft)
    {
        DeepShaftFloor walked = DeepShaftFloor.From(floor, in site, in reserved);
        int[] weight = new int[CavernPocketPlan.TileCount];
        foreach (CavernPropEntry entry in props)
        {
            if (TryTileOf(entry.Prop, in site, tileSize, out int at))
            {
                if (entry.Prop.IsSolid)
                {
                    weight[at] += SolidCost;
                }
                else if (mines.TryGetTrap(entry.Prop.Type, out _))
                {
                    weight[at] += TrapCost;
                }
            }
        }

        List<(int X, int Y)> way = Cheapest(walked, weight, shaft);
        Vector2[] middles = new Vector2[way.Count];
        HashSet<int> onWay = new(way.Count);
        for (int i = 0; i < way.Count; i++)
        {
            middles[i] = new Vector2(
                TileSpace.Middle(site.TileX + way[i].X - CavernPocketPlan.HalfExtent, tileSize),
                TileSpace.Middle(site.TileY + way[i].Y - CavernPocketPlan.HalfExtent, tileSize));
            _ = onWay.Add((way[i].Y * DeepShaftFloor.Grid) + way[i].X);
        }

        int kept = 0;
        for (int i = 0; i < props.Count; i++)
        {
            if (!IsInTheWay(props[i].Prop, mines, in site, tileSize, shaft, onWay, middles))
            {
                props[kept++] = props[i];
            }
        }

        props.RemoveRange(kept, props.Count - kept);
        return way;
    }

    private static bool IsInTheWay(
        in MapProp prop,
        MineCatalog mines,
        in CaveEntranceSite site,
        float tileSize,
        (int X, int Y) shaft,
        HashSet<int> onWay,
        Vector2[] middles)
    {
        if (prop.Type == MapPropKind.Motherlode || !TryTileOf(in prop, in site, tileSize, out int at))
        {
            return false;
        }

        // Nothing at all stands at or beside the shaft.
        if (Math.Abs((at % DeepShaftFloor.Grid) - shaft.X) <= 1 && Math.Abs((at / DeepShaftFloor.Grid) - shaft.Y) <= 1)
        {
            return true;
        }

        if (!prop.IsSolid)
        {
            return onWay.Contains(at) && mines.TryGetTrap(prop.Type, out _);
        }

        if (onWay.Contains(at))
        {
            return true;
        }

        // A body from the next tile can still lean into the way.
        float reach = prop.CollisionRadius + WalkerRadius;
        Vector2 where = new(prop.WorldPositionX, prop.WorldPositionY);
        foreach (Vector2 middle in middles)
        {
            if (Vector2.DistanceSquared(where, middle) < reach * reach)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryTileOf(in MapProp prop, in CaveEntranceSite site, float tileSize, out int at)
    {
        int x = TileSpace.TileOf(prop.WorldPositionX, tileSize) - site.TileX + CavernPocketPlan.HalfExtent;
        int y = TileSpace.TileOf(prop.WorldPositionY, tileSize) - site.TileY + CavernPocketPlan.HalfExtent;
        at = (y * DeepShaftFloor.Grid) + x;
        return (uint)x < DeepShaftFloor.Grid && (uint)y < DeepShaftFloor.Grid;
    }

    private static List<(int X, int Y)> Cheapest(DeepShaftFloor floor, int[] weight, (int X, int Y) to)
    {
        const int Grid = DeepShaftFloor.Grid;
        int[] from = new int[CavernPocketPlan.TileCount];
        int[] cost = new int[CavernPocketPlan.TileCount];
        Array.Fill(from, -1);
        Array.Fill(cost, int.MaxValue);
        PriorityQueue<int, int> open = new();
        cost[DeepShaftFloor.Ladder] = 0;
        open.Enqueue(DeepShaftFloor.Ladder, 0);
        int goal = (to.Y * Grid) + to.X;
        while (open.TryDequeue(out int at, out int reached) && at != goal)
        {
            if (reached > cost[at])
            {
                continue;
            }

            int x = at % Grid;
            int y = at / Grid;
            Relax(x - 1, y, at, reached);
            Relax(x + 1, y, at, reached);
            Relax(x, y - 1, at, reached);
            Relax(x, y + 1, at, reached);
        }

        List<(int X, int Y)> way = [];
        for (int at = goal; at >= 0 && cost[goal] != int.MaxValue; at = from[at])
        {
            way.Add((at % Grid, at / Grid));
        }

        return way;

        void Relax(int x, int y, int before, int reached)
        {
            if (!floor.IsOpen(x, y))
            {
                return;
            }

            int next = (y * Grid) + x;
            int total = reached + 1 + weight[next];
            if (total < cost[next])
            {
                cost[next] = total;
                from[next] = before;
                open.Enqueue(next, total);
            }
        }
    }
}
