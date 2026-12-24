// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Systems;
using Carbon.AI.Threat;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Combat.Attacks;
using Carbon.Combat.Stats;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Events;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Creatures;
using Carbon.Progression.Characters;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Progression.Actors;

namespace Carbon.Application.World;

/// <summary>
/// Data-driven creature integration: <see cref="CreatureSystems"/> spawns monsters from <c>resources/config</c>, runs
/// their attack timelines, and this partial binds them to network identities, routes hits through the authoritative
/// player damage pipeline, and broadcasts attack phases (ADR-013).
/// </summary>
public sealed partial class AuthoritativeWorld
{
    private static CreatureSystems RegisterCreatureSystems(
        WorldSimulation simulation,
        CreatureContent content,
        ChunkWorld2D chunkWorld,
        IGameplayEntropy entropy,
        float tileSize,
        IAttackEffects effects,
        Func<Carbon.Combat.Statuses.Config.StatusEffectCatalog> statusCatalogProvider)
    {
        if (content.Spawning.MonsterLayer != MonsterLayer || content.Spawning.TargetLayerMask != PlayerLayer)
        {
            throw new ArgumentException(
                $"spawning.json monsterLayer/targetLayerMask must be {MonsterLayer}/{PlayerLayer} to match the server collision layers.",
                nameof(content));
        }

        return CreatureSystems.Register(
            simulation,
            content.Catalog,
            content.Spawning,
            new ChunkWorldSpawnSurface(
                chunkWorld,
                content.Spawning.VillageSafeMarginTiles,
                content.Spawning.CampfireSafeMarginTiles,
                content.Spawning.Dungeon?.ExitSafeMarginTiles ?? 8),
            chunkWorld.SpawnWorldPosition,
            entropy,
            effects,
            new AiBehaviorSystem(chunkWorld.NavGrid, tileSize, MonsterLayer),
            content.Spawning.BossLairs is { } lairs && chunkWorld.Generator is not Carbon.Maps.Caverns.ICavernPocketSites
                ? new ChunkWorldLairSource(chunkWorld, lairs.LairChance)
                : null,
            landLairFactory: lairCfg => new LandBossLairSource(chunkWorld, lairCfg),
            statusCatalogProvider: statusCatalogProvider,
            cavernLairs: chunkWorld.Generator is Carbon.Maps.Caverns.ICavernPocketSites sites
                ? new CavernBossLairSource(sites, tileSize)
                : null);
    }

    private void BindSpawnedMonstersLocked()
    {
        ReadOnlySpan<MonsterSpawnedEvent> spawned = _simulation.ReadEvents<MonsterSpawnedEvent>();
        for (int i = 0; i < spawned.Length; i++)
        {
            MonsterSpawnedEvent evt = spawned[i];
            if (!_simulation.Entities.IsAlive(evt.Monster))
            {
                continue;
            }

            MonsterDefinition def = _creatureCatalog.GetDefinition(evt.MonsterIndex);
            ulong netId = ++_nextNetworkId;
            _simulation.BindNetworkIdentity(evt.Monster, netId);
            if (evt.Rank == MonsterRank.Boss && !this.IsEventBoss(evt.Monster) && !this.IsArenaWorld && _simulation.Entities.HasTransform(evt.Monster))
            {
                this.QueueBossSpawnNoticeLocked(_simulation.Entities.GetTransform(evt.Monster).Position, def.Id);
            }
            _ = _simulation.Entities.GetAttachmentStore<ThreatTable>().GetOrAdd(evt.Monster, static () => new ThreatTable());

            HealthComponent hp = _simulation.Entities.GetHealth(evt.Monster);
            AiBrainComponent brain = _simulation.Entities.GetComponent<AiBrainComponent>(evt.Monster);
            MonsterComponent monster = _simulation.Entities.GetComponent<MonsterComponent>(evt.Monster);

            // ADR-102: like a battle monster, the event boss wears no gear and pays nothing on the ordinary path.
            bool isBattleMonster = _baseDefence.IsBattleMonsterLocked(evt.Monster) || this.IsEventBoss(evt.Monster);
            DeterministicRandom gearRng = _entropy.KeyAt(_currentTick).CreateRandom(GameplayDomain.MonsterDrop, _currentTick, netId);
            MonsterEquipmentLoadout gear = MonsterEquipmentPolicy.Roll(
                def.ArchetypeId,
                evt.Level,
                evt.Rank,
                evt.IsNight,
                this.IsArenaWorld ? null : _economy?.Items,
                ref gearRng);
            if (isBattleMonster)
            {
                gear = default;
            }

            // ADR-112 D3: only an ordinary monster of the open world may think less often while nobody is near. Battle
            // monsters, the event boss, bosses, arena monsters and treasure guards stay on every tick.
            if (!isBattleMonster && !this.IsArenaWorld && evt.Rank != MonsterRank.Boss && !def.IsBoss && !this.IsTreasureGuardLocked(evt.Monster))
            {
                brain = brain with { SlowsWhenUnwatched = true };
                _simulation.Entities.SetComponent(evt.Monster, in brain);
            }

            if (gear.HasAny)
            {
                if (gear.BonusHealth > 0f)
                {
                    float newMaxHp = hp.Max + gear.BonusHealth;
                    hp = new HealthComponent(newMaxHp, newMaxHp);
                    _simulation.Entities.SetHealth(evt.Monster, hp);
                }

                if (gear.BonusDamage > 0f)
                {
                    monster = monster with { Damage = monster.Damage + gear.BonusDamage };
                    _simulation.Entities.SetComponent(evt.Monster, monster);
                }

                if (_simulation.Entities.GetAttachmentStore<StatSheet>().TryGet(evt.Monster, out StatSheet? sheet) && sheet is not null)
                {
                    if (gear.BonusHealth > 0f)
                    {
                        sheet.SetBase(StatKind.MaxHealth, hp.Max);
                    }

                    if (gear.BonusDamage > 0f)
                    {
                        sheet.SetBase(StatKind.AttackPower, monster.Damage);
                    }

                    if (gear.BonusDefense > 0f)
                    {
                        sheet.SetBase(StatKind.Defense, sheet.GetBase(StatKind.Defense) + gear.BonusDefense);
                    }
                }
            }

            float rankExpMult = MonsterRankPolicy.GetExperienceMultiplier(_creatures.Spawner.Ranks, evt.Rank);
            ulong scaledReward = _progressionService.Config.ComputeRankedKillReward(hp.Max, evt.Level, rankExpMult, evt.IsNight);
            if (evt.IsNight && _creatures.Spawner.IsBloodMoon)
            {
                float nightMult = MathF.Max(1f, _progressionService.Config.Experience.Kill.NightMultiplier);
                scaledReward = (ulong)Math.Round(scaledReward * (double)(_creatures.Spawner.BloodMoon.ExperienceMultiplier / nightMult));
            }

            _actorsByNetworkId[netId] = new NpcActorProfile(
                EntityKind.Monster,
                def.ArchetypeId,
                def.DisplayName,
                (ushort)Math.Clamp(evt.Level, 1, ushort.MaxValue),
                evt.Position,
                hp.Max,
                brain.MoveSpeed,
                def.Radius,
                monster.Damage,
                0U,
                isBattleMonster ? 0UL : scaledReward,
                brain.AttackRange,
                LootTableId: def.LootTableId,
                Rank: evt.Rank,
                HeadId: gear.HeadId,
                ChestId: gear.ChestId,
                LegsId: gear.LegsId,
                FeetId: gear.FeetId,
                WeaponId: gear.WeaponId,
                WeaponUpgrade: gear.WeaponUpgrade,
                IsBattleMonster: isBattleMonster);
        }

        _simulation.ClearEvents<MonsterSpawnedEvent>();
    }

    private void ProcessAttackUtilitiesLocked()
    {
        ReadOnlySpan<AttackUtilityEvent> events = _simulation.ReadEvents<AttackUtilityEvent>();
        for (int i = 0; i < events.Length; i++)
        {
            AttackUtilityEvent util = events[i];
            if (!_simulation.Entities.IsAlive(util.Attacker) || !_simulation.Entities.HasTransform(util.Attacker))
            {
                continue;
            }

            // AttackSystem.ExecutePhase already applied the authoritative self-heal once on Active tick 1;
            // the host processes only the companion minion summons here to prevent double healing.
            if (util.SummonCount > 0 && !_baseDefence.IsBattleMonsterLocked(util.Attacker) &&
                !this.IsTreasureGuardLocked(util.Attacker) && !this.IsEventBoss(util.Attacker) &&
                _creatureCatalog.TryGetAttackProfileDefinition(util.ProfileId, out AttackProfileDefinition? prof) &&
                prof is not null &&
                !string.IsNullOrEmpty(prof.SummonMonsterId) &&
                _creatureCatalog.TryGetIndex(prof.SummonMonsterId, out ushort summonIndex))
            {
                Vector2 center = _simulation.Entities.GetTransform(util.Attacker).Position;
                _simulation.OverlapCircle(center, 260f, _combatHitScratch, out int nearbyMobs, MonsterLayer);
                int allowed = Math.Max(0, 6 - nearbyMobs);
                int toSpawn = Math.Min(util.SummonCount, allowed);
                if (toSpawn <= 0)
                {
                    continue;
                }

                MonsterDefinition summonDef = _creatureCatalog.GetDefinition(summonIndex);
                float distance = Vector2.Distance(center, _chunkWorld.SpawnWorldPosition);
                ScaledMonsterStats summonStats = _creatures.Spawner.Scaling.Compute(distance, _creatures.Spawner.IsNight, summonDef);
                for (int s = 0; s < toSpawn; s++)
                {
                    float angle = s / (float)toSpawn * MathF.Tau;
                    Vector2 spawnPos = center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 46f);
                    if (_chunkWorld.NavGrid is { } nav &&
                        !nav.IsWalkable((int)MathF.Floor(spawnPos.X / this.TileSize), (int)MathF.Floor(spawnPos.Y / this.TileSize)))
                    {
                        spawnPos = center;
                    }

                    MonsterTraits traits = MonsterTraits.Summoned;
                    if (summonDef.RareProc is { SpawnChance: > 0f } rareProc)
                    {
                        double roll = _entropy.KeyAt(_currentTick).Sample(
                            GameplayDomain.Spawn,
                            _currentTick,
                            (ulong)util.Attacker.Id,
                            (uint)s);
                        if (roll < rareProc.SpawnChance)
                        {
                            traits |= MonsterTraits.RareProc;
                        }
                    }

                    _ = MonsterFactory.Spawn(
                        _simulation,
                        _creatureCatalog,
                        summonIndex,
                        spawnPos,
                        in summonStats,
                        MonsterLayer,
                        PlayerLayer,
                        rankOverride: MonsterRank.Normal,
                        traits: traits);
                }
            }

            if (_simulation.Entities.TryGetComponent(util.Attacker, out MonsterComponent dkMonster) &&
                MonsterRallyPolicy.TryGetRally(
                    _creatureCatalog.GetDefinition(dkMonster.MonsterIndex).ArchetypeId,
                    out MonsterRallySpec rally))
            {
                Vector2 center = _simulation.Entities.GetTransform(util.Attacker).Position;
                _simulation.OverlapCircle(center, rally.RadiusPx, _combatHitScratch, out int nearbyAllies, MonsterLayer);
                bool hasStatus = _statusEffects.Catalog.TryGetByKey(rally.StatusEffectKey, out Carbon.Combat.Statuses.Config.StatusEffectDefinition statusDef);
                for (int a = 0; a < nearbyAllies; a++)
                {
                    Entity ally = _combatHitScratch[a];
                    if (ally == util.Attacker ||
                        !_simulation.Entities.IsAlive(ally) ||
                        !_simulation.Entities.TryGetComponent(ally, out MonsterComponent allyComp))
                    {
                        continue;
                    }

                    ushort allyArchetype = _creatureCatalog.GetDefinition(allyComp.MonsterIndex).ArchetypeId;
                    if (!rally.IncludesAlly(allyArchetype))
                    {
                        continue;
                    }

                    if (rally.HealMaxHealthRatio > 0f && _simulation.Entities.HasHealth(ally))
                    {
                        ref HealthComponent allyHp = ref _simulation.Entities.GetHealth(ally);
                        if (allyHp.Current > 0f && allyHp.Current < allyHp.Max)
                        {
                            allyHp = allyHp with { Current = MathF.Min(allyHp.Max, allyHp.Current + (allyHp.Max * rally.HealMaxHealthRatio)) };
                        }
                    }

                    if (hasStatus)
                    {
                        _ = _statusEffects.Apply(ally, statusDef, util.Attacker, Carbon.Combat.Statuses.StatusSource.Monster, rally.CasterArchetypeId, level: rally.StatusLevel);
                    }
                }
            }
        }

        _simulation.ClearEvents<AttackUtilityEvent>();
    }

    private DamageKind ResolveMonsterDamageKindLocked(ulong attackerNetworkId, AttackKind kind) =>
        _actorsByNetworkId.TryGetValue(attackerNetworkId, out NpcActorProfile meta)
            ? _progressionService.ResolveMonsterDamageKind(meta.ArchetypeId, kind)
            : DamageKind.Physical;

    private void QueueAttackPhasesLocked()
    {
        ReadOnlySpan<AttackPhaseChangedEvent> phases = _simulation.ReadEvents<AttackPhaseChangedEvent>();
        for (int i = 0; i < phases.Length; i++)
        {
            AttackPhaseChangedEvent evt = phases[i];
            if (!_simulation.TryGetNetworkIdentity(evt.Attacker, out NetworkIdentity identity) ||
                !_simulation.Entities.HasTransform(evt.Attacker))
            {
                continue;
            }

            this.CollectNearbyConnectionsAroundWorldLocked(_simulation.Entities.GetTransform(evt.Attacker).Position, _aoiRecipientsScratch);
            if (_aoiRecipientsScratch.Count == 0)
            {
                continue;
            }

            int offset = _outbound.Pending.Recipients.Count;
            _outbound.Pending.Recipients.AddRange(_aoiRecipientsScratch);
            _outbound.Pending.AttackPhases.Add(new OutboundAttackPhase(
                offset,
                _aoiRecipientsScratch.Count,
                new AttackPhaseSnapshot(
                    identity.NetworkId,
                    evt.Kind,
                    evt.Phase,
                    evt.Shape,
                    evt.TargetPosition.X,
                    evt.TargetPosition.Y,
                    evt.Direction.X,
                    evt.Direction.Y,
                    evt.AreaRadius,
                    evt.HalfAngleRadians,
                    (ushort)Math.Min(evt.PhaseDurationTicks, ushort.MaxValue),
                    evt.Progress,
                    evt.VisualVfxId)));
        }

        _simulation.ClearEvents<AttackPhaseChangedEvent>();
        _simulation.ClearEvents<ProjectileLaunchedEvent>();
    }

    private bool ApplyMonsterHitLocked(Entity attacker, Entity victim, float damage)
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
            this.NotePetOwnerAttackerLocked(victimState, attacker);
        }

        AttackKind kind = _simulation.Entities.TryGetComponent(attacker, out AttackStateComponent attack) ? attack.Kind : AttackKind.Melee;
        AttackProfileDefinition? prof = attack.Phase != AttackPhase.None &&
            _creatureCatalog.TryGetAttackProfileDefinition(attack.ProfileId, out AttackProfileDefinition? resolved)
            ? resolved
            : null;
        float dealt = this.ApplyDamageToPlayerLocked(
            victimState,
            attackerNet.NetworkId,
            victim,
            victimNet.NetworkId,
            _simulation.Entities.GetTransform(victim).Position,
            damage,
            this.ResolveMonsterDamageKindLocked(attackerNet.NetworkId, kind),
            prof?.ProcEffectKey,
            prof?.ProcChance ?? 1f,
            prof?.ProcLevel ?? 1);
        this.OnRiftMonsterHit(attacker, dealt);
        return true;
    }

    private Entity LaunchMonsterProjectileLocked(in ProjectileLaunchRequest request)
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

    /// <summary>
    /// Server <see cref="IAttackEffects"/>: hits use the authoritative player damage path (mitigation, death,
    /// <c>CombatHit</c>), projectiles are replicated server projectiles. Invoked inside the locked simulation tick.
    /// </summary>
    private sealed class ServerAttackEffects(AuthoritativeWorld owner) : IAttackEffects
    {
        public bool ApplyHit(WorldSimulation world, Entity attacker, Entity victim, float damage) =>
            owner.ApplyMonsterHitLocked(attacker, victim, damage);

        public Entity LaunchProjectile(WorldSimulation world, in ProjectileLaunchRequest request) =>
            owner.LaunchMonsterProjectileLocked(in request);
    }

    /// <summary>
    /// Server-only champion affixes on a monster hit: life steal heals the monster, and an affix proc stands in for an
    /// attack that has no proc of its own.
    /// </summary>
    private void ApplyChampionAffixesOnHitLocked(Entity attacker, byte affixMask, float dealt, ref string? procEffectKey, ref float procChance, ref byte procLevel)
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
