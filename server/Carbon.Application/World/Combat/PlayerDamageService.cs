// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Items.Enchanting;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Progression;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Combat;

/// <summary>What monsters do to players: their blows and projectiles, mitigation, death and reflected thorns.</summary>
internal sealed class PlayerDamageService
{
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly CharacterProgressionService _progression;
    private readonly CombatService _combat;
    private readonly DuelService _duels;
    private readonly PlayerActionService _actions;
    private readonly StatusEffectService _statusEffects;
    private readonly CreatureSystems _creatures;
    private readonly MonsterCatalog _creatureCatalog;
    private readonly ProjectileService _projectiles;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly uint _monsterLayer;
    private readonly IWorldClock _clock;
    private readonly IPlayerFates _fates;
    private readonly IMonsterBlowReactions _reactions;
    private readonly Entity[] _thornsScratch = new Entity[1];
    private readonly Entity[] _nearbyScratch = new Entity[32];

    /// <summary>Initializes a new instance of the <see cref="PlayerDamageService"/> class.</summary>
    public PlayerDamageService(
        PlayerRegistry players,
        WorldSimulation simulation,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        CharacterProgressionService progression,
        CombatService combat,
        DuelService duels,
        PlayerActionService actions,
        StatusEffectService statusEffects,
        CreatureSystems creatures,
        MonsterCatalog creatureCatalog,
        ProjectileService projectiles,
        ChunkWorld2D chunkWorld,
        uint monsterLayer,
        IWorldClock clock,
        IPlayerFates fates,
        IMonsterBlowReactions reactions)
    {
        _players = players;
        _simulation = simulation;
        _actorsByNetworkId = actorsByNetworkId;
        _progression = progression;
        _combat = combat;
        _duels = duels;
        _actions = actions;
        _statusEffects = statusEffects;
        _creatures = creatures;
        _creatureCatalog = creatureCatalog;
        _projectiles = projectiles;
        _chunkWorld = chunkWorld;
        _monsterLayer = monsterLayer;
        _clock = clock;
        _fates = fates;
        _reactions = reactions;
    }

    /// <summary>Lands a monster's attack on the player it reached.</summary>
    public bool ApplyMonsterHit(Entity attacker, Entity victim, float damage)
    {
        if (!_simulation.TryGetNetworkIdentity(attacker, out NetworkIdentity attackerNet) ||
            !_simulation.TryGetNetworkIdentity(victim, out NetworkIdentity victimNet) ||
            !_simulation.Entities.HasTransform(victim))
        {
            return false;
        }

        _ = _players.TryGetByNetworkId(victimNet.NetworkId, out PlayerState? victimState);
        if (victimState is not null)
        {
            _reactions.NoteAttacker(victimState, attacker);
        }

        AttackKind kind = _simulation.Entities.TryGetComponent(attacker, out AttackStateComponent attack) ? attack.Kind : AttackKind.Melee;
        AttackProfileDefinition? prof = attack.Phase != AttackPhase.None &&
            _creatureCatalog.TryGetAttackProfileDefinition(attack.ProfileId, out AttackProfileDefinition? resolved)
            ? resolved
            : null;
        float dealt = this.Apply(
            victimState,
            attackerNet.NetworkId,
            victim,
            victimNet.NetworkId,
            _simulation.Entities.GetTransform(victim).Position,
            damage,
            this.ResolveDamageKind(attackerNet.NetworkId, kind),
            prof?.ProcEffectKey,
            prof?.ProcChance ?? 1f,
            prof?.ProcLevel ?? 1);
        _reactions.Struck(attacker, dealt);
        return true;
    }

    /// <summary>Sends a monster's projectile on its way.</summary>
    public Entity LaunchMonsterProjectile(in ProjectileLaunchRequest request)
    {
        if (!_simulation.TryGetNetworkIdentity(request.Owner, out NetworkIdentity ownerNet))
        {
            return Entity.Null;
        }

        AttackProfileDefinition? prof = _simulation.Entities.TryGetComponent(request.Owner, out AttackStateComponent attack) &&
            _creatureCatalog.TryGetAttackProfileDefinition(attack.ProfileId, out AttackProfileDefinition? resolved)
            ? resolved
            : null;
        return _projectiles.Spawn(
            ownerNet.NetworkId,
            ownerConnectionId: 0UL,
            fromPlayer: false,
            request.Origin,
            request.Velocity,
            request.VisualArchetype,
            request.Damage,
            isCritical: false,
            request.LifetimeTicks,
            prof?.ProcEffectKey,
            prof?.ProcChance ?? 0f,
            prof?.ProcLevel ?? 1);
    }

    /// <summary>Hurts a player, or the entity that stands for one.</summary>
    /// <returns>The damage dealt after mitigation; 0 when the hit was avoided or the target cannot be damaged.</returns>
    public float Apply(
        PlayerState? victim,
        ulong attackerNetId,
        Entity targetEntity,
        ulong targetNetId,
        Vector2 defPos,
        float rawDamage,
        DamageKind kind = DamageKind.Physical,
        string? attackProcEffectKey = null,
        float attackProcChance = 1f,
        byte attackProcLevel = 1)
    {
        if (!_simulation.Entities.IsAlive(targetEntity) ||
            !_simulation.Entities.HasHealth(targetEntity) ||
            victim?.IsDead == true ||
            (victim is not null && _reactions.Spares(victim)) ||
            victim?.IsGodMode == true ||
            victim?.IsProtected(_clock.CurrentTick) == true ||
            victim?.IsCreative == true)
        {
            return 0f;
        }

        float monsterDamage = rawDamage;
        if (victim is not null)
        {
            int attackerLevel = _actorsByNetworkId.TryGetValue(attackerNetId, out NpcActorProfile attackerMeta)
                ? attackerMeta.Level
                : _progression.Config.GetEquivalentStage(victim.Power);
            monsterDamage = _progression.ResolveIncomingDamage(victim, rawDamage, kind, attackerLevel, out bool avoided);
            if (avoided)
            {
                // A dodged (or refused) hit deals nothing and does not count as a hit; clients show it as a miss.
                _combat.QueueCombatHit(defPos, attackerNetId, targetNetId, 0f, _simulation.Entities.GetHealth(targetEntity).Current, false, false);
                return 0f;
            }

            // ADR-084 D8: restore first, then the monster's hit counts in full.
            _duels.CancelLocked(victim);
            victim.LastCombatDamageTick = _clock.CurrentTick;
            victim.IsStatsDirty = true;
            _actions.WearArmor(victim, 0.5f);
            _reactions.Lands(victim);
        }

        HealthComponent hp = _simulation.Entities.GetHealth(targetEntity);
        float nextHp = MathF.Max(0f, hp.Current - monsterDamage);
        bool killed = nextHp <= 0f;

        if (killed && victim is not null)
        {
            // ADR-031: the player stays dead where they fell until they ask to respawn.
            _fates.Kill(victim, attackerNetId, defPos, DeathCause.Monster);
        }
        else if (killed)
        {
            Vector2 sanctuaryPos = _chunkWorld.SpawnWorldPosition;
            _simulation.Entities.SetHealth(targetEntity, new HealthComponent(hp.Max, hp.Max));
            _simulation.EnqueueCommand(SimulationCommand.Teleport(targetEntity, sanctuaryPos));
            if (_simulation.Entities.HasVelocity(targetEntity))
            {
                _simulation.Entities.SetVelocity(targetEntity, new Velocity2D(0f, 0f, 5f));
            }

            this.DropAggro(targetEntity, defPos);
            _statusEffects.Clear(targetEntity);
        }
        else
        {
            _simulation.Entities.SetHealth(targetEntity, new HealthComponent(nextHp, hp.Max));
            if (victim is not null && _actorsByNetworkId.TryGetValue(attackerNetId, out NpcActorProfile hitter) &&
                _simulation.TryGetEntityByNetworkId(attackerNetId, out Entity attackerEntity))
            {
                string? rareProcKey = null;
                float rareProcChance = 0f;
                byte rareProcLevel = 1;
                if (_simulation.Entities.TryGetComponent(attackerEntity, out MonsterComponent hitterMonster))
                {
                    if (hitterMonster.AffixMask != 0)
                    {
                        this.ApplyChampionAffixes(attackerEntity, hitterMonster.AffixMask, monsterDamage, ref attackProcEffectKey, ref attackProcChance, ref attackProcLevel);
                    }

                    if ((hitterMonster.Traits & MonsterTraits.RareProc) != 0 &&
                        _creatureCatalog.GetDefinition(hitterMonster.MonsterIndex).RareProc is { } rareProc)
                    {
                        rareProcKey = rareProc.EffectKey;
                        rareProcChance = rareProc.HitChance;
                        rareProcLevel = rareProc.Level;
                    }
                }

                // ADR-036 D8 + ADR-048: proc level scales with monster level, night, and elite rank.
                _ = _statusEffects.OnMonsterHit(
                    targetEntity,
                    targetNetId,
                    attackerEntity,
                    attackerNetId,
                    hitter.ArchetypeId,
                    monsterDamage,
                    hp.Max,
                    _clock.CurrentTick,
                    hitter.Level,
                    _creatures.Spawner.IsNight,
                    MonsterRankPolicy.GetStatusProcLevelBonus(_creatures.Spawner.Ranks, hitter.Rank),
                    attackProcEffectKey,
                    attackProcChance,
                    attackProcLevel,
                    StatusDurationWard.Of(victim),
                    rareProcKey,
                    rareProcChance,
                    rareProcLevel);
            }

            if (victim is not null && kind == DamageKind.Physical && monsterDamage > 0f)
            {
                this.ReflectThorns(victim, attackerNetId, defPos, monsterDamage);
            }
        }

        _simulation.MarkDirty(targetEntity, EntityDirtyMask.Health);
        _combat.QueueCombatHit(defPos, attackerNetId, targetNetId, monsterDamage, killed && victim is null ? hp.Max : nextHp, false, killed);
        return monsterDamage;
    }

    /// <summary>Gets the kind of damage a monster's attack deals.</summary>
    public DamageKind ResolveDamageKind(ulong attackerNetworkId, AttackKind kind) =>
        _actorsByNetworkId.TryGetValue(attackerNetworkId, out NpcActorProfile meta)
            ? _progression.ResolveMonsterDamageKind(meta.ArchetypeId, kind)
            : DamageKind.Physical;

    /// <summary>
    /// Takes a player who is down out of the threat tables of the monsters around <paramref name="deathPos"/>. A monster
    /// that chased them turns to the next in its table and goes home only when none is left.
    /// </summary>
    public void DropAggro(Entity victimEntity, Vector2 deathPos)
    {
        _simulation.OverlapCircle(deathPos, 480f, _nearbyScratch, out int count, _monsterLayer);
        EntityAttachmentStore<ThreatTable> threatStore = _simulation.Entities.GetAttachmentStore<ThreatTable>();

        for (int i = 0; i < count; i++)
        {
            Entity mob = _nearbyScratch[i];
            Entity next = Entity.Null;
            if (threatStore.TryGet(mob, out ThreatTable? table) && table is not null)
            {
                table.Remove(victimEntity);
                next = table.SelectHighestThreatTarget(_simulation.Entities);
            }

            if (_simulation.Entities.HasComponent<AiBrainComponent>(mob))
            {
                ref AiBrainComponent brain = ref _simulation.Entities.GetComponent<AiBrainComponent>(mob);
                if (brain.TargetEntity == victimEntity)
                {
                    brain = brain with
                    {
                        State = next.IsValid ? AiState.Chase : AiState.ReturnHome,
                        TargetEntity = next,
                        WindupRemainingTicks = 0,
                        RepathCooldownTicks = 0,
                    };
                }
            }
        }
    }

    /// <summary>
    /// Reflects the victim's barbed-veil share (ADR-052, at most a few percent) of a physical hit back to the attacking
    /// monster through the ordinary player-hit path (armor and aggro apply; weapon enchants do not). Reflection never
    /// finishes a monster: it stops at 1 HP, so a kill (and its despawn) never happens inside the monster attack pass.
    /// </summary>
    private void ReflectThorns(PlayerState victim, ulong attackerNetId, Vector2 defPos, float taken)
    {
        float share = victim.Enchants.Fraction(EnchantEffect.ThornsPercent);
        if (share <= 0f ||
            !_actorsByNetworkId.ContainsKey(attackerNetId) ||
            !_simulation.TryGetEntityByNetworkId(attackerNetId, out Entity attacker) ||
            !_simulation.Entities.IsAlive(attacker))
        {
            return;
        }

        // A small share of one hit is under a point: it adds up until whole points can be reflected.
        float owed = victim.ThornsCarry + (taken * share);
        float whole = MathF.Floor(owed);
        victim.ThornsCarry = owed - whole;
        float reflect = MathF.Min(whole, _simulation.Entities.HasHealth(attacker) ? _simulation.Entities.GetHealth(attacker).Current - 1f : 0f);
        if (reflect < 1f)
        {
            return;
        }

        Vector2 attackerPos = _simulation.Entities.HasTransform(attacker) ? _simulation.Entities.GetTransform(attacker).Position : defPos;
        Vector2 away = attackerPos - defPos;
        Vector2 dir = away.LengthSquared() > 1e-4f ? Vector2.Normalize(away) : Vector2.UnitX;
        _thornsScratch[0] = attacker;
        _ = _combat.ApplyMonsterHits(victim, defPos, dir, _thornsScratch, reflect, isCritical: false, knockbackSpeed: 0f);
    }

    /// <summary>
    /// Server-only champion affixes on a monster hit: life steal heals the monster, and an affix proc stands in for an
    /// attack that has no proc of its own.
    /// </summary>
    private void ApplyChampionAffixes(Entity attacker, byte affixMask, float dealt, ref string? procEffectKey, ref float procChance, ref byte procLevel)
    {
        IReadOnlyList<MonsterAffixConfig> affixes = _creatures.Spawner.Ranks.Affixes;
        for (int i = 0; i < affixes.Count; i++)
        {
            if ((affixMask & (1 << i)) == 0)
            {
                continue;
            }

            MonsterAffixConfig affix = affixes[i];
            if (affix.LifeStealFraction > 0f && dealt > 0f && _simulation.Entities.HasHealth(attacker))
            {
                HealthComponent hp = _simulation.Entities.GetHealth(attacker);
                if (!hp.IsDead && hp.Current < hp.Max)
                {
                    _simulation.Entities.SetHealth(attacker, new HealthComponent(MathF.Min(hp.Max, hp.Current + (dealt * affix.LifeStealFraction)), hp.Max));
                    _simulation.MarkDirty(attacker, EntityDirtyMask.Health);
                }
            }

            if (procEffectKey is null && affix.ProcEffectKey is not null)
            {
                procEffectKey = affix.ProcEffectKey;
                procChance = affix.ProcChance;
                procLevel = affix.ProcLevel;
            }
        }
    }
}
