// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Views;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.Atmospherics.Dread;

/// <summary>
/// The ground a sign may stand on: nothing of the world lies there, nobody is on or beside it, and the hero does not aim
/// at it, and no monster's warning lies there, so that a false sign never covers a creature, its warning or a target. Allocation-free.
/// </summary>
internal sealed class DreadGround : IDreadGround
{
    // How near, in tiles, anybody may stand: a figure is taller than its tile.
    private const float Beside = 2.5f;

    private ChunkWorld2D? _world;
    private IReadOnlyList<RemoteEntityView> _others = [];
    private Vector2 _aim;

    /// <summary>Takes the world of the frame, who is in sight and where the hero aims.</summary>
    public void Take(ChunkWorld2D world, IReadOnlyList<RemoteEntityView> others, Vector2 aim)
    {
        _world = world;
        _others = others;
        _aim = aim;
    }

    /// <inheritdoc/>
    public bool IsClear(int tileX, int tileY) =>
        _world is { } world && this.IsUnattended(world, tileX, tileY) && OpenFloor.Is(world, tileX, tileY);

    /// <inheritdoc/>
    public bool IsStillWater(int tileX, int tileY) =>
        _world is { } world && this.IsUnattended(world, tileX, tileY) && OpenFloor.IsOpenWater(world, tileX, tileY);

    /// <inheritdoc/>
    public bool IsCrystal(int tileX, int tileY) =>
        _world is { } world && this.IsUnattended(world, tileX, tileY) && OpenFloor.HoldsCrystal(world, tileX, tileY);

    /// <inheritdoc/>
    public bool IsRock(int tileX, int tileY) => _world is { } world && OpenFloor.IsRock(world, tileX, tileY);

    /// <inheritdoc/>
    public bool IsWarned(Vector2 place)
    {
        float margin = _world?.TileSize ?? 0f;
        for (int i = 0; i < _others.Count; i++)
        {
            RemoteEntityView other = _others[i];
            if (Covers(in other, place, margin))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets whether the warning of an attack under way reaches a place: from the attacker to where it aims, as wide as
    /// its area; all round the attacker for a fan of shots.
    /// </summary>
    public static bool Covers(in RemoteEntityView other, Vector2 place, float margin)
    {
        AttackPhaseView attack = other.Attack;
        if (!attack.IsActive)
        {
            return false;
        }

        Vector2 along = attack.Target - other.Position;
        float reach = attack.AreaRadius + margin;
        if (attack.IsVolley)
        {
            reach += along.Length();
            return Vector2.DistanceSquared(other.Position, place) <= reach * reach;
        }

        float length = along.LengthSquared();
        float share = length > 0f ? Math.Clamp(Vector2.Dot(place - other.Position, along) / length, 0f, 1f) : 0f;
        return Vector2.DistanceSquared(other.Position + (along * share), place) <= reach * reach;
    }

    private bool IsUnattended(ChunkWorld2D world, int tileX, int tileY)
    {
        float tileSize = world.TileSize;
        Vector2 middle = new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
        float near = Beside * tileSize;
        if (Vector2.DistanceSquared(_aim, middle) <= tileSize * tileSize || this.IsWarned(middle))
        {
            return false;
        }

        for (int i = 0; i < _others.Count; i++)
        {
            if (Vector2.DistanceSquared(_others[i].Position, middle) <= near * near)
            {
                return false;
            }
        }

        return true;
    }
}
