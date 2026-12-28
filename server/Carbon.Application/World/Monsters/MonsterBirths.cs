// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Events;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Monsters;

/// <summary>
/// The birth of the monsters spawned this tick: a network number, how closely they are watched, their profile and what
/// they are worth. Call under the world lock.
/// </summary>
internal sealed class MonsterBirths(
    WorldSimulation simulation,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    MonsterCatalog catalog,
    NetworkIds ids,
    SpawnedMonsterRules rules,
    MonsterGear gear,
    MonsterWorth worth)
{
    /// <summary>Gives the monsters spawned this tick their network identity, gear and reward.</summary>
    public void BindSpawned()
    {
        ReadOnlySpan<MonsterSpawnedEvent> spawned = simulation.Events.Read<MonsterSpawnedEvent>();
        for (int i = 0; i < spawned.Length; i++)
        {
            MonsterSpawnedEvent evt = spawned[i];
            if (simulation.Entities.IsAlive(evt.Monster))
            {
                this.Bind(in evt);
            }
        }

        simulation.Events.Clear<MonsterSpawnedEvent>();
    }

    private void Bind(in MonsterSpawnedEvent born)
    {
        MonsterDefinition def = catalog.GetDefinition(born.MonsterIndex);
        ulong netId = ids.Next();
        simulation.BindNetworkIdentity(born.Monster, netId);
        rules.AnnounceBoss(born.Monster, born.Rank, def.Id);
        _ = simulation.Entities.GetAttachmentStore<ThreatTable>().GetOrAdd(born.Monster, static () => new ThreatTable());

        HealthComponent hp = simulation.Entities.GetHealth(born.Monster);
        AiBrainComponent brain = simulation.Entities.GetComponent<AiBrainComponent>(born.Monster);
        MonsterComponent monster = simulation.Entities.GetComponent<MonsterComponent>(born.Monster);
        bool isBattleMonster = rules.IsBattleMonster(born.Monster);

        // ADR-112 D3: only an ordinary monster of the open world may think less often while nobody is near.
        if (rules.IsOrdinary(born.Monster, born.Rank, def))
        {
            brain = brain with { SlowsWhenUnwatched = true };
            simulation.Entities.SetComponent(born.Monster, in brain);
        }

        MonsterEquipmentLoadout worn = gear.Equip(in born, def, netId, catalog.Toughness, isBattleMonster, ref hp, ref monster);
        // A tougher monster is not worth more: the kill pays by the health it would have without the world's toughness.
        ulong reward = worth.RewardOf(born.PlainHealth + worn.BonusHealth, in born);
        actorsByNetworkId[netId] = new NpcActorProfile(
            EntityKind.Monster,
            def.ArchetypeId,
            def.DisplayName,
            (ushort)Math.Clamp(born.Level, 1, ushort.MaxValue),
            born.Position,
            hp.Max,
            brain.MoveSpeed,
            def.Radius,
            monster.Damage,
            isBattleMonster ? 0UL : reward,
            LootTableId: def.LootTableId,
            Rank: born.Rank,
            HeadId: worn.HeadId,
            ChestId: worn.ChestId,
            LegsId: worn.LegsId,
            FeetId: worn.FeetId,
            WeaponId: worn.WeaponId,
            WeaponUpgrade: worn.WeaponUpgrade,
            IsBattleMonster: isBattleMonster);
    }
}
