// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;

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

    /// <summary>Gets which tiles are open, row by row, for the steps that shape the floor.</summary>
    public Span<bool> Walkable => _walkable.AsSpan(0, CavernPocketPlan.TileCount);

    public void Open(int x, int y, CavernChamberKind kind)
    {
        int index = (y * CavernPocketPlan.GridSize) + x;
        _walkable[index] = true;
        _chamberKinds[index] = (byte)kind;
    }

    public void SetHeight(int x, int y, byte level) => _heightLevels[(y * CavernPocketPlan.GridSize) + x] = level;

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
}
