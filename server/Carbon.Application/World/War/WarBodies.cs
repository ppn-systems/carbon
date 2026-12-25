// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat;
using Carbon.Combat.Statuses;
using Carbon.Maps.War;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.War;

/// <summary>What a war does to the bodies of its fighters: health, effects, movement and the camp they stand up in.</summary>
/// <param name="simulation">The war world's simulation.</param>
/// <param name="statusEffects">Effects of the fighters.</param>
/// <param name="protection">A fighter who stands up is safe for a moment (ADR-124).</param>
/// <param name="tileSize">Tile size of the battlefield.</param>
internal sealed class WarBodies(
    WorldSimulation simulation, StatusEffectService statusEffects, PlayerProtection protection, float tileSize)
{
    /// <summary>Lowers health to <paramref name="health"/>, or raises it to the maximum.</summary>
    public void SetHealth(PlayerState state, float health)
    {
        HealthComponent hp = simulation.Entities.GetHealth(state.Entity);
        simulation.Entities.SetHealth(state.Entity, new HealthComponent(MathF.Min(health, hp.Max), hp.Max));
        simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        state.IsStatsDirty = true;
    }

    /// <summary>Ends every effect on a fighter.</summary>
    public void ClearEffects(PlayerState state)
    {
        if (statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer buffer))
        {
            buffer.Clear();
        }
    }

    /// <summary>Ends on <paramref name="other"/> what <paramref name="caster"/> cast.</summary>
    public void StripCast(PlayerState other, PlayerState caster)
    {
        if (statusEffects.RemoveByCaster(other.Entity, caster.Entity))
        {
            other.IsStatsDirty = true;
        }
    }

    /// <summary>Stops a fighter's movement and drops what they were about to do.</summary>
    public void Stop(PlayerState state)
    {
        state.PendingDirection = default;
        state.IsPendingJump = false;
        state.HasPendingAttack = false;
        if (simulation.Entities.HasVelocity(state.Entity))
        {
            simulation.Entities.GetVelocity(state.Entity).Linear = default;
            simulation.MarkDirty(state.Entity, EntityDirtyMask.Velocity);
        }
    }

    /// <summary>Full vitals in the camp: the start of the fight and every time a downed fighter stands up.</summary>
    public void Stand(WarFighter fighter)
    {
        PlayerState state = fighter.State;
        fighter.DownUntilTick = 0UL;
        this.ClearEffects(state);
        this.SetHealth(state, float.MaxValue);
        state.CurrentMana = state.Stats.MaxMana;
        state.Stamina.Sync(state.Stats.MaxStamina, false);
        Transform2D transform = simulation.Entities.GetTransform(state.Entity);
        simulation.Entities.SetTransform(state.Entity, transform with { Position = WarfieldLayout.GetCampCentre(fighter.Match.War.Arena, fighter.Side, tileSize) });
        simulation.MarkDirty(state.Entity, EntityDirtyMask.Transform);
        this.Stop(state);
        protection.GrantLocked(state, FairFightRules.WarProtectionSeconds); // After the effects were cleared (ADR-124 D1).
    }

    /// <summary>Gets whether a fighter stands within <paramref name="reach"/> of a spot.</summary>
    public bool IsWithin(PlayerState state, Vector2 spot, float reach) =>
        Vector2.DistanceSquared(simulation.Entities.GetTransform(state.Entity).Position, spot) <= reach * reach;
}
