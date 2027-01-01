// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Inventory;
using Carbon.Application.World.Replication.Visibility;
using Carbon.Combat.Stats;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Economy.WorldBoss;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.WorldBoss.Spawning;

/// <summary>
/// Holds the running boss to the rules of the fight: its health grows with the fighters, it stays on its leash, and who is
/// near it is counted. Call under the world lock.
/// </summary>
internal sealed class WorldBossHold(
    WorldBossFight fight,
    WorldSimulation simulation,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    AreaOfInterest viewers,
    OutboundTickBuffer outbound,
    PlayerRegistry players,
    float tileSize)
{
    private readonly List<ulong> _viewers = new(64);

    /// <summary>One tick of the fight; says how it ended, or <see langword="null"/> while it runs.</summary>
    public WorldBossPhase? HoldLocked(WorldBossDocument settings)
    {
        if (fight.NetworkId == 0UL && simulation.TryGetNetworkIdentity(fight.Entity, out NetworkIdentity identity))
        {
            fight.Identify(identity.NetworkId);
        }

        if (!simulation.Entities.IsAlive(fight.Entity) || simulation.Entities.GetHealth(fight.Entity).IsDead)
        {
            // A kill takes the actor with it; anything else that removed the entity pays nothing.
            return actorsByNetworkId.ContainsKey(fight.NetworkId) ? WorldBossPhase.Escaped : WorldBossPhase.Defeated;
        }

        HealthComponent hp = simulation.Entities.GetHealth(fight.Entity);
        float max = WorldBossRules.MaxHealth(settings, fight.LairHealth, fight.Joined, fight.IsAlone);
        if (max > hp.Max)
        {
            // ADR-102 D3: a newcomer raises the maximum and keeps the share of health left.
            simulation.Entities.SetHealth(fight.Entity, new HealthComponent(hp.Current / hp.Max * max, max));
            if (simulation.Entities.GetAttachmentStore<StatSheet>().TryGet(fight.Entity, out StatSheet? sheet) && sheet is not null)
            {
                sheet.SetBase(StatKind.MaxHealth, max);
            }

            if (actorsByNetworkId.TryGetValue(fight.NetworkId, out NpcActorProfile meta))
            {
                actorsByNetworkId[fight.NetworkId] = meta with { MaxHealth = max };
            }

            fight.Grow(max);
            simulation.MarkDirty(fight.Entity, EntityDirtyMask.Health);
            this.QueueMaxHealthLocked();
        }

        float leash = settings.LeashTiles * tileSize;
        Transform2D transform = simulation.Entities.GetTransform(fight.Entity);
        if (Vector2.DistanceSquared(transform.Position, fight.Spot) > leash * leash)
        {
            transform.Position = fight.Spot;
            simulation.Entities.SetTransform(fight.Entity, transform);
            EnemyLoss.ForgetAll(simulation.Entities, fight.Entity);
            AiBrainComponent brain = simulation.Entities.GetComponent<AiBrainComponent>(fight.Entity);
            simulation.Entities.SetComponent(fight.Entity, brain.GoingHome());
            simulation.MarkDirty(fight.Entity, EntityDirtyMask.Transform);
        }

        return null;
    }

    /// <summary>Once a second: a second more for everyone near the boss.</summary>
    public void CountNearLocked(WorldBossDocument settings)
    {
        if (!simulation.Entities.IsAlive(fight.Entity))
        {
            return;
        }

        Vector2 boss = simulation.Entities.GetTransform(fight.Entity).Position;
        float reach = settings.NearTiles * tileSize;
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            if (!state.IsDead && !state.IsCreative && simulation.Entities.HasTransform(state.Entity) &&
                Vector2.DistanceSquared(simulation.Entities.GetTransform(state.Entity).Position, boss) <= reach * reach)
            {
                fight.CountNear(state.SourceCharacter.Id);
            }
        }
    }

    // A health update carries no maximum, and those who already see the boss get no new spawn: the equipment broadcast
    // carries one and leaves their target lock alone. It repeats the boss's look, which it would otherwise replace.
    private void QueueMaxHealthLocked()
    {
        if (!actorsByNetworkId.TryGetValue(fight.NetworkId, out NpcActorProfile meta))
        {
            return;
        }

        viewers.CollectViewers(simulation.Entities.GetTransform(fight.Entity).Position, _viewers);
        if (_viewers.Count == 0)
        {
            return;
        }

        (int offset, int count) = outbound.Pending.AddRecipients(CollectionsMarshal.AsSpan(_viewers));
        outbound.Pending.EquipmentChanges.Add(new OutboundEquipmentChange(
            offset,
            count,
            new EquipmentLook(
                NetworkId: fight.NetworkId,
                HeadId: meta.HeadId,
                ChestId: meta.ChestId,
                LegsId: meta.LegsId,
                FeetId: meta.FeetId,
                WeaponId: meta.WeaponId,
                WeaponUpgrade: meta.WeaponUpgrade,
                Power: 0UL,
                MaxHealth: meta.MaxHealth,
                WeaponEnchantLines: 0,
                ArmorFx: default)));
    }
}
