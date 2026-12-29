// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;

namespace Carbon.Physics.Obstacles;

/// <summary>
/// Abstraction for querying world surface movement speed modifiers, resolving circle-vs-world collisions,
/// and casting the rays of sight and of a body's way against static world geometry.
/// </summary>
public interface IWorldPhysics2D
{
    /// <summary>
    /// Gets the movement speed multiplier at the specified world position.
    /// </summary>
    /// <param name="worldPosition">World position in world units.</param>
    /// <returns>The terrain or floor movement speed multiplier (1.0 for normal terrain).</returns>
    float GetMoveSpeedMultiplier(Vector2 worldPosition);

    /// <summary>
    /// Gets the movement speed multiplier for a collider with <paramref name="terrainMask"/> (see
    /// <see cref="TerrainMask"/>): water slows walkers and swimmers but not the creatures that live in it.
    /// </summary>
    /// <param name="worldPosition">World position in world units.</param>
    /// <param name="terrainMask">The collider's collision mask.</param>
    /// <returns>The speed multiplier.</returns>
    float GetMoveSpeedMultiplier(Vector2 worldPosition, uint terrainMask) => this.GetMoveSpeedMultiplier(worldPosition);

    /// <summary>Gets whether the water at a position is deep enough to float a boat (ADR-094 D1).</summary>
    /// <param name="worldPosition">World position in world units.</param>
    /// <returns><see langword="true"/> from shallow water down; never on land, shore, bridges or piers.</returns>
    bool FloatsHull(Vector2 worldPosition) => false;

    /// <summary>
    /// Resolves a circle against the static world as seen by a collider with <paramref name="terrainMask"/>
    /// (see <see cref="TerrainMask"/>), moving <paramref name="position"/> in place for smooth sliding. A swimmer passes
    /// through deep water. Worlds without water ignore the mask.
    /// </summary>
    /// <param name="position">Entity position, moved out of obstacles in place.</param>
    /// <param name="radius">Collision radius.</param>
    /// <param name="terrainMask">The collider's collision mask.</param>
    /// <param name="pushNormal">Combined push normal, or zero.</param>
    /// <returns><c>true</c> if a collision was resolved.</returns>
    bool ResolveCircleCollision(ref Vector2 position, float radius, uint terrainMask, out Vector2 pushNormal);

    /// <summary>
    /// Gets the first thing that hides what lies along a ray (ADR-144): rock and the void, a step in height, a solid prop
    /// or a building. Water never does, nor a tile that carries a deck. Who only asks whether two points see each other
    /// asks <see cref="LineOfSight"/>.
    /// </summary>
    /// <param name="ray">The line of sight.</param>
    /// <param name="hit">Where it is first hidden.</param>
    /// <returns><see langword="true"/> if something hides; otherwise, <see langword="false"/>.</returns>
    bool RaycastSight(in Ray2D ray, out RaycastHit2D hit);

    /// <summary>
    /// Gets the first thing along a ray that would stop a body with <paramref name="terrainMask"/> (see
    /// <see cref="TerrainMask"/>) as it moves (ADR-144). The ray has no width.
    /// </summary>
    /// <param name="ray">The way.</param>
    /// <param name="terrainMask">The body's collision mask.</param>
    /// <param name="hit">Where it is first stopped.</param>
    /// <returns><see langword="true"/> if something stops it; otherwise, <see langword="false"/>.</returns>
    bool RaycastWay(in Ray2D ray, uint terrainMask, out RaycastHit2D hit);

    /// <summary>
    /// Gets whether <see cref="RaycastWay"/> finds nothing on a ray, nor on the two that run beside it: a way wide enough
    /// for a body.
    /// </summary>
    /// <param name="middle">The way of the body's middle.</param>
    /// <param name="shoulder">From the middle to one shoulder; the other is as far on the other side.</param>
    /// <param name="terrainMask">The body's collision mask.</param>
    /// <returns><see langword="true"/> if nothing stops the body; otherwise, <see langword="false"/>.</returns>
    bool IsWayOpen(in Ray2D middle, Vector2 shoulder, uint terrainMask) =>
        !this.RaycastWay(in middle, terrainMask, out _) &&
        !this.RaycastWay(new Ray2D(middle.Origin + shoulder, middle.Direction, middle.MaxDistance), terrainMask, out _) &&
        !this.RaycastWay(new Ray2D(middle.Origin - shoulder, middle.Direction, middle.MaxDistance), terrainMask, out _);
}
