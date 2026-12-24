// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Systems;
using Carbon.AI.Threat;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.StatusEffects;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Combat.Attacks;
using Carbon.Combat.Stats;
using Carbon.Contracts.Entities;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Events;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Maps.Navigation;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.Networking;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Monsters;

/// <summary>
/// Data-driven creatures (ADR-013): <see cref="CreatureSystems"/> spawns monsters from <c>resources/config</c> and runs
/// their attack timelines; this class binds them to network identities and sends their attack phases.
/// </summary>
internal sealed class MonsterSpawnService
{
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly CreatureSystems _creatures;
    private readonly MonsterCatalog _creatureCatalog;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly StatusEffectService _statusEffects;
    private readonly CharacterProgressionService _progression;
    private readonly GameplayEntropy _entropy;
    private readonly OutboundTickBuffer _outbound;
    private readonly AreaOfInterest _area;
    private readonly Func<GameEconomy?> _economy;
    private readonly Func<ulong> _nextNetworkId;
    private readonly IWorldClock _clock;
    private readonly IEventBoss _eventBoss;
    private readonly ISpawnedMonsterRules _rules;
    private readonly bool _isArenaWorld;
    private readonly float _tileSize;
    private readonly uint _monsterLayer;
    private readonly uint _playerLayer;
    private readonly Entity[] _nearbyScratch = new Entity[32];
    private readonly List<ulong> _recipientsScratch = new(64);

    /// <summary>Initializes a new instance of the <see cref="MonsterSpawnService"/> class.</summary>
    public MonsterSpawnService(
        WorldSimulation simulation,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        CreatureSystems creatures,
        MonsterCatalog creatureCatalog,
        ChunkWorld2D chunkWorld,
        StatusEffectService statusEffects,
        CharacterProgressionService progression,
        GameplayEntropy entropy,
        OutboundTickBuffer outbound,
        AreaOfInterest area,
        Func<GameEconomy?> economy,
        Func<ulong> nextNetworkId,
        IWorldClock clock,
        IEventBoss eventBoss,
        ISpawnedMonsterRules rules,
        bool isArenaWorld,
        float tileSize,
        uint monsterLayer,
        uint playerLayer)
    {
        _simulation = simulation;
        _actorsByNetworkId = actorsByNetworkId;
        _creatures = creatures;
        _creatureCatalog = creatureCatalog;
        _chunkWorld = chunkWorld;
        _statusEffects = statusEffects;
        _progression = progression;
        _entropy = entropy;
        _outbound = outbound;
        _area = area;
        _economy = economy;
        _nextNetworkId = nextNetworkId;
        _clock = clock;
        _eventBoss = eventBoss;
        _rules = rules;
        _isArenaWorld = isArenaWorld;
        _tileSize = tileSize;
        _monsterLayer = monsterLayer;
        _playerLayer = playerLayer;
    }

    /// <summary>Registers the creature systems that spawn monsters and run their attacks.</summary>
    public static CreatureSystems Register(
        WorldSimulation simulation,
        CreatureContent content,
        ChunkWorld2D chunkWorld,
        IGameplayEntropy entropy,
        float tileSize,
        uint monsterLayer,
        uint playerLayer,
        IAttackEffects effects,
        Func<Carbon.Combat.Statuses.Config.StatusEffectCatalog> statusCatalogProvider)
    {
        if (content.Spawning.MonsterLayer != monsterLayer || content.Spawning.TargetLayerMask != playerLayer)
        {
            throw new ArgumentException(
                $"spawning.json monsterLayer/targetLayerMask must be {monsterLayer}/{playerLayer} to match the server collision layers.",
                nameof(content));
        }

        return CreatureSystems.Register(
            simulation,
            content.Catalog,
            content.Spawning,
            new ChunkWorldSpawnSurface(
                chunkWorld,
                content.Spawning.VillageSafeMarginTiles,
                content.Spawning.Dungeon?.ExitSafeMarginTiles ?? 8),
            chunkWorld.SpawnWorldPosition,
            entropy,
            effects,
            new AiBehaviorSystem(chunkWorld.NavGrid, tileSize, monsterLayer),
            content.Spawning.BossLairs is { } lairs && chunkWorld.Generator is not Carbon.Maps.Caverns.ICavernPocketSites
                ? new ChunkWorldLairSource(chunkWorld, lairs.LairChance)
                : null,
            landLairFactory: lairCfg => new LandBossLairSource(chunkWorld, lairCfg),
            statusCatalogProvider: statusCatalogProvider,
            cavernLairs: chunkWorld.Generator is Carbon.Maps.Caverns.ICavernPocketSites sites
                ? new CavernBossLairSource(sites, tileSize)
                : null);
    }

    /// <summary>Gives the monsters spawned this tick their network identity, gear and reward.</summary>
    public void BindSpawned()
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
            ulong netId = _nextNetworkId();
            _simulation.BindNetworkIdentity(evt.Monster, netId);
            if (evt.Rank == MonsterRank.Boss && !_eventBoss.IsEventBoss(evt.Monster) && !_isArenaWorld && _simulation.Entities.HasTransform(evt.Monster))
            {
                _rules.AnnounceBossSpawn(_simulation.Entities.GetTransform(evt.Monster).Position, def.Id);
            }
            _ = _simulation.Entities.GetAttachmentStore<ThreatTable>().GetOrAdd(evt.Monster, static () => new ThreatTable());

            HealthComponent hp = _simulation.Entities.GetHealth(evt.Monster);
            AiBrainComponent brain = _simulation.Entities.GetComponent<AiBrainComponent>(evt.Monster);
            MonsterComponent monster = _simulation.Entities.GetComponent<MonsterComponent>(evt.Monster);

            // ADR-102: like a battle monster, the event boss wears no gear and pays nothing on the ordinary path.
            bool isBattleMonster = _rules.IsBattleMonster(evt.Monster) || _eventBoss.IsEventBoss(evt.Monster);
            DeterministicRandom gearRng = _entropy.KeyAt(_clock.CurrentTick).CreateRandom(GameplayDomain.MonsterDrop, _clock.CurrentTick, netId);
            MonsterEquipmentLoadout gear = MonsterEquipmentPolicy.Roll(
                def.ArchetypeId,
                evt.Level,
                evt.Rank,
                evt.IsNight,
                _isArenaWorld ? null : _economy()?.Items,
                ref gearRng);
            if (isBattleMonster)
            {
                gear = default;
            }

            // ADR-112 D3: only an ordinary monster of the open world may think less often while nobody is near. Battle
            // monsters, the event boss, bosses, arena monsters and treasure guards stay on every tick.
            if (!isBattleMonster && !_isArenaWorld && evt.Rank != MonsterRank.Boss && !def.IsBoss && !_rules.IsTreasureGuard(evt.Monster))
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
            ulong scaledReward = _progression.Config.ComputeRankedKillReward(hp.Max, evt.Level, rankExpMult, evt.IsNight);
            if (evt.IsNight && _creatures.Spawner.IsBloodMoon)
            {
                float nightMult = MathF.Max(1f, _progression.Config.Experience.Kill.NightMultiplier);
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

    /// <summary>Runs what attacks did besides hitting: summons and rallies.</summary>
    public void ProcessAttackUtilities()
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
            if (util.SummonCount > 0 && !_rules.IsBattleMonster(util.Attacker) &&
                !_rules.IsTreasureGuard(util.Attacker) && !_eventBoss.IsEventBoss(util.Attacker) &&
                _creatureCatalog.TryGetAttackProfileDefinition(util.ProfileId, out AttackProfileDefinition? prof) &&
                prof is not null &&
                !string.IsNullOrEmpty(prof.SummonMonsterId) &&
                _creatureCatalog.TryGetIndex(prof.SummonMonsterId, out ushort summonIndex))
            {
                Vector2 center = _simulation.Entities.GetTransform(util.Attacker).Position;
                _simulation.OverlapCircle(center, 260f, _nearbyScratch, out int nearbyMobs, _monsterLayer);
                int allowed = Math.Max(0, SummonRules.MostStanding - nearbyMobs);
                int toSpawn = Math.Min(util.SummonCount, allowed);
                if (toSpawn <= 0)
                {
                    continue;
                }

                MonsterDefinition summonDef = _creatureCatalog.GetDefinition(summonIndex);
                // In an arena a summon is one more monster of the wave: its caller's level, on the arena's curves.
                ScaledMonsterStats summonStats = _isArenaWorld && _simulation.Entities.TryGetComponent(util.Attacker, out MonsterComponent caller)
                    ? ArenaGrounds.StatsAt(summonDef, _creatures.Spawner.Scaling.Config.StatCurves, caller.Level)
                    : _creatures.Spawner.Scaling.Compute(Vector2.Distance(center, _chunkWorld.SpawnWorldPosition), _creatures.Spawner.IsNight, summonDef);
                // Placed by the ground the summoned species can stand on: the base grid is the walker's, to which deep water
                // is a wall and the shore is open.
                ITileWalkabilityGrid? ground = _chunkWorld.NavGrid?.ForTerrainMask(MonsterFactory.TerrainMaskOf(summonDef));
                Entity quarry = _simulation.Entities.TryGetComponent(util.Attacker, out AiBrainComponent callerBrain) &&
                    _simulation.Entities.IsAlive(callerBrain.TargetEntity)
                        ? callerBrain.TargetEntity
                        : Entity.Null;
                for (int s = 0; s < toSpawn; s++)
                {
                    float angle = s / (float)toSpawn * MathF.Tau;
                    Vector2 spawnPos = center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 46f);
                    if (!this.CanStand(ground, spawnPos))
                    {
                        if (!this.CanStand(ground, center))
                        {
                            continue; // nowhere here to stand: better no minion than one stuck in a wall of its own
                        }

                        spawnPos = center;
                    }

                    MonsterTraits traits = MonsterTraits.Summoned;
                    if (summonDef.RareProc is { SpawnChance: > 0f } rareProc)
                    {
                        double roll = _entropy.KeyAt(_clock.CurrentTick).Sample(
                            GameplayDomain.Spawn,
                            _clock.CurrentTick,
                            (ulong)util.Attacker.Id,
                            (uint)s);
                        if (roll < rareProc.SpawnChance)
                        {
                            traits |= MonsterTraits.RareProc;
                        }
                    }

                    Entity minion = MonsterFactory.Spawn(
                        _simulation,
                        _creatureCatalog,
                        summonIndex,
                        spawnPos,
                        in summonStats,
                        _monsterLayer,
                        _playerLayer,
                        rankOverride: MonsterRank.Normal,
                        traits: traits);
                    if (_isArenaWorld)
                    {
                        // Swept with its arena, not by the spawner of the open world.
                        ArenaGrounds.WidenReach(_simulation, minion, _tileSize);
                    }
                    else
                    {
                        _creatures.Spawner.TrackCalled(minion);
                    }

                    this.JoinFight(minion, quarry);
                }
            }

            if (_simulation.Entities.TryGetComponent(util.Attacker, out MonsterComponent dkMonster) &&
                MonsterRallyPolicy.TryGetRally(
                    _creatureCatalog.GetDefinition(dkMonster.MonsterIndex).ArchetypeId,
                    out MonsterRallySpec rally))
            {
                Vector2 center = _simulation.Entities.GetTransform(util.Attacker).Position;
                _simulation.OverlapCircle(center, rally.RadiusPx, _nearbyScratch, out int nearbyAllies, _monsterLayer);
                bool hasStatus = _statusEffects.Catalog.TryGetByKey(rally.StatusEffectKey, out Carbon.Combat.Statuses.Config.StatusEffectDefinition statusDef);
                for (int a = 0; a < nearbyAllies; a++)
                {
                    Entity ally = _nearbyScratch[a];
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
                            _simulation.MarkDirty(ally, EntityDirtyMask.Health);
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

    private bool CanStand(ITileWalkabilityGrid? ground, Vector2 at) =>
        ground is null || ground.IsWalkable((int)MathF.Floor(at.X / _tileSize), (int)MathF.Floor(at.Y / _tileSize));

    // A minion goes for whoever its caller is fighting, however far its own aggro reaches.
    private void JoinFight(Entity minion, Entity quarry)
    {
        if (!quarry.IsValid)
        {
            return;
        }

        _simulation.Entities.GetAttachmentStore<ThreatTable>().GetOrAdd(minion, static () => new ThreatTable()).AddThreat(quarry, 1f);
        ref AiBrainComponent brain = ref _simulation.Entities.GetComponent<AiBrainComponent>(minion);
        brain = brain with { State = AiState.Chase, TargetEntity = quarry };
    }

    /// <summary>Stages this tick's attack phases for the players who can see them.</summary>
    public void QueueAttackPhases()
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

            _area.CollectViewers(_simulation.Entities.GetTransform(evt.Attacker).Position, _recipientsScratch);
            if (_recipientsScratch.Count == 0)
            {
                continue;
            }

            int offset = _outbound.Pending.Recipients.Count;
            _outbound.Pending.Recipients.AddRange(_recipientsScratch);
            _outbound.Pending.AttackPhases.Add(new OutboundAttackPhase(
                offset,
                _recipientsScratch.Count,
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
}
