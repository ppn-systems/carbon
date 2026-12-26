// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Building;
using Carbon.Maps.Navigation;
using Carbon.Physics.Obstacles;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Sliding circle-vs-world collision: asks each thing that stands in the way in turn, and each moves the circle on from
/// where the one before left it. Reads the world without generating chunks.
/// </summary>
internal sealed class WorldCollision
{
    private readonly GroundCollision _ground;
    private readonly CliffLipCollision _lips;
    private readonly TrunkCollision _trunks;
    private readonly BuildingCollision _buildings;

    /// <summary>Initializes a new instance of the <see cref="WorldCollision"/> class.</summary>
    public WorldCollision(TileGround ground, BuildingGrid buildings, TileWalkabilityGrid walkability, CliffSurface surface, ChunkStreamer chunks)
    {
        _ground = new GroundCollision(ground, buildings.Bridges, walkability, surface, new CutCornerCollision(ground.TileSize));
        _lips = new CliffLipCollision(ground, buildings.Bridges, walkability, surface);
        _trunks = new TrunkCollision(chunks, ground.TileSize);
        _buildings = new BuildingCollision(buildings, ground.TileSize);
    }

    /// <summary>
    /// Resolves a circle against the world as a collider with <paramref name="terrainMask"/> sees it (see
    /// <see cref="TerrainMask"/>): a walker wades, a swimmer also enters deep water, and a water creature is held
    /// inside the depth tiers it lives in, with dry land and other tiers as walls (ADR-032 D14).
    /// </summary>
    /// <param name="position">Entity position in world coordinates, modified in place to slide around obstacles.</param>
    /// <param name="radius">Entity collision radius.</param>
    /// <param name="terrainMask">The collider's collision mask.</param>
    /// <param name="pushNormal">Combined surface push normal if a collision occurred; otherwise Vector2.Zero.</param>
    /// <returns>True if a collision was resolved; otherwise false.</returns>
    public bool Resolve(ref Vector2 position, float radius, uint terrainMask, out Vector2 pushNormal)
    {
        pushNormal = Vector2.Zero;
        bool collided = _ground.Push(ref position, radius, terrainMask, ref pushNormal);
        collided |= _lips.Push(ref position, radius, terrainMask, TerrainMask.IsWaterBound(terrainMask), ref pushNormal);
        collided |= _trunks.Push(ref position, radius, ref pushNormal);
        if (_buildings.Push(ref position, radius, out Vector2 buildingPushNormal))
        {
            collided = true;
            pushNormal += buildingPushNormal;
        }

        if (pushNormal.LengthSquared() > 0.0001f)
        {
            pushNormal = Vector2.Normalize(pushNormal);
        }

        return collided;
    }
}
