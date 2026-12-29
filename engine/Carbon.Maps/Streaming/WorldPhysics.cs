// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Hydrology;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;

namespace Carbon.Maps.Streaming;

/// <summary>A streamed world as bodies and rays meet it. Loads no chunk and allocates nothing.</summary>
public sealed class WorldPhysics : IWorldPhysics2D
{
    private readonly WorldCollision _collision;
    private readonly WorldRaycast _ray;
    private readonly TerrainSpeed _speed;
    private readonly WorldWater _water;
    private readonly RayTerrain _terrain;

    internal WorldPhysics(WorldCollision collision, WorldRaycast ray, TerrainSpeed speed, WorldWater water, RayTerrain terrain)
    {
        _collision = collision;
        _ray = ray;
        _speed = speed;
        _water = water;
        _terrain = terrain;
    }

    /// <inheritdoc/>
    public float GetMoveSpeedMultiplier(Vector2 worldPosition, uint terrainMask) => _speed.Multiplier(worldPosition, terrainMask);

    /// <inheritdoc/>
    public float GetMoveSpeedMultiplier(Vector2 worldPosition) => _speed.Multiplier(worldPosition);

    /// <inheritdoc/>
    public bool FloatsHull(Vector2 worldPosition) => _water.GetWaterTierAt(worldPosition) >= WaterDepthTier.Shallow;

    /// <inheritdoc/>
    public bool ResolveCircleCollision(ref Vector2 position, float radius, uint terrainMask, out Vector2 pushNormal) =>
        _collision.Resolve(ref position, radius, terrainMask, out pushNormal);

    /// <inheritdoc/>
    public bool RaycastSight(in Ray2D ray, out RaycastHit2D hit) =>
        _ray.Cast(in ray, new SightBarrier(_terrain, in ray), out hit);

    /// <inheritdoc/>
    public bool RaycastWay(in Ray2D ray, uint terrainMask, out RaycastHit2D hit) =>
        _ray.Cast(in ray, new WayBarrier(_terrain, terrainMask), out hit);

    /// <inheritdoc/>
    public bool IsWayOpen(in Ray2D middle, Vector2 shoulder, uint terrainMask) =>
        _ray.IsWayOpen(in middle, shoulder, new WayBarrier(_terrain, terrainMask));
}
