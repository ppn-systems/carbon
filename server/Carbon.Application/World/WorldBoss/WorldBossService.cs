// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.World.Snapshots;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Stats;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Social;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Economy.WorldBoss;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.WorldBoss;

/// <summary>
/// The scheduled world boss (ADR-102). The boss lives in the Overworld only; its claims are paid wherever the player is.
/// The schedule reads the wall clock and the secret key, so it needs no storage; a restart drops the running turn. The boss
/// pays only through this class, never through the ordinary kill path, and nothing about a turn leaves the server before
/// its announcement. Call under the world lock, except <see cref="Dispatch"/> and the test seams that take it.
/// </summary>
internal sealed class WorldBossService : IEventBoss
{
    private const int BossSpotAttempts = 200;

    // Open walkable ground this far around the spot.
    private const int BossOpenTiles = 8;

    // The spot is looked for this long before the announcement, one bounded step a tick: a try samples the ground and
    // loads chunks, and all of that in one tick would stall the world.
    // A try is at most 11 steps: the draw, 6 of ground and 4 chunks.
    private const int BossSearchLeadSeconds = 120;

    private const int BossGroundRowsPerStep = 3;
    private const int BossGroundSteps = ((2 * BossOpenTiles) + BossGroundRowsPerStep) / BossGroundRowsPerStep;

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly CreatureSystems _creatures;
    private readonly MonsterCatalog _creatureCatalog;
    private readonly StatusEffectService _statusEffects;
    private readonly CharacterProgressionService _progressionService;
    private readonly StructureCatalog _structures;
    private readonly Func<GameEconomy?> _economy;
    private readonly Func<ItemRules> _itemRules;
    private readonly GameplayEntropy _entropy;
    private readonly GroundLootService _groundLoot;
    private readonly OutboundTickBuffer _outbound;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly WorldKind _worldKind;
    private readonly bool _isArenaWorld;
    private readonly bool _isWarWorld;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly uint _monsterLayer;
    private readonly uint _playerLayer;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _changes;
    private readonly IBagLocks _bags;
    private readonly IPlayerDeeds _deeds;
    private readonly IPowerRewards _power;
    private readonly Func<ISystemNoticeService?> _notices;
    private readonly ISystemNotices _playerNotices;
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _slotScratch = new(8);
    private readonly Dictionary<Guid, BossContribution> _bossFighters = new(64);
    private readonly List<(SystemNoticeKind Kind, string[] Args)> _bossNotices = new(2);
    private readonly INearbyViewers _viewers;
    private readonly List<ulong> _viewersScratch = new(64);
    private WorldBossPhase _bossPhase;
    private long _bossTurn = long.MinValue;
    private long _bossAppearUnix;
    private ulong _bossPhaseEndTick;
    private int _bossSpecies;
    private ushort _bossArchetype;

    // The maximum last applied to the boss: the shares are measured against it, also after it is gone.
    private float _bossMaxHealth;
    private Vector2 _bossSpot;
    private long _bossSearchTurn = long.MinValue;
    private int _bossSearchAttempt;
    private int _bossSearchStep;
    private (int X, int Y) _bossSearchTile;
    private bool _bossSearchDone;
    private Entity _bossEntity;
    private ulong _bossNetworkId;
    private float _bossLairHealth;
    private int _bossLevel;

    public WorldBossService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        CreatureSystems creatures,
        MonsterCatalog creatureCatalog,
        StatusEffectService statusEffects,
        CharacterProgressionService progressionService,
        StructureCatalog structures,
        Func<GameEconomy?> economy,
        Func<ItemRules> itemRules,
        GameplayEntropy entropy,
        GroundLootService groundLoot,
        OutboundTickBuffer outbound,
        TimeProvider time,
        ILogger logger,
        WorldKind worldKind,
        bool isArenaWorld,
        bool isWarWorld,
        float tileSize,
        ushort tickRate,
        uint monsterLayer,
        uint playerLayer,
        IWorldClock clock,
        ICharacterChanges changes,
        IBagLocks bags,
        IPlayerDeeds deeds,
        IPowerRewards power,
        Func<ISystemNoticeService?> notices,
        ISystemNotices playerNotices,
        INearbyViewers viewers)
    {
        _playerNotices = playerNotices;
        _viewers = viewers;
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _actorsByNetworkId = actorsByNetworkId;
        _creatures = creatures;
        _creatureCatalog = creatureCatalog;
        _statusEffects = statusEffects;
        _progressionService = progressionService;
        _structures = structures;
        _economy = economy;
        _itemRules = itemRules;
        _entropy = entropy;
        _groundLoot = groundLoot;
        _outbound = outbound;
        _time = time;
        _logger = logger;
        _worldKind = worldKind;
        _isArenaWorld = isArenaWorld;
        _isWarWorld = isWarWorld;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _monsterLayer = monsterLayer;
        _playerLayer = playerLayer;
        _clock = clock;
        _changes = changes;
        _bags = bags;
        _deeds = deeds;
        _power = power;
        _notices = notices;
    }

    /// <summary>The unpaid claims; the directory gives all its worlds the same board.</summary>
    internal BossClaimBoard BossClaims { get; set; } = new();

    /// <summary>Gets the network id of the running boss, or 0.</summary>
    internal ulong NetworkId => _bossNetworkId;

    public bool IsEventBoss(Entity monster) => _bossEntity.IsValid && monster == _bossEntity;

    /// <summary>Sends a line to every player of every world; without it only this world hears.</summary>
    internal Action<SystemNoticeKind, string[]>? Broadcast { get; set; }

    /// <summary>Counts a paid share as a kill of the boss's kind for the codex and the bounty board.</summary>
    internal Action<PlayerState, ushort>? CountedAsKind { get; set; }

    /// <summary>Test seams.</summary>
    internal WorldBossPhase WorldBossPhase => _bossPhase;

    internal bool WorldBossSearching => _bossPhase == WorldBossPhase.None && _bossSearchTurn > _bossTurn && !_bossSearchDone;

    internal Entity WorldBossEntity => _bossEntity;

    /// <summary>Gets what one character has dealt the running event boss (tests).</summary>
    internal BossContribution WorldBossShareOf(Guid characterId) => _bossFighters.GetValueOrDefault(characterId);

    internal Vector2 WorldBossSpot => _bossSpot;

    internal ushort WorldBossArchetype => _bossArchetype;

    internal int WorldBossLevel => _bossLevel;

    internal float WorldBossLairHealth => _bossLairHealth;

    /// <summary>Test seam: an effect of the player's on the boss, applied as a proc applies it.</summary>
    internal void AfflictWorldBoss(ulong connectionId, string effectKey)
    {
        lock (_gate)
        {
            if (_players.TryGetByConnection(connectionId, out PlayerState? state) &&
                _statusEffects.Catalog.TryGetByKey(effectKey, out Carbon.Combat.Statuses.Config.StatusEffectDefinition definition))
            {
                _ = _statusEffects.Attach(_bossEntity);
                _ = _statusEffects.Apply(_bossEntity, definition, state.Entity, Carbon.Combat.Statuses.StatusSource.Skill, 0);
            }
        }
    }

    /// <summary>Test seam: the boss step of one tick alone, to count its bytes.</summary>
    internal void MeasureWorldBossTick()
    {
        lock (_gate)
        {
            this.StepLocked();
        }
    }

    public void StepLocked()
    {
        if (_economy()?.WorldBoss is not { } table)
        {
            return;
        }

        if (_worldKind != WorldKind.Overworld)
        {
            // The tower, a rift and the war field hold a claim; it is paid once the player has left.
            if (_clock.CurrentTick % _tickRate == 0UL)
            {
                this.PayWorldBossClaimsLocked(table);
            }

            return;
        }

        if (_bossPhase == WorldBossPhase.Active)
        {
            this.HoldWorldBossLocked(table);
        }
        else if (this.WorldBossSearching)
        {
            this.SearchWorldBossSpotLocked(table.Settings);
        }

        if (_clock.CurrentTick % _tickRate != 0UL)
        {
            return;
        }

        this.StepWorldBossSecondLocked(table);
        this.PayWorldBossClaimsLocked(table);
        this.SendWorldBossStatusLocked(table);
    }

    private void StepWorldBossSecondLocked(WorldBossTable table)
    {
        WorldBossDocument settings = table.Settings;
        long now = _time.GetUtcNow().ToUnixTimeSeconds();
        switch (_bossPhase)
        {
            case WorldBossPhase.Announced:
                // A clock that jumped past the whole fight, or far back, drops the turn; it is never run twice.
                if (now >= _bossAppearUnix + settings.DurationSeconds || _bossAppearUnix - now > settings.PeriodSeconds)
                {
                    _bossPhase = WorldBossPhase.None;
                }
                else if (now >= _bossAppearUnix)
                {
                    this.RaiseWorldBossLocked(table);
                }

                return;
            case WorldBossPhase.Active:
                if (_clock.CurrentTick >= _bossPhaseEndTick)
                {
                    this.EndWorldBossLocked(table, WorldBossPhase.Escaped);
                }
                else
                {
                    this.CountWorldBossNearLocked(settings);
                }

                return;
            case WorldBossPhase.Defeated:
            case WorldBossPhase.Escaped:
                if (_clock.CurrentTick >= _bossPhaseEndTick)
                {
                    _bossPhase = WorldBossPhase.None;
                }

                return;
            case WorldBossPhase.None:
            default:
                break;
        }

        long turn = WorldBossRules.NextTurn(now, settings.PeriodSeconds);
        long appear = turn * settings.PeriodSeconds;
        if (turn <= _bossTurn || appear - now > settings.AnnounceSeconds + BossSearchLeadSeconds)
        {
            return;
        }

        if (turn != _bossSearchTurn)
        {
            _bossSearchTurn = turn;
            _bossSearchAttempt = 0;
            _bossSearchStep = 0;
            _bossSearchDone = false;
        }

        // A search still running here (a restart inside the window) announces as soon as it ends.
        if (_bossSearchDone && appear - now <= settings.AnnounceSeconds)
        {
            this.AnnounceWorldBossLocked(table, turn, appear, now);
        }
    }

    private void AnnounceWorldBossLocked(WorldBossTable table, long turn, long appear, long now)
    {
        bool found = _bossSearchAttempt < BossSpotAttempts;

        // Nothing stops building before the announcement, so the clearance is looked at once more.
        if (found && this.IsBuiltAroundLocked(table.Settings, _bossSearchTile.X, _bossSearchTile.Y))
        {
            this.NextWorldBossTryLocked();
            _bossSearchDone = false;
            return;
        }

        _bossTurn = turn;
        _bossSpecies = WorldBossRules.PickSpecies(_entropy.WorldBossKey, turn, table.Settings.Species.Count);
        string monster = table.Settings.Species[_bossSpecies].Monster;
        if (!_creatureCatalog.TryGetIndex(monster, out ushort index) || !found)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning("World boss turn {Turn} skipped: no valid spot for {Monster}.", turn, monster);
            }

            return;
        }

        _bossSpot = new Vector2((_bossSearchTile.X + 0.5f) * _tileSize, (_bossSearchTile.Y + 0.5f) * _tileSize);
        _bossArchetype = _creatureCatalog.GetDefinition(index).ArchetypeId;
        _bossAppearUnix = appear;
        _bossFighters.Clear();
        _bossPhase = WorldBossPhase.Announced;
        _bossNotices.Add((SystemNoticeKind.WorldBossAnnounced,
        [
            monster,
            _bossSearchTile.X.ToString(CultureInfo.InvariantCulture),
            _bossSearchTile.Y.ToString(CultureInfo.InvariantCulture),
            Math.Max(1L, (appear - now + 59L) / 60L).ToString(CultureInfo.InvariantCulture),
        ]));
    }

    // One step: the draw of a candidate, a few rows of its ground, or the props of one chunk around it. Each try is drawn from the key, the turn
    // and its number, so the spot does not depend on when the steps ran.
    private void SearchWorldBossSpotLocked(WorldBossDocument settings)
    {
        if (_bossSearchAttempt >= BossSpotAttempts)
        {
            _bossSearchDone = true;
            return;
        }

        if (_bossSearchStep == 0)
        {
            if (this.TryDrawWorldBossTileLocked(settings, out _bossSearchTile))
            {
                _bossSearchStep++;
            }
            else
            {
                this.NextWorldBossTryLocked();
            }

            return;
        }

        (int tx, int ty) = _bossSearchTile;
        if (_bossSearchStep <= BossGroundSteps)
        {
            if (this.IsOpenGroundLocked(tx, ty, -BossOpenTiles + ((_bossSearchStep - 1) * BossGroundRowsPerStep)))
            {
                _bossSearchStep++;
            }
            else
            {
                this.NextWorldBossTryLocked();
            }

            return;
        }

        int chunk = _bossSearchStep - BossGroundSteps - 1;
        int firstX = Chunk2D.ToChunkCoord(tx - BossOpenTiles);
        int firstY = Chunk2D.ToChunkCoord(ty - BossOpenTiles);
        int wide = Chunk2D.ToChunkCoord(tx + BossOpenTiles) - firstX + 1;
        int high = Chunk2D.ToChunkCoord(ty + BossOpenTiles) - firstY + 1;
        if (!this.IsFreeOfPropsLocked(tx, ty, firstX + (chunk % wide), firstY + (chunk / wide)))
        {
            this.NextWorldBossTryLocked();
        }
        else if (chunk + 1 < wide * high)
        {
            _bossSearchStep++;
        }
        else if (this.IsBuiltAroundLocked(settings, tx, ty))
        {
            this.NextWorldBossTryLocked();
        }
        else
        {
            _bossSearchDone = true;
        }
    }

    private void NextWorldBossTryLocked()
    {
        _bossSearchAttempt++;
        _bossSearchStep = 0;
    }

    // The first look at a village site spaces it against its neighbours and costs tens of milliseconds, so the sites a
    // search can ask about are built with the world, before its first tick.
    public void PrepareSites()
    {
        if (_worldKind != WorldKind.Overworld || _economy()?.WorldBoss is not { Settings: { } settings } ||
            _chunkWorld.Generator.Landmarks is not { } landmarks)
        {
            return;
        }

        Vector2 origin = _chunkWorld.SpawnWorldPosition / _tileSize;
        int reach = settings.MaxSpawnTiles + settings.LeashTiles + settings.VillageMarginTiles;
        for (int y = SiteOf(origin.Y - reach); y <= SiteOf(origin.Y + reach); y++)
        {
            for (int x = SiteOf(origin.X - reach); x <= SiteOf(origin.X + reach); x++)
            {
                _ = landmarks.GetSite(x, y);
            }
        }

        static int SiteOf(float tile) => (int)MathF.Floor(tile / PointOfInterestResolver.SiteSize);
    }

    // Walkable ground in the ring around the spawn point, out of the leash's reach of any village (ADR-102 D2).
    private bool TryDrawWorldBossTileLocked(WorldBossDocument settings, out (int X, int Y) tile)
    {
        DeterministicRandom random = _entropy.WorldBossKey.CreateRandom(
            GameplayDomain.WorldBoss, (ulong)_bossSearchTurn, 2UL + (ulong)_bossSearchAttempt);
        Vector2 origin = _chunkWorld.SpawnWorldPosition;
        float min = settings.MinSpawnTiles;
        float max = settings.MaxSpawnTiles;
        float angle = random.NextFloat() * MathF.Tau;
        float tiles = MathF.Sqrt((min * min) + (random.NextFloat() * ((max * max) - (min * min))));
        int tx = (int)MathF.Floor((origin.X / _tileSize) + (MathF.Cos(angle) * tiles));
        int ty = (int)MathF.Floor((origin.Y / _tileSize) + (MathF.Sin(angle) * tiles));
        tile = (tx, ty);
        float away = Vector2.Distance(new Vector2((tx + 0.5f) * _tileSize, (ty + 0.5f) * _tileSize), origin) / _tileSize;

        // The leash may take the boss that far from the spot, and the safe margin of a village starts there.
        return away >= min && away <= max &&
            _chunkWorld.Generator.Landmarks?.IsNearAny(tx, ty, settings.LeashTiles + settings.VillageMarginTiles) != true;
    }

    private bool IsOpenGroundLocked(int tx, int ty, int firstRow)
    {
        for (int dy = firstRow; dy < firstRow + BossGroundRowsPerStep && dy <= BossOpenTiles; dy++)
        {
            for (int dx = -BossOpenTiles; dx <= BossOpenTiles; dx++)
            {
                if ((dx * dx) + (dy * dy) > BossOpenTiles * BossOpenTiles)
                {
                    continue;
                }

                MapTile ground = _chunkWorld.PeekTileAtWorld(tx + dx, ty + dy);
                if (ground.IsSolid || ground.Biome is BiomeKind.DeepOcean or BiomeKind.ShallowWater)
                {
                    return false;
                }
            }
        }

        return true;
    }

    // The props need the chunk loaded, so that the answer does not depend on who stood where.
    private bool IsFreeOfPropsLocked(int tx, int ty, int chunkX, int chunkY)
    {
        for (int dy = -BossOpenTiles; dy <= BossOpenTiles; dy++)
        {
            for (int dx = -BossOpenTiles; dx <= BossOpenTiles; dx++)
            {
                if ((dx * dx) + (dy * dy) > BossOpenTiles * BossOpenTiles ||
                    Chunk2D.ToChunkCoord(tx + dx) != chunkX || Chunk2D.ToChunkCoord(ty + dy) != chunkY)
                {
                    continue;
                }

                _ = _chunkWorld.GetTileAtWorld(tx + dx, ty + dy);
                if (_chunkWorld.HasSolidPropAt(tx + dx, ty + dy))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool IsBuiltAroundLocked(WorldBossDocument settings, int tx, int ty)
    {
        foreach (KeyValuePair<(int X, int Y), StructureTile> placed in _chunkWorld.Buildings.PlacedStructures)
        {
            if (IsInClearance(settings, placed.Key.X - tx, placed.Key.Y - ty))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInClearance(WorldBossDocument settings, long dx, long dy) =>
        (dx * dx) + (dy * dy) < (long)settings.StructureClearanceTiles * settings.StructureClearanceTiles;

    // From the announcement until the end nothing is built around the spot, so the boss cannot be walled in (ADR-102 D7).
    public bool IsGroundHeldLocked(int tileX, int tileY, StructureKind type, StructureRotation rotation)
    {
        if (_bossPhase is not (WorldBossPhase.Announced or WorldBossPhase.Active) || _economy()?.WorldBoss is not { } table)
        {
            return false;
        }

        (int width, int height) = _structures.TryGet(type, out StructureDefinition def) ? def.GetFootprint(rotation) : (1, 1);
        int spotX = (int)MathF.Floor(_bossSpot.X / _tileSize);
        int spotY = (int)MathF.Floor(_bossSpot.Y / _tileSize);
        int nearestX = Math.Clamp(spotX, tileX, tileX + width - 1);
        int nearestY = Math.Clamp(spotY, tileY, tileY + height - 1);
        return IsInClearance(table.Settings, nearestX - spotX, nearestY - spotY);
    }

    private void RaiseWorldBossLocked(WorldBossTable table)
    {
        WorldBossDocument settings = table.Settings;
        ushort index = _creatureCatalog.GetIndex(settings.Species[_bossSpecies].Monster);
        MonsterDefinition def = _creatureCatalog.GetDefinition(index);

        Span<int> stages = stackalloc int[Math.Min(_players.Count, 512)];
        int count = 0;
        foreach (KeyValuePair<ulong, PlayerState> pair in _players)
        {
            if (count < stages.Length)
            {
                stages[count++] = _progressionService.Config.GetEquivalentStage(pair.Value.Power);
            }
        }

        _bossLevel = WorldBossRules.Level(stages[..count], settings.MinLevel, settings.MaxLevel);
        ScaledMonsterStats stats = _creatures.Spawner.Scaling.ComputeAtLevel(_bossLevel, 0, isNight: false, def);
        _bossLairHealth = stats.MaxHealth;
        stats = stats with { MaxHealth = WorldBossRules.MaxHealth(settings, _bossLairHealth, 1) };
        _bossEntity = MonsterFactory.Spawn(
            _simulation, _creatureCatalog, index, _bossSpot, in stats, _monsterLayer, _playerLayer, rankOverride: MonsterRank.Boss);

        // ADR-102 D7: it never walks home healing, and the leash is checked every tick.
        AiBrainComponent brain = _simulation.Entities.GetComponent<AiBrainComponent>(_bossEntity);
        _simulation.Entities.SetComponent(_bossEntity, brain with { LeashRadius = settings.LeashTiles * _tileSize, Marches = true });
        _statusEffects.Attach(_bossEntity).PercentHealthBase = _bossLairHealth;
        _bossMaxHealth = stats.MaxHealth;
        _bossNetworkId = 0UL;
        _bossPhase = WorldBossPhase.Active;
        _bossPhaseEndTick = _clock.CurrentTick + ((ulong)settings.DurationSeconds * _tickRate);
    }

    private void HoldWorldBossLocked(WorldBossTable table)
    {
        if (_bossNetworkId == 0UL && _simulation.TryGetNetworkIdentity(_bossEntity, out NetworkIdentity identity))
        {
            _bossNetworkId = identity.NetworkId;
        }

        if (!_simulation.Entities.IsAlive(_bossEntity) || _simulation.Entities.GetHealth(_bossEntity).IsDead)
        {
            // A kill takes the actor with it; anything else that removed the entity pays nothing.
            this.EndWorldBossLocked(table, _actorsByNetworkId.ContainsKey(_bossNetworkId) ? WorldBossPhase.Escaped : WorldBossPhase.Defeated);
            return;
        }

        WorldBossDocument settings = table.Settings;
        int joined = 0;
        foreach (KeyValuePair<Guid, BossContribution> fighter in _bossFighters)
        {
            joined += fighter.Value.Hits > 0 ? 1 : 0;
        }

        HealthComponent hp = _simulation.Entities.GetHealth(_bossEntity);
        float max = WorldBossRules.MaxHealth(settings, _bossLairHealth, joined);
        if (max > hp.Max)
        {
            // ADR-102 D3: a newcomer raises the maximum and keeps the share of health left.
            _simulation.Entities.SetHealth(_bossEntity, new HealthComponent(hp.Current / hp.Max * max, max));
            if (_simulation.Entities.GetAttachmentStore<StatSheet>().TryGet(_bossEntity, out StatSheet? sheet) && sheet is not null)
            {
                sheet.SetBase(StatKind.MaxHealth, max);
            }

            if (_actorsByNetworkId.TryGetValue(_bossNetworkId, out NpcActorProfile meta))
            {
                _actorsByNetworkId[_bossNetworkId] = meta with { MaxHealth = max };
            }

            _bossMaxHealth = max;
            _simulation.MarkDirty(_bossEntity, EntityDirtyMask.Health);
            this.QueueBossMaxHealthLocked();
        }

        float leash = settings.LeashTiles * _tileSize;
        Transform2D transform = _simulation.Entities.GetTransform(_bossEntity);
        if (Vector2.DistanceSquared(transform.Position, _bossSpot) > leash * leash)
        {
            transform.Position = _bossSpot;
            _simulation.Entities.SetTransform(_bossEntity, transform);
            if (_simulation.Entities.GetAttachmentStore<ThreatTable>().TryGet(_bossEntity, out ThreatTable? threat) && threat is not null)
            {
                threat.Clear();
            }

            AiBrainComponent brain = _simulation.Entities.GetComponent<AiBrainComponent>(_bossEntity);
            _simulation.Entities.SetComponent(_bossEntity, brain with { State = AiState.Idle, TargetEntity = default });
            _simulation.MarkDirty(_bossEntity, EntityDirtyMask.Transform);
        }
    }

    // A health update carries no maximum, and those who already see the boss get no new spawn: the equipment broadcast
    // carries one and leaves their target lock alone. It repeats the boss's look, which it would otherwise replace.
    private void QueueBossMaxHealthLocked()
    {
        if (!_actorsByNetworkId.TryGetValue(_bossNetworkId, out NpcActorProfile meta))
        {
            return;
        }

        _viewers.CollectViewers(_simulation.Entities.GetTransform(_bossEntity).Position, _viewersScratch);
        if (_viewersScratch.Count == 0)
        {
            return;
        }

        int offset = _outbound.Pending.Recipients.Count;
        _outbound.Pending.Recipients.AddRange(_viewersScratch);
        _outbound.Pending.EquipmentChanges.Add(new OutboundEquipmentChange(
            offset,
            _viewersScratch.Count,
            _bossNetworkId,
            meta.HeadId,
            meta.ChestId,
            meta.LegsId,
            meta.FeetId,
            meta.WeaponId,
            meta.WeaponUpgrade,
            Power: 0UL,
            meta.MaxHealth,
            WeaponEnchantLines: 0,
            ArmorFx: default));
    }

    private void CountWorldBossNearLocked(WorldBossDocument settings)
    {
        if (!_simulation.Entities.IsAlive(_bossEntity))
        {
            return;
        }

        Vector2 boss = _simulation.Entities.GetTransform(_bossEntity).Position;
        float reach = settings.NearTiles * _tileSize;
        foreach (KeyValuePair<ulong, PlayerState> pair in _players)
        {
            PlayerState state = pair.Value;
            if (!state.IsDead && !state.IsCreative && _simulation.Entities.HasTransform(state.Entity) &&
                Vector2.DistanceSquared(_simulation.Entities.GetTransform(state.Entity).Position, boss) <= reach * reach)
            {
                CollectionsMarshal.GetValueRefOrAddDefault(_bossFighters, state.SourceCharacter.Id, out _).NearSeconds++;
            }
        }
    }

    // True when the blow was on the event boss: it grants no experience of its own.
    public bool TryRecordBlowLocked(PlayerState attacker, ulong monsterNetworkId, float damage)
    {
        if (_bossPhase != WorldBossPhase.Active || !this.IsWorldBossLocked(monsterNetworkId))
        {
            return false;
        }

        ref BossContribution fighter = ref CollectionsMarshal.GetValueRefOrAddDefault(_bossFighters, attacker.SourceCharacter.Id, out _);
        fighter.Damage += damage;

        // A pet's bite is its owner's damage, but no blow of the owner's own (ADR-104 D3).
        fighter.Hits += attacker.Companion.IsBiting ? 0 : 1;
        return true;
    }

    // A pulse of an effect adds its damage and is no blow: it never counts toward the blows or the health scaling.
    public bool TryRecordPulseLocked(PlayerState caster, ulong monsterNetworkId, float damage)
    {
        if (_bossPhase != WorldBossPhase.Active || !this.IsWorldBossLocked(monsterNetworkId))
        {
            return false;
        }

        CollectionsMarshal.GetValueRefOrAddDefault(_bossFighters, caster.SourceCharacter.Id, out _).Damage += damage;
        return true;
    }

    public bool TryTakeKilledLocked(ulong monsterNetworkId)
    {
        if (_bossPhase != WorldBossPhase.Active || !this.IsWorldBossLocked(monsterNetworkId) || _economy()?.WorldBoss is not { } table)
        {
            return false;
        }

        _ = _actorsByNetworkId.Remove(monsterNetworkId);
        this.EndWorldBossLocked(table, WorldBossPhase.Defeated);
        return true;
    }

    private bool IsWorldBossLocked(ulong monsterNetworkId) =>
        _bossEntity.IsValid && _simulation.TryGetEntityByNetworkId(monsterNetworkId, out Entity entity) && entity == _bossEntity;

    private void EndWorldBossLocked(WorldBossTable table, WorldBossPhase outcome)
    {
        WorldBossDocument settings = table.Settings;
        float max = _bossMaxHealth;
        if (outcome == WorldBossPhase.Defeated)
        {
            long expires = _time.GetUtcNow().ToUnixTimeSeconds() + settings.OfflineClaimSeconds;

            // ADR-102 D6: no more experience than an ordinary lair boss of that level gives.
            ulong experience = _progressionService.Config.ComputeRankedKillReward(
                _bossLairHealth, _bossLevel, MonsterRankPolicy.GetExperienceMultiplier(_creatures.Spawner.Ranks, MonsterRank.Boss), isNight: false);
            foreach (KeyValuePair<Guid, BossContribution> fighter in _bossFighters)
            {
                if (WorldBossRules.Qualifies(settings, fighter.Value.Damage, max, fighter.Value.Hits, fighter.Value.NearSeconds))
                {
                    lock (this.BossClaims.Gate)
                    {
                        this.BossClaims.Claims.Add(new BossClaim(
                            fighter.Key, _bossTurn, expires, _bossSpecies, _bossArchetype, _bossLevel, experience));
                    }
                }
            }
        }
        else if (_simulation.Entities.IsAlive(_bossEntity))
        {
            _ = _actorsByNetworkId.Remove(_bossNetworkId);
            _simulation.DespawnEntity(_bossEntity);
        }

        _bossEntity = Entity.Null;
        _bossNetworkId = 0UL;
        _bossPhase = outcome;
        _bossPhaseEndTick = _clock.CurrentTick + ((ulong)settings.ResultSeconds * _tickRate);
        _bossNotices.Add((
            outcome == WorldBossPhase.Defeated ? SystemNoticeKind.WorldBossDefeated : SystemNoticeKind.WorldBossEscaped,
            [settings.Species[_bossSpecies].Monster]));
    }

    // Once per character and turn. A player who is in any world keeps the claim until one can pay; only an absent one runs
    // out of the offline window, which the Overworld watches.
    private void PayWorldBossClaimsLocked(WorldBossTable table)
    {
        if (_economy() is not { } economy)
        {
            return;
        }

        lock (this.BossClaims.Gate)
        {
            List<BossClaim> claims = this.BossClaims.Claims;
            if (claims.Count == 0)
            {
                return;
            }

            long now = _time.GetUtcNow().ToUnixTimeSeconds();
            bool pays = !_isArenaWorld && !_isWarWorld;
            for (int i = claims.Count - 1; i >= 0; i--)
            {
                BossClaim claim = claims[i];
                PlayerState? state = _players.FindByCharacter(claim.CharacterId);
                if (state is null)
                {
                    if (_worldKind == WorldKind.Overworld && now > claim.ExpiresUnixSeconds)
                    {
                        claims.RemoveAt(i);
                    }
                }
                else if (!pays || !_simulation.Entities.HasTransform(state.Entity) || _bags.IsBagLocked(state.Session.ConnectionId))
                {
                    claims[i] = claim with { ExpiresUnixSeconds = now + table.Settings.OfflineClaimSeconds };
                }
                else
                {
                    int stage = _progressionService.Config.GetEquivalentStage(state.Power);
                    double budget = economy.EstimateBandKillGoldPerHour(stage, stage) * table.Settings.RewardHuntingHours;

                    // The roll is made once, when it is paid, so the wallet is asked for the most it can pay: the budget.
                    long most = WorldBossTable.MostGold(budget);
                    if (!WalletRoom.Fits(state, most, 0L))
                    {
                        if (!claim.Told)
                        {
                            WalletRoom.Tell(_playerNotices, state, most, 0L);
                        }

                        claims[i] = claim with { ExpiresUnixSeconds = now + table.Settings.OfflineClaimSeconds, Told = true };
                    }
                    else
                    {
                        claims.RemoveAt(i);
                        this.PayWorldBossShareLocked(table, economy, state, claim, stage, budget);
                    }
                }
            }
        }
    }

    private void PayWorldBossShareLocked(
        WorldBossTable table, GameEconomy economy, PlayerState state, in BossClaim claim, int stage, double budget)
    {
        DeterministicRandom random = _entropy.KeyAt(_clock.CurrentTick)
            .CreateRandom(GameplayDomain.WorldBoss, _clock.CurrentTick, state.Session.PlayerNetworkId);
        WorldBossReward reward = table.Roll(claim.Species, stage, budget, economy.Prices, ref random);

        ulong connectionId = state.Session.ConnectionId;
        int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
        Span<ItemSlot> buffer = stackalloc ItemSlot[bagLimit];
        InventoryDraft draft = InventoryDraft.Begin(state.Inventory, buffer, bagLimit);
        Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(before);

        Vector2 feet = _simulation.Entities.GetTransform(state.Entity).Position;
        ulong lifetime = economy.Config.GroundLoot.LifetimeTicks(_tickRate);
        LootClaim owner = new(claim.CharacterId, state.Session.PlayerNetworkId, _clock.CurrentTick + lifetime, lifetime);
        this.GiveWorldBossItemLocked(ref draft, reward.MaterialId, reward.MaterialCount, feet, in owner);
        this.GiveWorldBossItemLocked(ref draft, reward.BossMaterialId, reward.BossMaterialId == 0U ? 0 : 1, feet, in owner);
        this.GiveWorldBossItemLocked(ref draft, reward.SignatureId, reward.SignatureId == 0U ? 0 : 1, feet, in owner);
        draft.CommitTo(state.Inventory);
        _slotScratch.Clear();
        InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _slotScratch);
        if (_slotScratch.Count > 0)
        {
            _outbound.StageSlotChanges(connectionId, _slotScratch);
        }

        if (reward.Gold > 0L)
        {
            _ = state.Wallet.TryCredit(CurrencyKind.Gold, reward.Gold, CurrencyReason.WorldBoss, _clock.CurrentTick);
            _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
        }

        _power.Grant(state, _progressionService.Config.ScaleKillReward(claim.Experience, claim.Level, stage));
        // It is a monster kill for quests and achievements, for those who qualified only. No season token (ADR-109).
        _deeds.RecordDeed(state, AchievementDeed.MonsterKilled, claim.Archetype);
        _deeds.RecordDeed(state, AchievementDeed.WorldBossWon);
        _deeds.RecordQuestDeed(state, PlayerDeed.Kill, claim.Archetype);
        _deeds.RecordQuestDeed(state, PlayerDeed.WorldBoss, claim.Archetype);
        this.CountedAsKind?.Invoke(state, claim.Archetype);
        _changes.MarkDirty(state, inventoryChanged: _slotScratch.Count > 0);

        if (claim.Turn == _bossTurn)
        {
            ref BossContribution fighter = ref CollectionsMarshal.GetValueRefOrAddDefault(_bossFighters, claim.CharacterId, out _);
            fighter.Gold = reward.Gold;
            fighter.Items = reward.MaterialCount + (reward.BossMaterialId == 0U ? 0 : 1) + (reward.SignatureId == 0U ? 0 : 1);
        }
    }

    // What the bag cannot hold drops at the owner's feet and stays the owner's.
    private void GiveWorldBossItemLocked(ref InventoryDraft draft, uint itemId, int quantity, Vector2 feet, in LootClaim owner)
    {
        if (itemId == 0U || quantity <= 0)
        {
            return;
        }

        float durability = _itemRules().Items.TryGet(itemId, out ItemArchetype? def) ? def.MaxDurability : 0f;
        ItemSlot item = new(itemId, (ushort)quantity, Durability: durability);
        int left = draft.Add(in item, _itemRules().GetMaxStackSize(itemId));
        if (left > 0)
        {
            ItemSlot rest = item with { Quantity = left };
            _groundLoot.SpawnClaimed(feet, in rest, in owner);
        }
    }

    private void SendWorldBossStatusLocked(WorldBossTable table)
    {
        if (_bossPhase == WorldBossPhase.None)
        {
            return;
        }

        uint left = 0U;
        ushort healthPermille = 0;
        float max = _bossPhase is WorldBossPhase.Defeated or WorldBossPhase.Escaped ? _bossMaxHealth : 0f;
        if (_bossPhase == WorldBossPhase.Announced)
        {
            left = (uint)Math.Max(0L, (_bossAppearUnix * 1000L) - _time.GetUtcNow().ToUnixTimeMilliseconds());
        }
        else if (_bossPhase == WorldBossPhase.Active && _simulation.Entities.IsAlive(_bossEntity))
        {
            HealthComponent hp = _simulation.Entities.GetHealth(_bossEntity);
            max = hp.Max;
            healthPermille = (ushort)Math.Clamp((int)MathF.Ceiling(hp.Current * 1000f / max), 0, 1000);
            left = _bossPhaseEndTick <= _clock.CurrentTick ? 0U : (uint)((_bossPhaseEndTick - _clock.CurrentTick) * 1000UL / _tickRate);
        }

        foreach (KeyValuePair<ulong, PlayerState> pair in _players)
        {
            _ = _bossFighters.TryGetValue(pair.Value.SourceCharacter.Id, out BossContribution own);
            _outbound.Pending.WorldBossStatuses.Add(new OutboundWorldBossStatus(
                pair.Key,
                new WorldBossStatusSnapshot(
                    _bossPhase,
                    _bossArchetype,
                    _bossSpot.X,
                    _bossSpot.Y,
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

    // After the tick, outside the lock: a line to every world takes their locks.
    public void Dispatch()
    {
        if (_bossNotices.Count == 0)
        {
            return;
        }

        for (int i = 0; i < _bossNotices.Count; i++)
        {
            (SystemNoticeKind kind, string[] args) = _bossNotices[i];
            if (this.Broadcast is { } everyone)
            {
                everyone(kind, args);
                continue;
            }

            List<ulong> here = [];
            lock (_gate)
            {
                foreach (KeyValuePair<ulong, PlayerState> pair in _players)
                {
                    here.Add(pair.Key);
                }
            }

            for (int c = 0; c < here.Count; c++)
            {
                _notices()?.Notify(here[c], kind, args);
            }
        }

        _bossNotices.Clear();
    }
}
