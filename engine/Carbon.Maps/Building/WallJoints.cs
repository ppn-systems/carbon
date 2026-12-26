// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// How the walls and doors of a <see cref="BuildingGrid"/> join the walls beside them (autotiling): each carries a mask of
/// the sides it is joined on.
/// </summary>
internal sealed class WallJoints
{
    private readonly ConcurrentDictionary<(int X, int Y), StructureTile> _pieces;
    private readonly Action<int, int, WallConnectivityMask>? _onJoined;
    private readonly Func<int, int, bool> _isConnectable;

    public WallJoints(ConcurrentDictionary<(int X, int Y), StructureTile> pieces, Action<int, int, WallConnectivityMask>? onJoined)
    {
        _pieces = pieces;
        _onJoined = onJoined;
        _isConnectable = this.IsConnectableAt;
    }

    /// <summary>Gets the piece as it stands on the tile, with the sides it joins on.</summary>
    public StructureTile Fitted(int x, int y, StructureTile piece) => WallAutotiler.CanConnectToWall(piece.Category)
        ? piece.WithConnectivity(WallAutotiler.ComputeConnectivity(x, y, _isConnectable))
        : piece;

    /// <summary>Joins the wall on a tile again; <see langword="false"/> when no wall stands there.</summary>
    public bool TryJoin(int x, int y, out WallConnectivityMask mask)
    {
        if (!this.IsConnectableAt(x, y))
        {
            mask = default;
            return false;
        }

        mask = WallAutotiler.ComputeConnectivity(x, y, _isConnectable);
        _pieces[(x, y)] = _pieces[(x, y)].WithConnectivity(mask);
        return true;
    }

    /// <summary>Joins the four walls beside a changed tile again and tells of each.</summary>
    public void JoinBeside(int x, int y)
    {
        this.Join(x, y - 1);
        this.Join(x + 1, y);
        this.Join(x, y + 1);
        this.Join(x - 1, y);
    }

    private void Join(int x, int y)
    {
        if (this.TryJoin(x, y, out WallConnectivityMask mask))
        {
            _onJoined?.Invoke(x, y, mask);
        }
    }

    private bool IsConnectableAt(int x, int y) =>
        _pieces.TryGetValue((x, y), out StructureTile neighbor) &&
        !neighbor.IsDestroyed &&
        WallAutotiler.CanConnectToWall(neighbor.Category);
}
