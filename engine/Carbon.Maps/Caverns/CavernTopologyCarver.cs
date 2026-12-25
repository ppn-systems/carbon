// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Maps.Noise;
using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Carves the multi-chamber, 100%-connected subterranean topology and terrain tiles for one
/// <see cref="CavernPocketPlan"/> (ADR-076).
/// </summary>
internal static class CavernTopologyCarver
{
    public static void Carve(
        ulong seed,
        ulong pocketSeed,
        in CaveEntranceSite site,
        FractalNoise2D floorNoise,
        bool[] walkable,
        byte[] heightLevels,
        byte[] chamberKindAt,
        byte[] packedState,
        byte[] variants,
        float[][] moistureStripes,
        int moistureStripeLength,
        out bool hasGrandHall,
        out (int TileX, int TileY) grandHallBossTile,
        out (int TileX, int TileY) grandHallChestTile)
    {
        CavernLayout layout = CavernLayout.Draw(pocketSeed);
        FractalNoise2D wallNoise = new(pocketSeed ^ 0x9E3779B97F4A7C15UL);

        CarveChambersAndTunnels(layout.Chambers, layout.Tunnels, wallNoise, walkable, chamberKindAt);
        SmoothWalls(walkable);
        EnsureConnectedFromCenter(walkable);

        BuildHeightLevels(walkable, chamberKindAt, floorNoise, heightLevels);
        hasGrandHall = TrySelectGrandHallSites(layout.Chambers, walkable, in site, out grandHallBossTile, out grandHallChestTile);
        BuildTiles(seed, site, walkable, heightLevels, floorNoise, packedState, variants, moistureStripes, moistureStripeLength);
    }

    public static bool HasFloorMargin(bool[] walkable, int x, int y, int margin)
    {
        const int GridSize = CavernPocketPlan.GridSize;
        for (int dy = -margin; dy <= margin; dy++)
        {
            int ny = y + dy;
            if ((uint)ny >= GridSize)
            {
                return false;
            }

            for (int dx = -margin; dx <= margin; dx++)
            {
                int nx = x + dx;
                if ((uint)nx >= GridSize || !walkable[(ny * GridSize) + nx])
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static void CarveChambersAndTunnels(
        IReadOnlyList<CavernChamber> chambers,
        IReadOnlyList<CavernTunnel> tunnels,
        FractalNoise2D wallNoise,
        bool[] walkable,
        byte[] chamberKindAt)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        const int GridSize = CavernPocketPlan.GridSize;
        const int Samples = 14;

        ChamberBounds[] chamberBounds = new ChamberBounds[chambers.Count];
        for (int c = 0; c < chambers.Count; c++)
        {
            CavernChamber ch = chambers[c];
            float pad = (MathF.Max(ch.RadiusX, ch.RadiusY) * 1.22f) + 0.01f;
            chamberBounds[c] = new ChamberBounds(
                ch,
                ch.LocalX - pad,
                ch.LocalX + pad,
                ch.LocalY - pad,
                ch.LocalY + pad);
        }

        TunnelSampled[] tunnelBounds = new TunnelSampled[tunnels.Count];
        for (int t = 0; t < tunnels.Count; t++)
        {
            CavernTunnel tun = tunnels[t];
            Vector2[] pts = new Vector2[Samples + 1];
            float minX = float.MaxValue;
            float maxX = float.MinValue;
            float minY = float.MaxValue;
            float maxY = float.MinValue;
            for (int i = 0; i <= Samples; i++)
            {
                float u = i / (float)Samples;
                float inv = 1f - u;
                float w0 = inv * inv;
                float w1 = 2f * inv * u;
                float w2 = u * u;
                Vector2 q = (w0 * tun.Start) + (w1 * tun.Control) + (w2 * tun.End);
                pts[i] = q;
                minX = MathF.Min(minX, q.X);
                maxX = MathF.Max(maxX, q.X);
                minY = MathF.Min(minY, q.Y);
                maxY = MathF.Max(maxY, q.Y);
            }

            float pad = tun.HalfWidth + 0.76f;
            tunnelBounds[t] = new TunnelSampled(
                tun.HalfWidth,
                minX - pad,
                maxX + pad,
                minY - pad,
                maxY + pad,
                pts);
        }

        for (int ly = 2; ly < GridSize - 2; ly++)
        {
            float py = ly - HalfExtent;
            for (int lx = 2; lx < GridSize - 2; lx++)
            {
                float px = lx - HalfExtent;

                bool inAnyBounds = false;
                for (int c = 0; c < chamberBounds.Length; c++)
                {
                    ref readonly ChamberBounds cb = ref chamberBounds[c];
                    if (px >= cb.MinX && px <= cb.MaxX && py >= cb.MinY && py <= cb.MaxY)
                    {
                        inAnyBounds = true;
                        break;
                    }
                }

                if (!inAnyBounds)
                {
                    for (int t = 0; t < tunnelBounds.Length; t++)
                    {
                        ref readonly TunnelSampled tb = ref tunnelBounds[t];
                        if (px >= tb.MinX && px <= tb.MaxX && py >= tb.MinY && py <= tb.MaxY)
                        {
                            inAnyBounds = true;
                            break;
                        }
                    }
                }

                if (!inAnyBounds)
                {
                    continue;
                }

                float n = (wallNoise.Evaluate(px * 0.08f, py * 0.08f, octaves: 2) - 0.5f) * 2f;

                bool open = false;
                byte kind = (byte)CavernChamberKind.MidGrotto;

                for (int c = 0; c < chamberBounds.Length; c++)
                {
                    ref readonly ChamberBounds cb = ref chamberBounds[c];
                    if (px < cb.MinX || px > cb.MaxX || py < cb.MinY || py > cb.MaxY)
                    {
                        continue;
                    }

                    CavernChamber ch = cb.Chamber;
                    float dx = px - ch.LocalX;
                    float dy = py - ch.LocalY;
                    float rx = (dx * ch.CosRot) + (dy * ch.SinRot);
                    float ry = (-dx * ch.SinRot) + (dy * ch.CosRot);
                    float normSq = (rx * rx / (ch.RadiusX * ch.RadiusX)) + (ry * ry / (ch.RadiusY * ch.RadiusY));
                    float rimNoise = ch.Kind == CavernChamberKind.EntranceVestibule ? n * 0.08f : n * 0.22f;
                    float threshold = Math.Max(0.1f, 1.0f + rimNoise);
                    if (normSq <= threshold * threshold)
                    {
                        open = true;
                        kind = (byte)ch.Kind;
                        break;
                    }
                }

                if (!open)
                {
                    Vector2 p = new(px, py);
                    for (int t = 0; t < tunnelBounds.Length; t++)
                    {
                        ref readonly TunnelSampled tb = ref tunnelBounds[t];
                        if (px < tb.MinX || px > tb.MaxX || py < tb.MinY || py > tb.MaxY)
                        {
                            continue;
                        }

                        float minSq = float.MaxValue;
                        Vector2[] pts = tb.Points;
                        for (int i = 0; i < pts.Length; i++)
                        {
                            float dSq = Vector2.DistanceSquared(p, pts[i]);
                            if (dSq < minSq)
                            {
                                minSq = dSq;
                            }
                        }

                        float effectiveRadius = tb.HalfWidth + (n * 0.75f);
                        if (minSq <= effectiveRadius * effectiveRadius)
                        {
                            open = true;
                            break;
                        }
                    }
                }

                if (open)
                {
                    int idx = (ly * GridSize) + lx;
                    walkable[idx] = true;
                    chamberKindAt[idx] = kind;
                }
            }
        }
    }

    private static void SmoothWalls(bool[] walkable)
    {
        const int GridSize = CavernPocketPlan.GridSize;
        const int TileCount = CavernPocketPlan.TileCount;
        bool[] scratch = ArrayPool<bool>.Shared.Rent(TileCount);
        try
        {
            for (int pass = 0; pass < 2; pass++)
            {
                Array.Copy(walkable, scratch, TileCount);
                for (int y = 2; y < GridSize - 2; y++)
                {
                    for (int x = 2; x < GridSize - 2; x++)
                    {
                        int idx = (y * GridSize) + x;
                        int solidNeighbors =
                            (scratch[idx - 1] ? 0 : 1) +
                            (scratch[idx + 1] ? 0 : 1) +
                            (scratch[idx - GridSize] ? 0 : 1) +
                            (scratch[idx + GridSize] ? 0 : 1);

                        if (!scratch[idx] && solidNeighbors <= 1)
                        {
                            walkable[idx] = true;
                        }
                        else if (scratch[idx] && solidNeighbors >= 3)
                        {
                            walkable[idx] = false;
                        }
                    }
                }
            }
        }
        finally
        {
            ArrayPool<bool>.Shared.Return(scratch);
        }
    }

    private static void EnsureConnectedFromCenter(bool[] walkable)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        const int GridSize = CavernPocketPlan.GridSize;
        const int TileCount = CavernPocketPlan.TileCount;
        bool[] visited = ArrayPool<bool>.Shared.Rent(TileCount);
        int[] queue = ArrayPool<int>.Shared.Rent(TileCount);
        try
        {
            Array.Clear(visited, 0, TileCount);
            int head = 0;
            int tail = 0;

            int startIdx = (HalfExtent * GridSize) + HalfExtent;
            walkable[startIdx] = true;
            visited[startIdx] = true;
            queue[tail++] = startIdx;

            while (head < tail)
            {
                int cur = queue[head++];
                int x = cur % GridSize;
                int y = cur / GridSize;
                TryVisit(x - 1, y);
                TryVisit(x + 1, y);
                TryVisit(x, y - 1);
                TryVisit(x, y + 1);
            }

            for (int i = 0; i < TileCount; i++)
            {
                if (walkable[i] && !visited[i])
                {
                    walkable[i] = false;
                }
            }

            void TryVisit(int nx, int ny)
            {
                if ((uint)nx >= GridSize || (uint)ny >= GridSize)
                {
                    return;
                }

                int nextIndex = (ny * GridSize) + nx;
                if (walkable[nextIndex] && !visited[nextIndex])
                {
                    visited[nextIndex] = true;
                    queue[tail++] = nextIndex;
                }
            }
        }
        finally
        {
            ArrayPool<bool>.Shared.Return(visited);
            ArrayPool<int>.Shared.Return(queue);
        }
    }

    private static void BuildHeightLevels(bool[] walkable, byte[] chamberKindAt, FractalNoise2D floorNoise, byte[] levels)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        const int GridSize = CavernPocketPlan.GridSize;
        for (int y = 0; y < GridSize; y++)
        {
            for (int x = 0; x < GridSize; x++)
            {
                int idx = (y * GridSize) + x;
                if (!walkable[idx])
                {
                    levels[idx] = 2;
                    continue;
                }

                if (chamberKindAt[idx] == (byte)CavernChamberKind.GrandHall)
                {
                    int dx = x - HalfExtent;
                    int dy = y - HalfExtent;
                    if ((dx * dx) + (dy * dy) >= 18 * 18 && HasFloorMargin(walkable, x, y, margin: 3))
                    {
                        float terrace = floorNoise.Evaluate(x * 0.11f, y * 0.11f, octaves: 2);
                        if (terrace >= 0.57f)
                        {
                            levels[idx] = 1;
                            continue;
                        }
                    }
                }

                levels[idx] = 0;
            }
        }
    }

    private static void BuildTiles(
        ulong seed,
        in CaveEntranceSite site,
        bool[] walkable,
        byte[] heightLevels,
        FractalNoise2D floorNoise,
        byte[] packedState,
        byte[] variants,
        float[][] moistureStripes,
        int moistureStripeLength)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        const int GridSize = CavernPocketPlan.GridSize;
        for (int y = 0; y < GridSize; y++)
        {
            int wy = site.TileY + (y - HalfExtent);
            for (int x = 0; x < GridSize; x++)
            {
                int wx = site.TileX + (x - HalfExtent);
                int idx = (y * GridSize) + x;
                bool isSolid = !walkable[idx];
                byte height = heightLevels[idx];
                float detail = floorNoise.Evaluate(wx * 0.15f, wy * 0.15f, octaves: 2);
                byte variant = (byte)(SpatialHash.Hash32(seed, wx, wy, 0xCA7E41UL) & 0xFFU);

                packedState[idx] = (byte)((isSolid ? 0x80 : 0) | (height & 0x03));
                variants[idx] = variant;
                int stripe = idx / moistureStripeLength;
                int offset = idx - (stripe * moistureStripeLength);
                moistureStripes[stripe][offset] = Math.Clamp(detail, 0.25f, 0.75f);
            }
        }
    }

    private readonly record struct ChamberBounds(
        CavernChamber Chamber,
        float MinX,
        float MaxX,
        float MinY,
        float MaxY);

    private readonly record struct TunnelSampled(
        float HalfWidth,
        float MinX,
        float MaxX,
        float MinY,
        float MaxY,
        Vector2[] Points);

    private static bool TrySelectGrandHallSites(
        IReadOnlyList<CavernChamber> chambers,
        bool[] walkable,
        in CaveEntranceSite site,
        out (int TileX, int TileY) bossTile,
        out (int TileX, int TileY) chestTile)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        const int GridSize = CavernPocketPlan.GridSize;
        const int MinExitDistSq = 12 * 12;

        CavernChamber? primary = null;
        float bestArea = -1f;
        for (int i = 0; i < chambers.Count; i++)
        {
            CavernChamber ch = chambers[i];
            if (ch.Kind != CavernChamberKind.GrandHall)
            {
                continue;
            }

            float area = ch.RadiusX * ch.RadiusY;
            if (area > bestArea)
            {
                bestArea = area;
                primary = ch;
            }
        }

        if (primary is null)
        {
            bossTile = default;
            chestTile = default;
            return false;
        }

        int centerX = Math.Clamp(HalfExtent + (int)MathF.Round(primary.Value.LocalX), 2, GridSize - 3);
        int centerY = Math.Clamp(HalfExtent + (int)MathF.Round(primary.Value.LocalY), 2, GridSize - 3);

        if (!TryFindWalkableNear(walkable, centerX, centerY, maxRadius: 14, MinExitDistSq, (-1, -1), preferMargin: true, out (int X, int Y) bossLocal) &&
            !TryFindWalkableNear(walkable, centerX, centerY, maxRadius: 14, MinExitDistSq, (-1, -1), preferMargin: false, out bossLocal))
        {
            bossTile = default;
            chestTile = default;
            return false;
        }

        int targetChestX = Math.Clamp(bossLocal.X + 2, 2, GridSize - 3);
        int targetChestY = bossLocal.Y;
        if (!TryFindWalkableNear(walkable, targetChestX, targetChestY, maxRadius: 6, MinExitDistSq, bossLocal, preferMargin: true, out (int X, int Y) chestLocal) &&
            !TryFindWalkableNear(walkable, bossLocal.X, bossLocal.Y, maxRadius: 8, MinExitDistSq, bossLocal, preferMargin: false, out chestLocal))
        {
            bossTile = default;
            chestTile = default;
            return false;
        }

        bossTile = (site.TileX + (bossLocal.X - HalfExtent), site.TileY + (bossLocal.Y - HalfExtent));
        chestTile = (site.TileX + (chestLocal.X - HalfExtent), site.TileY + (chestLocal.Y - HalfExtent));
        return true;
    }

    private static bool TryFindWalkableNear(
        bool[] walkable,
        int originX,
        int originY,
        int maxRadius,
        int minExitDistSq,
        (int X, int Y) forbidden,
        bool preferMargin,
        out (int X, int Y) found)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        const int GridSize = CavernPocketPlan.GridSize;

        for (int r = 0; r <= maxRadius; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                int y = originY + dy;
                if ((uint)y >= GridSize)
                {
                    continue;
                }

                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r)
                    {
                        continue;
                    }

                    int x = originX + dx;
                    if ((uint)x >= GridSize || (x == forbidden.X && y == forbidden.Y))
                    {
                        continue;
                    }

                    int exitDx = x - HalfExtent;
                    int exitDy = y - HalfExtent;
                    if ((exitDx * exitDx) + (exitDy * exitDy) < minExitDistSq)
                    {
                        continue;
                    }

                    if (!walkable[(y * GridSize) + x])
                    {
                        continue;
                    }

                    if (preferMargin && !HasFloorMargin(walkable, x, y, margin: 1))
                    {
                        continue;
                    }

                    found = (x, y);
                    return true;
                }
            }
        }

        found = default;
        return false;
    }
}
