// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Entities.Presence;
using Carbon.Items.Rift;
using Carbon.Maps.Rift;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Rift.Runs;

/// <summary>
/// What each drawn rule of a run does (ADR-106 D5): when a monster appears, on a tick, on a hit and on a kill. Call under
/// the rift world's lock.
/// </summary>
internal sealed class RiftModifierEffects(WorldSimulation simulation, RiftRuns runs, RiftFates fates, WorldTicks ticks)
{
    /// <summary>The monsters of a room that would have <paramref name="count"/>.</summary>
    public int RoomCount(RiftRun run, int count) =>
        run.Has(RiftModifier.Swarming) ? (int)MathF.Ceiling(count * RiftRules.SwarmingCount) : count;

    /// <summary>The elites beside the boss.</summary>
    public int Bodyguards(RiftRun run) => run.Has(RiftModifier.Bodyguards) ? RiftRules.Bodyguards : 0;

    /// <summary>What a monster of the run has and does beyond its own.</summary>
    public (float Health, float Damage, float Speed) MonsterScales(RiftRun run) => (
        run.Has(RiftModifier.Fortified) ? RiftRules.FortifiedHealth : 1f,
        run.Has(RiftModifier.Frenzied) ? RiftRules.FrenziedDamage : 1f,
        run.Has(RiftModifier.Swift) ? RiftRules.SwiftSpeed : 1f);

    /// <summary>A monster standing this tick; once a second a regenerating one heals.</summary>
    public void MonsterStands(RiftRun run, Entity monster, MonsterRank rank, bool second)
    {
        if (!second || !run.Has(RiftModifier.Regenerating))
        {
            return;
        }

        HealthComponent hp = simulation.Entities.GetHealth(monster);
        if (!hp.IsDead && hp.Current < hp.Max)
        {
            float share = rank == MonsterRank.Boss ? RiftRules.BossRegenShare : RiftRules.RegenShare;
            this.SetHealth(monster, MathF.Min(hp.Max, hp.Current + (hp.Max * share)), hp.Max);
        }
    }

    /// <summary>A living member's tick: the healing withers, then the blasts land, then the pool.</summary>
    public void MemberTick(RiftRun run, RiftMember member, PlayerState state, Vector2 position, bool second)
    {
        if (run.Has(RiftModifier.Withering) && member.LastHealth >= 0f)
        {
            HealthComponent healed = simulation.Entities.GetHealth(state.Entity);
            if (healed.Current > member.LastHealth)
            {
                float kept = member.LastHealth + ((healed.Current - member.LastHealth) * RiftRules.WitheredHealing);
                this.SetHealth(state.Entity, kept, healed.Max);
            }
        }

        for (int i = 0; i < run.BlastCount && !state.IsDead; i++)
        {
            float reach = RiftRules.ExplosionTiles * runs.TileSize;
            if (Vector2.DistanceSquared(position, run.Blasts[i]) <= reach * reach)
            {
                this.Hurt(state, RiftRules.ExplosionShare);
            }
        }

        if (second && !state.IsDead && run.Has(RiftModifier.ToxicFloor) && this.IsInPool(run, position))
        {
            this.Hurt(state, RiftRules.PoolShare);
        }
    }

    /// <summary>Every member took the tick's blasts.</summary>
    public void MembersDone(RiftRun run) => run.BlastCount = 0;

    /// <summary>A volatile monster's death is noted here and applied by the step, never amid the attack that killed it.</summary>
    public void MonsterKilled(Vector2 position)
    {
        if (runs.TryGetRoomAt(position, out int zone, out _) &&
            runs[zone] is { } run &&
            run.Has(RiftModifier.Volatile) &&
            run.BlastCount < run.Blasts.Length)
        {
            run.Blasts[run.BlastCount++] = position;
        }
    }

    /// <summary>A monster's attack dealt <paramref name="dealt"/>; a vampiric one takes a share back.</summary>
    public void MonsterHit(Entity attacker, float dealt)
    {
        if (dealt <= 0f ||
            !simulation.Entities.IsAlive(attacker) ||
            !simulation.Entities.HasTransform(attacker) ||
            !simulation.Entities.HasHealth(attacker) ||
            !runs.TryGetRoomAt(simulation.Entities.GetTransform(attacker).Position, out int zone, out _) ||
            runs[zone] is not { } run ||
            !run.Has(RiftModifier.Vampiric))
        {
            return;
        }

        HealthComponent hp = simulation.Entities.GetHealth(attacker);
        if (!hp.IsDead)
        {
            this.SetHealth(attacker, MathF.Min(hp.Max, hp.Current + (dealt * RiftRules.VampiricShare)), hp.Max);
        }
    }

    private bool IsInPool(RiftRun run, Vector2 position)
    {
        (int originX, int originY) = RiftArenaLayout.GetOrigin(run.Zone, run.Room);
        float reach = RiftArenaLayout.PoolRadiusTiles * runs.TileSize;
        for (int i = 0; i < RiftArenaLayout.PoolCount; i++)
        {
            (float x, float y) = RiftArenaLayout.GetPoolOffset(i);
            if (Vector2.DistanceSquared(position, new Vector2((originX + x) * runs.TileSize, (originY + y) * runs.TileSize)) <= reach * reach)
            {
                return true;
            }
        }

        return false;
    }

    private void Hurt(PlayerState victim, float share)
    {
        if (victim.IsGodMode || victim.IsCreative)
        {
            return;
        }

        // A blow like any other: without this the out-of-combat regeneration would undo a pool as it hurts.
        victim.LastCombatDamageTick = ticks.Now;
        HealthComponent hp = simulation.Entities.GetHealth(victim.Entity);
        float left = hp.Current - (hp.Max * share);
        if (left > 0f)
        {
            this.SetHealth(victim.Entity, left, hp.Max);
        }
        else if (!victim.IsDead)
        {
            // The rift's own pool: the member is laid down as a death in the rift is.
            fates.FallLocked(victim);
        }
    }

    private void SetHealth(Entity entity, float current, float max)
    {
        simulation.Entities.SetHealth(entity, new HealthComponent(current, max));
        simulation.MarkDirty(entity, EntityDirtyMask.Health);
    }
}
