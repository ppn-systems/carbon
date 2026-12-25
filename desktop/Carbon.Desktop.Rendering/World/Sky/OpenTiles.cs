// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>
/// The tiles a view shows, read once a frame, with a running count of the land among them, so that a rectangle over
/// nothing but sky is known at once.
/// </summary>
internal sealed class OpenTiles(SkyAtlas atlas)
{
    private byte[] _tiles = [];

    // Entry (x, y) counts the land tiles left of column x and above row y.
    private int[] _land = [];
    private int _left;
    private int _top;
    private int _width;
    private int _height;

    /// <summary>Reads the tiles from (left, top) to (right, bottom), both included.</summary>
    public void Read(ChunkWorld2D world, int left, int top, int right, int bottom)
    {
        (_left, _top, _width, _height) = (left, top, right - left + 1, bottom - top + 1);
        if (_tiles.Length < _width * _height)
        {
            _tiles = new byte[_width * _height];
        }

        if (_land.Length < (_width + 1) * (_height + 1))
        {
            _land = new int[(_width + 1) * (_height + 1)];
        }

        Array.Clear(_land, 0, _width + 1);
        for (int y = 0; y < _height; y++)
        {
            int row = 0;
            _land[(y + 1) * (_width + 1)] = 0;
            for (int x = 0; x < _width; x++)
            {
                byte tile = atlas.TileAt(world, _left + x, _top + y);
                _tiles[(y * _width) + x] = tile;
                row += ChunkSkySurvey.BiomeOf(tile) == BiomeKind.SkyAbyss ? 0 : 1;
                _land[((y + 1) * (_width + 1)) + x + 1] = _land[(y * (_width + 1)) + x + 1] + row;
            }
        }
    }

    /// <summary>Returns what tile (x, y), inside what was read, is.</summary>
    public byte At(int x, int y) =>
        _tiles[(Math.Clamp(y - _top, 0, _height - 1) * _width) + Math.Clamp(x - _left, 0, _width - 1)];

    /// <summary>Returns whether no tile from (left, top) to (right, bottom), both included, is land.</summary>
    public bool AllSky(int left, int top, int right, int bottom)
    {
        int x0 = Math.Clamp(left - _left, 0, _width - 1);
        int y0 = Math.Clamp(top - _top, 0, _height - 1);
        int x1 = Math.Clamp(right - _left, 0, _width - 1) + 1;
        int y1 = Math.Clamp(bottom - _top, 0, _height - 1) + 1;
        int stride = _width + 1;
        return _land[(y1 * stride) + x1] - _land[(y0 * stride) + x1] - _land[(y1 * stride) + x0] + _land[(y0 * stride) + x0] == 0;
    }
}
