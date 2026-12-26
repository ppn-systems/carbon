// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Hydrology;

namespace Carbon.Maps.Streaming;

/// <summary>The water of a world: how deep it is, how one moves in it and by which rules. Loads nothing, allocates nothing.</summary>
public sealed class WorldWater
{
    private readonly TileGround _ground;
    private readonly BuildingGrid _buildings;
    private readonly float _tileSize;
    private WaterRules _rules = WaterRules.Default;

    internal WorldWater(TileGround ground, BuildingGrid buildings)
    {
        _ground = ground;
        _buildings = buildings;
        _tileSize = ground.TileSize;
    }

    /// <summary>
    /// Gets or sets the water movement and oxygen rules (<c>water.json</c>, ADR-032). The server and the client set
    /// them from the same synced document, so prediction moves swimmers at the server's speed.
    /// </summary>
    public WaterRules Rules
    {
        get => _rules;
        set => _rules = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Gets the water depth (<see cref="WaterDepth"/>) at a position, blended bilinearly between the four nearest tile
    /// centres so it changes smoothly inside a tile. Dry land, bridges and piers report 0. Allocation-free.
    /// </summary>
    /// <param name="worldPosition">Position in world units.</param>
    /// <returns>The depth; 0 out of the water.</returns>
    public float GetWaterDepthAt(Vector2 worldPosition)
    {
        int tx = (int)MathF.Floor(worldPosition.X / _tileSize);
        int ty = (int)MathF.Floor(worldPosition.Y / _tileSize);
        if (!WaterWading.IsWater(_ground.PeekTile(tx, ty).Biome) || _buildings.Bridges.IsBridgeAt(tx, ty))
        {
            return 0f;
        }

        float u = (worldPosition.X / _tileSize) - 0.5f;
        float v = (worldPosition.Y / _tileSize) - 0.5f;
        int x0 = (int)MathF.Floor(u);
        int y0 = (int)MathF.Floor(v);
        float fx = u - x0;
        float fy = v - y0;
        float d00 = WaterDepth.Of(_ground.PeekTile(x0, y0));
        float d10 = WaterDepth.Of(_ground.PeekTile(x0 + 1, y0));
        float d01 = WaterDepth.Of(_ground.PeekTile(x0, y0 + 1));
        float d11 = WaterDepth.Of(_ground.PeekTile(x0 + 1, y0 + 1));
        float top = d00 + ((d10 - d00) * fx);
        float bottom = d01 + ((d11 - d01) * fx);
        return MathF.Max(top + ((bottom - top) * fy), WaterDepth.MinDepth);
    }

    /// <summary>Gets the depth tier of the water tile under a position: <see cref="WaterDepthTier.Dry"/> on land, bridges and piers.</summary>
    /// <param name="worldPosition">Position in world units.</param>
    /// <returns>The tier.</returns>
    public WaterDepthTier GetWaterTierAt(Vector2 worldPosition)
    {
        int tx = (int)MathF.Floor(worldPosition.X / _tileSize);
        int ty = (int)MathF.Floor(worldPosition.Y / _tileSize);
        return this.GetWaterTierAt(tx, ty);
    }

    /// <summary>Gets the depth tier of a tile: <see cref="WaterDepthTier.Dry"/> on land, bridges and piers.</summary>
    /// <param name="tileX">Tile column.</param>
    /// <param name="tileY">Tile row.</param>
    /// <returns>The tier.</returns>
    public WaterDepthTier GetWaterTierAt(int tileX, int tileY) =>
        _buildings.Bridges.IsBridgeAt(tileX, tileY) ? WaterDepthTier.Dry : WaterDepth.TierOf(_ground.PeekTile(tileX, tileY));

    /// <summary>Gets how a player moves at a position: walking, wading, swimming or diving (ADR-032 D10).</summary>
    /// <param name="worldPosition">Position in world units.</param>
    /// <returns>The swim state.</returns>
    public SwimState GetSwimStateAt(Vector2 worldPosition) => WaterRules.SwimStateOf(this.GetWaterTierAt(worldPosition));

    /// <summary>
    /// Gets the normalized wading depth of shallow water at <paramref name="worldPosition"/> (see <see cref="WaterWading"/>).
    /// Dry land, bridges and deep (impassable) water all report 0. Allocation-free; reads at most 25 tiles.
    /// </summary>
    /// <param name="worldPosition">Position in world units.</param>
    /// <returns>Depth in [0, 1]: near 0 at the waterline, 1 at full wading depth.</returns>
    public float GetWaterDepth(Vector2 worldPosition)
    {
        int tx = (int)MathF.Floor(worldPosition.X / _tileSize);
        int ty = (int)MathF.Floor(worldPosition.Y / _tileSize);
        if (_ground.PeekTile(tx, ty).Biome != BiomeKind.ShallowWater ||
            _buildings.Bridges.IsBridgeAt(tx, ty))
        {
            return 0f;
        }

        const int Reach = 2; // tiles; covers WaterWading.ShoreRampTiles and DeepRampTiles
        float far = Reach * _tileSize;
        float toDry = far;
        float toDeep = far;
        for (int dy = -Reach; dy <= Reach; dy++)
        {
            for (int dx = -Reach; dx <= Reach; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                int nx = tx + dx;
                int ny = ty + dy;
                BiomeKind biome = _ground.PeekTile(nx, ny).Biome;
                if (biome == BiomeKind.ShallowWater)
                {
                    continue;
                }

                // Distance from the position to the neighbour tile's square.
                float minX = nx * _tileSize;
                float minY = ny * _tileSize;
                float ex = MathF.Max(MathF.Max(minX - worldPosition.X, worldPosition.X - (minX + _tileSize)), 0f);
                float ey = MathF.Max(MathF.Max(minY - worldPosition.Y, worldPosition.Y - (minY + _tileSize)), 0f);
                float dist = MathF.Sqrt((ex * ex) + (ey * ey));
                if (biome == BiomeKind.DeepOcean)
                {
                    toDeep = MathF.Min(toDeep, dist);
                }
                else
                {
                    toDry = MathF.Min(toDry, dist);
                }
            }
        }

        return WaterWading.DepthFromDistances(toDry, toDeep, _tileSize);
    }
}
