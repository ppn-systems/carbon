// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Topography;

namespace Carbon.Maps.Streaming;

/// <summary>The height a body stands on: raised tiles, less the corners that are cut away (<see cref="ChamferRule"/>).</summary>
internal sealed class CliffSurface
{
    private readonly ChunkWorld2D _world;
    private readonly float _tileSize;

    public CliffSurface(ChunkWorld2D world)
    {
        _world = world;
        _tileSize = world.TileSize;
    }

    /// <summary>
    /// Samples the visual/walkable height level at <paramref name="position"/>, treating the cut-away grass
    /// triangles of 45° chamfered corners as belonging to the lower terrain height.
    /// </summary>
    public byte HeightLevelAt(Vector2 position)
    {
        int tx = (int)MathF.Floor(position.X / _tileSize);
        int ty = (int)MathF.Floor(position.Y / _tileSize);
        byte tileHeight = _world.PeekTileAtWorld(tx, ty).HeightLevel;
        if (!this.TryGetCutCorner(tx, ty, tileHeight, out ChamferSide side, out byte lowerHeight))
        {
            return tileHeight;
        }

        float u = position.X - (tx * _tileSize);
        float v = position.Y - (ty * _tileSize);
        bool inCutaway = side == ChamferSide.Southwest ? u < v : u + v > _tileSize;
        return inCutaway ? lowerHeight : tileHeight;
    }

    /// <summary>Gets the corner cut away from a tile and the height of the ground that shows there.</summary>
    public bool TryGetCutCorner(int tx, int ty, byte tileHeight, out ChamferSide side, out byte lowerHeight)
    {
        // Lowlands have no cliff to cut, and no neighbour is looked at.
        if (tileHeight == 0 || !ChamferRule.TryGet(
                tileHeight,
                _world.PeekTileAtWorld(tx, ty - 1).HeightLevel,
                _world.PeekTileAtWorld(tx + 1, ty).HeightLevel,
                _world.PeekTileAtWorld(tx, ty + 1).HeightLevel,
                _world.PeekTileAtWorld(tx - 1, ty).HeightLevel,
                out bool eastCorner,
                out lowerHeight))
        {
            side = ChamferSide.None;
            lowerHeight = 0;
            return false;
        }

        side = eastCorner ? ChamferSide.Southeast : ChamferSide.Southwest;
        return true;
    }
}
