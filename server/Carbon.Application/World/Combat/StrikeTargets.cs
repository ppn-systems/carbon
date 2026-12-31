// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Combat.Hitboxes;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat;

/// <summary>
/// Who is reached by a blow: the monsters in the arc of a swing or a skill, and the opponents of a duel. What it finds
/// stays in buffers of its own until it is asked again, so nothing is allocated. Called only under the world lock.
/// </summary>
internal sealed class StrikeTargets(WorldSimulation simulation, IWorldPhysics2D physics, WorldTables tables)
{
    /// <summary>Minimum melee reach; a melee weapon may reach further, up to 96px.</summary>
    private const float MinimumReachPx = 56f;

    /// <summary>Half the arc a swing covers, in radians.</summary>
    public const float SwingHalfAngle = 1.05f;

    private readonly WorldSimulation _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
    private readonly IWorldPhysics2D _physics = physics ?? throw new ArgumentNullException(nameof(physics));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly Entity[] _found = new Entity[32];
    private readonly Entity[] _inArc = new Entity[32];

    /// <summary>Gets the monsters the last query left.</summary>
    public ReadOnlySpan<Entity> Found => _found;

    /// <summary>
    /// Gets how many the swing of the item in hand reaches: monsters, left in <see cref="Found"/>, or in a duel the
    /// opponents. <paramref name="reach"/> is how far it goes.
    /// </summary>
    public int FindForSwing(PlayerState state, in ItemSlot held, Vector2 origin, Vector2 aimDir, out float reach)
    {
        reach = MinimumReachPx;
        if (!held.IsEmpty && _tables.ItemRules.Items.TryGet(held.ItemId, out ItemArchetype? weapon) && (weapon.Capabilities & ToolCapabilities.MeleeWeapon) != 0)
        {
            reach = Math.Clamp(weapon.AttackRange, MinimumReachPx, 96f);
        }

        if (state.Bout is not null)
        {
            return this.CountOpponents(state, origin, aimDir, reach, SwingHalfAngle);
        }

        int count = this.FindMonsters(state, origin, aimDir, reach, SwingHalfAngle);
        if (count == 0 && state.PendingAttackTargetId != 0UL &&
            _simulation.TryGetEntityByNetworkId(state.PendingAttackTargetId, out Entity clicked) &&
            _simulation.Entities.HasTransform(clicked) &&
            _simulation.Entities.HasCollider(clicked) &&
            (_simulation.Entities.GetCollider(clicked).Layer & WorldLayers.Monster) != 0U &&
            Vector2.DistanceSquared(origin, _simulation.Entities.GetTransform(clicked).Position) <= (reach * reach))
        {
            _found[0] = clicked;
            count = 1;
        }

        // What cannot be struck is left out before the swing decides what it strikes and what it costs.
        int reachable = 0;
        for (int i = 0; i < count; i++)
        {
            if (this.CanReach(origin, _found[i]))
            {
                _found[reachable++] = _found[i];
            }
        }

        return reachable;
    }

    // Nothing solid stands between.
    private bool CanReach(Vector2 from, Entity target) =>
        _simulation.Entities.HasTransform(target) && LineOfSight.IsClear(_physics, from, _simulation.Entities.GetTransform(target).Position);

    /// <summary>Gets how many monsters stand in the arc; they are left in <see cref="Found"/>.</summary>
    public int FindMonsters(PlayerState state, Vector2 origin, Vector2 aimDir, float radius, float halfAngle)
    {
        HitArc arc = new(origin, Forward: aimDir, Radius: radius, HalfAngleRadians: halfAngle);
        HitboxQuery.QueryArc(_simulation, in arc, _found, out int count, WorldLayers.Monster, state.Entity);
        return count;
    }

    /// <summary>Gets how many players of the other side a fighter's blow reaches.</summary>
    public int CountOpponents(PlayerState state, Vector2 origin, Vector2 aimDir, float radius, float halfAngle)
    {
        BoutFighter bout = state.Bout!;
        ReadOnlySpan<Entity> inArc = this.PlayersInArc(state, origin, aimDir, radius, halfAngle);
        int reached = 0;
        for (int i = 0; i < bout.OpponentCount; i++)
        {
            reached += this.IsReached(state, bout.OpponentAt(i), origin, radius, inArc) ? 1 : 0;
        }

        return reached;
    }

    /// <summary>Gets the players in the arc, to ask <see cref="IsReached"/> with.</summary>
    public ReadOnlySpan<Entity> PlayersInArc(PlayerState state, Vector2 origin, Vector2 aimDir, float radius, float halfAngle)
    {
        HitArc arc = new(origin, Forward: aimDir, Radius: radius, HalfAngleRadians: halfAngle);
        HitboxQuery.QueryArc(_simulation, in arc, _inArc, out int count, WorldLayers.Player, state.Entity);
        return _inArc.AsSpan(0, count);
    }

    /// <summary>The arc test of a blow; the explicit click counts in reach, as on monsters.</summary>
    public bool IsReached(PlayerState state, PlayerState opponent, Vector2 origin, float radius, ReadOnlySpan<Entity> inArc)
    {
        Entity target = opponent.Entity;
        if (opponent.Bout is not { IsFighting: true } || !this.CanReach(origin, target))
        {
            return false;
        }

        for (int i = 0; i < inArc.Length; i++)
        {
            if (inArc[i] == target)
            {
                return true;
            }
        }

        return state.PendingAttackTargetId != 0UL &&
            _simulation.TryGetEntityByNetworkId(state.PendingAttackTargetId, out Entity clicked) && clicked == target &&
            _simulation.Entities.HasTransform(target) &&
            Vector2.DistanceSquared(origin, _simulation.Entities.GetTransform(target).Position) <= radius * radius;
    }
}
