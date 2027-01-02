// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Immutable;

namespace Carbon.Maps.Caverns.Hidden;

/// <summary>
/// A side chamber behind a cracked wall (ADR-228 D11): the tiles the wall stands on, the floor behind it and the cache it
/// may hold, all in world tiles. The seed draws it, so the server and every client know the same one.
/// </summary>
public sealed class HiddenChamberSite
{
    private readonly int _minX;
    private readonly int _minY;
    private readonly int _width;
    private readonly bool[] _floor;

    internal HiddenChamberSite(
        ImmutableArray<(int TileX, int TileY)> wall, ReadOnlySpan<(int TileX, int TileY)> floor, (int TileX, int TileY)? cache)
    {
        this.Wall = wall;
        this.Cache = cache;
        this.Floor = [.. floor];
        int minX = int.MaxValue;
        int minY = int.MaxValue;
        int maxX = int.MinValue;
        int maxY = int.MinValue;
        foreach ((int x, int y) in floor)
        {
            minX = Math.Min(minX, x);
            minY = Math.Min(minY, y);
            maxX = Math.Max(maxX, x);
            maxY = Math.Max(maxY, y);
        }

        _minX = minX;
        _minY = minY;
        _width = maxX - minX + 1;
        _floor = new bool[_width * (maxY - minY + 1)];
        foreach ((int x, int y) in floor)
        {
            _floor[((y - minY) * _width) + (x - minX)] = true;
        }
    }

    /// <summary>Gets the tiles the cracked wall stands on: one or two, side by side.</summary>
    public ImmutableArray<(int TileX, int TileY)> Wall { get; }

    /// <summary>Gets the floor behind the wall.</summary>
    public ImmutableArray<(int TileX, int TileY)> Floor { get; }

    /// <summary>Gets the tile of the chamber's miner's cache, when it has one.</summary>
    public (int TileX, int TileY)? Cache { get; }

    /// <summary>Gets whether a tile lies behind the wall. Allocates nothing.</summary>
    public bool Contains(int tileX, int tileY)
    {
        int x = tileX - _minX;
        int y = tileY - _minY;
        return (uint)x < (uint)_width && (uint)y < (uint)(_floor.Length / _width) && _floor[(y * _width) + x];
    }
}
