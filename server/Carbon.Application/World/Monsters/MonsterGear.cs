// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Combat.Stats;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Events;
using Carbon.Primitives.Random;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Monsters;

/// <summary>Rolls the gear of a new monster and puts what it adds on the body. Call under the world lock.</summary>
internal sealed class MonsterGear(
    WorldSimulation simulation,
    GameplayEntropy entropy,
    IWorldClock clock,
    WorldTables tables,
    bool isArenaWorld)
{
    /// <summary>
    /// Returns what the monster wears, none for one that wears nothing, and raises <paramref name="health"/> and
    /// <paramref name="body"/> by what the gear adds.
    /// </summary>
    public MonsterEquipmentLoadout Equip(
        in MonsterSpawnedEvent born,
        MonsterDefinition definition,
        ulong networkId,
        MonsterToughness toughness,
        bool wearsNothing,
        ref HealthComponent health,
        ref MonsterComponent body)
    {
        DeterministicRandom gearRng = entropy.KeyAt(clock.CurrentTick).CreateRandom(GameplayDomain.MonsterDrop, clock.CurrentTick, networkId);
        MonsterEquipmentLoadout gear = MonsterEquipmentPolicy.Roll(
            definition.ArchetypeId,
            born.Level,
            born.Rank,
            born.IsNight,
            isArenaWorld ? null : tables.Items,
            ref gearRng);
        if (wearsNothing)
        {
            return default;
        }

        if (gear.HasAny)
        {
            this.Wear(born, in gear, toughness, ref health, ref body);
        }

        return gear;
    }

    private void Wear(
        in MonsterSpawnedEvent born,
        in MonsterEquipmentLoadout gear,
        MonsterToughness toughness,
        ref HealthComponent health,
        ref MonsterComponent body)
    {
        if (gear.BonusHealth > 0f)
        {
            float newMaxHp = health.Max + (gear.BonusHealth * toughness.Health);
            health = new HealthComponent(newMaxHp, newMaxHp);
            simulation.Entities.SetHealth(born.Monster, health);
        }

        if (gear.BonusDamage > 0f)
        {
            body = body with { Damage = body.Damage + (gear.BonusDamage * toughness.Damage) };
            simulation.Entities.SetComponent(born.Monster, body);
        }

        if (simulation.Entities.GetAttachmentStore<StatSheet>().TryGet(born.Monster, out StatSheet? sheet) && sheet is not null)
        {
            if (gear.BonusHealth > 0f)
            {
                sheet.SetBase(StatKind.MaxHealth, health.Max);
            }

            if (gear.BonusDamage > 0f)
            {
                sheet.SetBase(StatKind.AttackPower, body.Damage);
            }

            if (gear.BonusDefense > 0f)
            {
                sheet.SetBase(StatKind.Defense, sheet.GetBase(StatKind.Defense) + gear.BonusDefense);
            }
        }
    }
}
