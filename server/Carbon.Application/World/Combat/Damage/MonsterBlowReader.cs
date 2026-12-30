// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Progression;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat.Damage;

/// <summary>Reads the <see cref="MonsterBlow"/> of a monster's attack from the monster as it is now.</summary>
internal sealed class MonsterBlowReader
{
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly IncomingDamage _incoming;
    private readonly CreatureSystems _creatures;
    private readonly MonsterCatalog _catalog;

    /// <summary>Initializes a new instance of the <see cref="MonsterBlowReader"/> class.</summary>
    public MonsterBlowReader(
        WorldSimulation simulation,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        IncomingDamage incoming,
        CreatureSystems creatures,
        MonsterCatalog catalog)
    {
        _simulation = simulation;
        _actorsByNetworkId = actorsByNetworkId;
        _incoming = incoming;
        _creatures = creatures;
        _catalog = catalog;
    }

    /// <summary>The blow of the monster's swing; only an attack under way has a profile.</summary>
    public MonsterBlow? ReadSwing(Entity attacker, ulong attackerNetworkId)
    {
        AttackKind kind = _simulation.Entities.TryGetComponent(attacker, out AttackStateComponent attack) ? attack.Kind : AttackKind.Melee;
        return this.Read(attacker, attackerNetworkId, kind, attack.Phase != AttackPhase.None ? this.Profile(attack.ProfileId) : null);
    }

    /// <summary>The blow of the monster's shot, whose profile counts in whatever phase the attack is.</summary>
    public MonsterBlow? ReadShot(Entity attacker, ulong attackerNetworkId) =>
        this.Read(
            attacker,
            attackerNetworkId,
            AttackKind.Projectile,
            _simulation.Entities.TryGetComponent(attacker, out AttackStateComponent attack) ? this.Profile(attack.ProfileId) : null);

    private AttackProfileDefinition? Profile(ushort profileId) =>
        _catalog.TryGetAttackProfileDefinition(profileId, out AttackProfileDefinition? profile) ? profile : null;

    // The blow of the monster's attack with the profile; null when it is no monster.
    private MonsterBlow? Read(Entity attacker, ulong attackerNetworkId, AttackKind kind, AttackProfileDefinition? profile)
    {
        if (!_actorsByNetworkId.TryGetValue(attackerNetworkId, out NpcActorProfile actor))
        {
            return null;
        }

        MonsterBlowProc attack = new(profile?.ProcEffectKey, profile?.ProcChance ?? 0f, profile?.ProcLevel ?? 1);
        MonsterBlowProc rare = default;
        byte affixMask = 0;
        if (_simulation.Entities.TryGetComponent(attacker, out MonsterComponent monster))
        {
            affixMask = monster.AffixMask;
            if (attack.EffectKey is null)
            {
                attack = this.AffixProc(affixMask) ?? attack;
            }

            if ((monster.Traits & MonsterTraits.RareProc) != 0 &&
                _catalog.GetDefinition(monster.MonsterIndex).RareProc is { } rareProc)
            {
                rare = new MonsterBlowProc(rareProc.EffectKey, rareProc.HitChance, rareProc.Level);
            }
        }

        // ADR-036 D8 + ADR-048: the proc level grows with the monster's level and its rank.
        return new MonsterBlow(
            actor.ArchetypeId,
            actor.Level,
            MonsterRankPolicy.GetStatusProcLevelBonus(_creatures.Spawner.Ranks, actor.Rank),
            affixMask,
            _incoming.KindOfMonsterBlow(actor.ArchetypeId, kind),
            attack,
            rare);
    }

    // A champion affix proc stands in for an attack that has no proc of its own.
    private MonsterBlowProc? AffixProc(byte affixMask)
    {
        IReadOnlyList<MonsterAffixConfig> affixes = _creatures.Spawner.Ranks.Affixes;
        for (int i = 0; i < affixes.Count; i++)
        {
            if ((affixMask & (1 << i)) != 0 && affixes[i].ProcEffectKey is { } key)
            {
                return new MonsterBlowProc(key, affixes[i].ProcChance, affixes[i].ProcLevel);
            }
        }

        return null;
    }
}
