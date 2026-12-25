// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Maps.Noise;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Which tiles of one cavern pocket can be walked and how high they are, addressed from the pocket's corner (ADR-076). It
/// lends its grids from the shared pool, so it lives no longer than the build of the pocket.
/// </summary>
internal sealed class CavernFloor : IDisposable
{
    private readonly bool[] _walkable = ArrayPool<bool>.Shared.Rent(CavernPocketPlan.TileCount);
    private readonly byte[] _chamberKinds = ArrayPool<byte>.Shared.Rent(CavernPocketPlan.TileCount);
    private readonly byte[] _heightLevels = ArrayPool<byte>.Shared.Rent(CavernPocketPlan.TileCount);

    public CavernFloor()
    {
        Array.Clear(_walkable, 0, CavernPocketPlan.TileCount);
        Array.Clear(_chamberKinds, 0, CavernPocketPlan.TileCount);
        Array.Clear(_heightLevels, 0, CavernPocketPlan.TileCount);
    }

    public bool IsWalkable(int x, int y) => _walkable[(y * CavernPocketPlan.GridSize) + x];

    public byte HeightAt(int x, int y) => _heightLevels[(y * CavernPocketPlan.GridSize) + x];

    public CavernChamberKind ChamberKindAt(int x, int y) => (CavernChamberKind)_chamberKinds[(y * CavernPocketPlan.GridSize) + x];

    /// <summary>Carves the layout, smooths the walls, closes what the entrance cannot reach and sets the heights.</summary>
    public void Shape(CavernLayout layout, FractalNoise2D wallNoise, FractalNoise2D floorNoise)
    {
        this.CarveChambersAndTunnels(layout, wallNoise);
        this.SmoothWalls();
        this.EnsureConnectedFromCenter();
        this.BuildHeightLevels(floorNoise);
    }

    public bool HasFloorMargin(int x, int y, int margin)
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
                if ((uint)nx >= GridSize || !_walkable[(ny * GridSize) + nx])
                {
                    return false;
                }
            }
        }

        return true;
    }

    public bool TryFindWalkableNear(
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

                    if (!_walkable[(y * GridSize) + x])
                    {
                        continue;
                    }

                    if (preferMargin && !this.HasFloorMargin(x, y, margin: 1))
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

    public void Dispose()
    {
        ArrayPool<bool>.Shared.Return(_walkable);
        ArrayPool<byte>.Shared.Return(_chamberKinds);
        ArrayPool<byte>.Shared.Return(_heightLevels);
    }

    private void CarveChambersAndTunnels(CavernLayout layout, FractalNoise2D wallNoise)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        const int GridSize = CavernPocketPlan.GridSize;
        const int Samples = 14;
        IReadOnlyList<CavernChamber> chambers = layout.Chambers;
        IReadOnlyList<CavernTunnel> tunnels = layout.Tunnels;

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
                    _walkable[idx] = true;
                    _chamberKinds[idx] = kind;
                }
            }
        }
    }

    private void SmoothWalls()
    {
        const int GridSize = CavernPocketPlan.GridSize;
        const int TileCount = CavernPocketPlan.TileCount;
        bool[] scratch = ArrayPool<bool>.Shared.Rent(TileCount);
        try
        {
            for (int pass = 0; pass < 2; pass++)
            {
                Array.Copy(_walkable, scratch, TileCount);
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
                            _walkable[idx] = true;
                        }
                        else if (scratch[idx] && solidNeighbors >= 3)
                        {
                            _walkable[idx] = false;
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

    private void EnsureConnectedFromCenter()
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
            _walkable[startIdx] = true;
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
                if (_walkable[i] && !visited[i])
                {
                    _walkable[i] = false;
                }
            }

            void TryVisit(int nx, int ny)
            {
                if ((uint)nx >= GridSize || (uint)ny >= GridSize)
                {
                    return;
                }

                int nextIndex = (ny * GridSize) + nx;
                if (_walkable[nextIndex] && !visited[nextIndex])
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

    private void BuildHeightLevels(FractalNoise2D floorNoise)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        const int GridSize = CavernPocketPlan.GridSize;
        for (int y = 0; y < GridSize; y++)
        {
            for (int x = 0; x < GridSize; x++)
            {
                int idx = (y * GridSize) + x;
                if (!_walkable[idx])
                {
                    _heightLevels[idx] = 2;
                    continue;
                }

                if (_chamberKinds[idx] == (byte)CavernChamberKind.GrandHall)
                {
                    int dx = x - HalfExtent;
                    int dy = y - HalfExtent;
                    if ((dx * dx) + (dy * dy) >= 18 * 18 && this.HasFloorMargin(x, y, margin: 3))
                    {
                        float terrace = floorNoise.Evaluate(x * 0.11f, y * 0.11f, octaves: 2);
                        if (terrace >= 0.57f)
                        {
                            _heightLevels[idx] = 1;
                            continue;
                        }
                    }
                }

                _heightLevels[idx] = 0;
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
}
