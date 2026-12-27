// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Economy.WorldBoss;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.WorldBoss;

/// <summary>Tells every player of the world where the turn stands and what their share of it is. Call under the world lock.</summary>
internal sealed class WorldBossStatusSender(
    WorldBossFight fight,
    PlayerRegistry players,
    WorldSimulation simulation,
    OutboundTickBuffer outbound,
    WorldTables tables,
    TimeProvider time)
{
    public void SendLocked()
    {
        if (tables.WorldBoss is not { } table || fight.Phase == WorldBossPhase.None)
        {
            return;
        }

        uint left = 0U;
        ushort healthPermille = 0;
        float max = fight.Phase is WorldBossPhase.Defeated or WorldBossPhase.Escaped ? fight.MaxHealth : 0f;
        if (fight.Phase == WorldBossPhase.Announced)
        {
            left = (uint)Math.Max(0L, (fight.AppearUnix * 1000L) - time.GetUtcNow().ToUnixTimeMilliseconds());
        }
        else if (fight.Phase == WorldBossPhase.Active && simulation.Entities.IsAlive(fight.Entity))
        {
            HealthComponent hp = simulation.Entities.GetHealth(fight.Entity);
            max = hp.Max;
            healthPermille = (ushort)Math.Clamp((int)MathF.Ceiling(hp.Current * 1000f / max), 0, 1000);
            left = fight.PhaseLeftMs;
        }

        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            BossContribution own = fight.ShareOf(pair.Value.SourceCharacter.Id);
            outbound.Pending.WorldBossStatuses.Add(new OutboundWorldBossStatus(
                pair.Key,
                new WorldBossStatusSnapshot(
                    fight.Phase,
                    fight.Archetype,
                    fight.Spot.X,
                    fight.Spot.Y,
                    left,
                    healthPermille,
                    max > 0f ? (ushort)Math.Clamp((int)(own.Damage * 1000f / max), 0, 1000) : (ushort)0,
                    (ushort)Math.Min(own.Hits, ushort.MaxValue),
                    (ushort)Math.Min(own.NearSeconds, ushort.MaxValue),
                    max > 0f && WorldBossRules.Qualifies(table.Settings, own.Damage, max, own.Hits, own.NearSeconds),
                    own.Gold,
                    (ushort)Math.Min(own.Items, ushort.MaxValue),
                    (ushort)table.Settings.StructureClearanceTiles)));
        }
    }
}
