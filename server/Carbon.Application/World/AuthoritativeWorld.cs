// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Trading;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Threading.Tasks;
using System.Threading;
using System;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Pairs;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Acts;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Caverns;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Defence;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Inventory;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Props;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Smelting;
using Carbon.Application.World.Stamina;
using Carbon.Application.World.StatusEffects;
using Carbon.Application.World.Storage;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.Water;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;
using Carbon.Creatures;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Systems;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Maps.Settlements;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Progression.Actors;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Progression.Races;
using Carbon.Progression.Skills;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using Carbon.Survival.Stamina;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World;

/// <summary>
/// Thread-safe authoritative world simulation coordinator bridging fixed-tick ECS physics,
/// AI monsters/NPCs, melee &amp; skill combat, inventory/crafting persistence, procedural chunk deltas,
/// Spatial AoI replication, and zero-allocation tick dispatches.
/// </summary>
public sealed partial class AuthoritativeWorld : IAuthoritativeWorld, IWorldCommandTarget
{
    /// <summary>Chunks streamed around each player, on each axis (the client requests the same ring).</summary>
    internal const int StreamChunkRadius = 2;

    /// <summary>
    /// Chunks around its own chunk a player may request, on each axis (audit SA-10): the stream radius plus one chunk of
    /// slack for the client's predicted position and requests in flight across a chunk boundary or a teleport.
    /// </summary>
    internal const int ChunkRequestReach = StreamChunkRadius + 1;

    internal const float DefaultEntityRadius = 7f;

    private readonly ShutdownDoors _shutdownDoors;
    private readonly Lock _gate = new();

    private readonly ILogger _logger;

    private readonly WorldCommandQueue _commands = new();

    private readonly WorldCommandExecutor _commandExecutor;

    private readonly TradeService _trade;
    private readonly TraderSalesLedger _traderSales;

    private readonly WanderingTraderService _wanderer;

    private readonly Seasons.SeasonService _seasons;

    private readonly FurnaceService _furnaces;
    private readonly BurningFurnaces _burningFurnaces;
    private readonly FurnaceWatchers _furnaceWatchers;
    private readonly FurnaceHand _furnaceHand;
    private readonly FurnaceRebuild _furnaceRebuild;
    private readonly FurnaceRound _furnaceRound;

    private readonly ChestService _chests;

    private readonly GuildVaultWorldService _guildVault;

    private readonly Auction.AuctionWorldService _auction;

    private readonly Mail.MailWorldService _mail;

    private readonly HeldCharacterSettlement _settlement;

    private readonly CavernCryptCoordinator _crypts;
    private readonly Shrines.ShrineService _shrines;

    private readonly WorldBountyCoordinator _worldBounties;

    private readonly CodexCatalogMetadata _codexMetadata = new();
    private readonly CodexSender _codexSender;
    private readonly CodexDiscoveries _codex;
    private readonly CodexLoader _codexLoader;
    private readonly CodexSaver _codexSaver;

    private readonly PlayerTradeService _playerTrade;
    private readonly PlayerTradeTable _tradeTable;
    private readonly ChatInvitations _invitations = new();

    private readonly BagLocks _bagLocks;
    private readonly PlayerVehicles _vehicles;
    private readonly MonsterAggro _aggro;
    private readonly Monsters.SpawnedMonsterRules _spawnedRules;
    private readonly Combat.KillClaims _claims;
    private readonly Combat.KillSpoils _spoils;
    private readonly StatusEffects.MonsterPulses _pulses;
    private readonly Combat.MonsterBlowReactions _blows;
    private readonly Death.PlayerRevival _revival;
    private readonly Death.ArenaFallen _arenaFallen;
    private readonly WorldPopulation _population;
    private readonly Admin.BoutExits _boutExits;
    private readonly Construction.ReservedGround _reserved;
    private readonly SaplingPlanting _saplings;
    private readonly Tower.TowerBests _towerBests;
    private readonly Quests.StoredBests _storedBests;
    private readonly Deeds.PlayerDeeds _playerDeeds;
    private readonly WornGear _gear;

    private readonly Duels.DuelService _duels;
    private readonly Duels.DuelTable _duelTable;

    private readonly IWorldGenerator _generator;

    private readonly ChunkWorld2D _chunkWorld;

    private readonly ConstructionService _construction;

    private readonly BuildPermissionBook _permissions;

    private readonly DoorService _doors;

    private readonly InventoryService _inventory;

    private readonly EconomyService _commerce;

    private readonly CombatService _combat;

    private readonly PropSwing _propSwing;

    private readonly VillageSiteBuilder _villageSites;
    private readonly VillagePopulation _villagePopulation;
    private readonly VillagerRest _villagerRest;
    private readonly VillagerSpawner _villagerSpawner;
    private readonly SkyhavenPopulation _skyhaven;

    private readonly Carbon.Maps.Caverns.CavePortalStreamer _cavePortals;

    private readonly PlayerActionService _actions;

    private readonly PlayerActs _acts;

    private readonly WorldSimulation _simulation;

    private readonly AoiReplicator _replication;

    private readonly IChunkDeltaStore _chunkDeltaStore;

    private readonly IWorldOutboundSink _outboundSink;

    private readonly TimeProvider _time;
    private readonly CharacterWriteLedger _characterWrites;

    private readonly NeedsService _needs;

    private readonly StaminaService _stamina;

    private readonly WorldTables _tables;

    private readonly WorldReload _reload;

    private readonly PlayerRegistry _players = new();

    private readonly Weather.NightState _night;

    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId = new();

    private readonly GroundLootService _groundLoot;
    private readonly GroundLootBook _lyingLoot;

    private readonly GroundLootPickupService _lootPickup;

    private readonly ProjectileService _projectiles;

    private readonly MonsterCatalog _creatureCatalog;

    private readonly FrozenDictionary<ushort, string> _monsterIdByArchetype;

    private readonly EnchantStrikeHooks _enchantHooks;

    private readonly CharacterProgressionService _progressionService;

    private readonly CreatureSystems _creatures;

    private readonly CharacterPersistenceService _persistence;

    private readonly WorldPersistenceFlusher _flusher;

    private readonly NpcCatalog _npcs;

    private readonly GameplayEntropy _entropy;

    private readonly StatusEffectService _statusEffects;
    private readonly NeedsStatusEffects _needsStatuses;
    private readonly MonsterHitStatuses _monsterHits;

    private readonly OxygenService _oxygen;

    private readonly PlayerStatsSnapshotBuilder _statsSnapshots;

    private readonly DebugArrival _debugArrival = new();
    private readonly DepartureRecord _record;
    private readonly PlayerDepartureService _departure;
    private readonly PlayerTransferExit _transferExit;
    private readonly PlayerAdmissionService _admission;
    private readonly PlayerResumeService _resume;

    // Reusable scratch buffers (zero per-tick heap allocations under steady state).
    // Outbound replication, staged under _gate during the tick and dispatched after it (OutboundTickBuffer).
    private readonly OutboundTickBuffer _outbound = new();

    private readonly AreaOfInterest _area;
    private readonly Hosting.NoticeBoard _notices = new();

    private readonly PlayerUpdateReplicator _updates;

    private readonly WorldEnvironmentState _environment = new();

    private readonly Entity[] _combatHitScratch = new Entity[32];

    private readonly WorldLifecycleEventBuffer _lifecycleEvents = new();

    private readonly PlayerMoveInputs _moveInputs;
    private readonly Hosting.WorldTickOrder _tick;

    /// <summary>Gets or sets optional domain lifecycle observer raised outside the world lock (ADR-069).</summary>
    public IWorldLifecycleObserver? LifecycleObserver { get; set; }

    /// <summary>Gets or sets who hears in-tick player level changes outside the world lock (ADR-066).</summary>
    internal Carbon.Abstractions.World.IPlayerPresenceObserver? Presence { get; set; }

    private readonly NetworkIds _ids = new(1000UL);

    private readonly WorldTickClock _clock = new();

    private readonly WorldTraits _traits;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthoritativeWorld"/> class from a bundled dependencies object.
    /// </summary>
    /// <param name="dependencies">Configuration, persistence stores, and runtime collaborators for the world.</param>
    public AuthoritativeWorld(AuthoritativeWorldDependencies dependencies)
    {
        ArgumentNullException.ThrowIfNull(dependencies);
        ArgumentNullException.ThrowIfNull(dependencies.ChunkDeltaStore);
        ArgumentNullException.ThrowIfNull(dependencies.CharacterStore);
        ArgumentNullException.ThrowIfNull(dependencies.OutboundSink);

        _logger = dependencies.Logger;
        _npcs = dependencies.Npcs;
        _shutdownDoors = dependencies.Doors;
        this.LifecycleObserver = dependencies.LifecycleObserver;
        this.WorldId = dependencies.WorldId;
        _traits = new WorldTraits(dependencies.WorldKind, dependencies.GeneratorKind);
        this.WorldSeed = dependencies.WorldSeed;
        this.TileSize = dependencies.TileSize;
        this.Frequency = dependencies.Frequency;
        this.TickRate = dependencies.TickRate;
        _entropy = dependencies.Entropy;

        _chunkDeltaStore = dependencies.ChunkDeltaStore;
        _outboundSink = dependencies.OutboundSink;
        _time = dependencies.Time;
        _tables = new WorldTables(
            dependencies.Economy?.ItemRules ?? ItemRules.LoadShippedDefaults(), dependencies.Economy, dependencies.Skills,
            dependencies.Races, dependencies.PropHarvest);

        StructureCatalog structures = dependencies.StructureCatalog;
        (_generator, _chunkWorld) = this.InitializeGeneratorAndWorld(structures, dependencies.SharedCaveResolver);
        _chunkWorld.WaterRules = dependencies.Water;
        Farming.FarmPlotBook farmBook = new();
        Construction.BuildRights buildRights = dependencies.SharedBuildRights;
        CharacterWriteLedger characterWrites = _characterWrites = dependencies.CharacterWrites;
        _flusher = new WorldPersistenceFlusher(_chunkWorld, _chunkDeltaStore, dependencies.CharacterStore, dependencies.BuildPermissions, this.WorldId, farmBook, dependencies.FarmPlots, buildRights, characterWrites);

        _simulation = new WorldSimulation(this.TickRate, this.TileSize)
        {
            WorldPhysics = _chunkWorld,
        };
        _area = new AreaOfInterest(_players, _simulation, _outbound, this.TileSize * 24f, this.TileSize);
        _npcReach = new Actors.NpcReach(_simulation, _actorsByNetworkId, _npcs, WorldLayers.Npc);
        _occupancy = new Construction.TileOccupancy(_players, _simulation, _actorsByNetworkId, this.TileSize);
        _cooldowns = new Combat.AbilityCooldowns(_simulation, _clock);
        _cooldownLedger = dependencies.SharedCooldowns;
        CreatureContent creatureContent = dependencies.Creatures;
        if (_traits.IsTown)
        {
            // Never mutate shared dependencies.Creatures.Spawning — clone with an unbounded safe zone for TownHub.
            creatureContent = creatureContent with { Spawning = creatureContent.Spawning.WithSafeZoneRadius(1_000_000f) };
        }
        else if (_traits.IsArena)
        {
            creatureContent = creatureContent with { Spawning = creatureContent.Spawning.ForArena() };
        }
        else if (this.WorldKind == WorldKind.Dungeon)
        {
            creatureContent = creatureContent with { Spawning = creatureContent.Spawning.ForDungeon() };
        }
        _creatureCatalog = creatureContent.Catalog;
        _monsterIdByArchetype = BuildMonsterIdByArchetype(_creatureCatalog);
        Hosting.Late<Combat.PlayerDamageService> damage = new();
        Hosting.Late<StatusEffectService> statusOwner = new();
        _creatures = Monsters.MonsterSpawnService.Register(_simulation, creatureContent, _chunkWorld, _entropy, this.TileSize, WorldLayers.Monster, WorldLayers.Player, new Combat.MonsterAttackEffects(_chunkWorld, damage, this.TileSize), () => statusOwner.Value.Catalog);
        _simulation.RegisterSystem(new LootExpirationSystem());
        _aggro = new MonsterAggro(_simulation, WorldLayers.Monster);
        Hosting.Late<AoiReplicator> replication = new();
        void StackChanged(ulong lootNetId) => replication.Value.QueueSpawnRefresh(lootNetId);
        _lyingLoot = new GroundLootBook(_simulation, _clock, StackChanged);
        GroundLootWalkover walkover = new(_lyingLoot, _clock);
        _groundLoot = new GroundLootService(_simulation, _tables, _ids, _clock, _lyingLoot, walkover);
        _construction = new ConstructionService(
            _chunkWorld,
            structures,
            _occupancy.IsLivingEntityOnTile,
            _simulation,
            this.TileSize,
            _tables,
            _outbound,
            _flusher.DirtyChunks,
            _area.AppendTileRecipients,
            (pos, item) => _groundLoot.Spawn(pos, in item),
            buildRights.Table);
        _permissions = new BuildPermissionBook(buildRights);
        _doors = new DoorService(_players, _simulation, _chunkWorld, _construction, _lyingLoot, _flusher, _occupancy.IsFriendlyEntityOnTile, _occupancy.IsHostileNearDoor, this.TileSize);
        _codexMetadata.Rebuild(_creatureCatalog, dependencies.Economy);
        CodexTransferCache codexCache = dependencies.SharedCodexCache ?? new CodexTransferCache();
        _codexSender = new CodexSender(_gate, _outboundSink, _outbound, _codexMetadata);
        _achievementRecorder = new Deeds.AchievementRecorder(_traits.IsRift);
        _codex = new CodexDiscoveries(_codexSender, _codexMetadata, (state, deed, subject) => _achievementRecorder.OnAchievementDeedLocked(state, deed, subject));
        _codexLoader = new CodexLoader(_gate, _players, dependencies.CodexStore, codexCache, _codex, _codexSender, _logger);
        _codexSaver = new CodexSaver(_gate, _players, dependencies.CodexStore, codexCache, _codexLoader, _logger, _time);
        _needs = new NeedsService(
            _simulation,
            _chunkWorld.Buildings,
            this.TileSize,
            _tables,
            dependencies.NeedsConfig,
            dependencies.FoodCatalog,
            _entropy);
        StatusSaveCodec savedStatuses = new(() => statusOwner.Value.Catalog, this.TickRate);
        _statusEffects = new StatusEffectService(_simulation, this.TickRate, dependencies.StatusEffects, savedStatuses);
        statusOwner.Set(_statusEffects);
        _needsStatuses = new NeedsStatusEffects(_simulation, _statusEffects);
        _monsterHits = new MonsterHitStatuses(_statusEffects, _creatureCatalog, _entropy);
        _persistence = new CharacterPersistenceService(_simulation, _needs, _statusEffects, savedStatuses, _time, characterWrites);
        _owed = new Persistence.OwedCharacters(dependencies.FarmPlots is null ? null : farmBook, _persistence, _players, _flusher);
        Hosting.Late<Persistence.WorldSaveService> saves = new();
        _inventory = new InventoryService(
            _simulation,
            _chunkWorld.Buildings,
            this.TileSize,
            _entropy,
            _tables,
            _clock,
            _npcReach.HasCapableNpcNear,
            _groundLoot,
            _outbound,
            state => _changes!.MarkDirty(state, inventoryChanged: true),
            this.TickRate);
        PairProximity proximity = new(_simulation, this.TileSize, this.TickRate);
        PlayerBlocks blocks = new(() => this.BlockList);
        PlayerTradeTable trades = _tradeTable = new PlayerTradeTable(this.TickRate);
        TradePairCheck tradePair = new(proximity, _persistence, _players);
        PlayerTradeAnnouncer tradeAnnouncer = new(_players, _outbound, _clock, this.TickRate);
        PlayerTradeSwap swap = new(_tables, _outbound, this.OnPlayerTradedLocked, _logger);
        _playerTrade = new PlayerTradeService(_players, _clock, trades, tradePair, new PlayerTradeRequestRule(trades, blocks, tradePair, this.TickRate),
            new PlayerTradeWindow(trades, _players, _clock, tradePair, swap, tradeAnnouncer), _invitations, tradeAnnouncer);
        _bagLocks = new BagLocks(_players, _tradeTable, _persistence);
        _commerce = new EconomyService(_entropy, this.TickRate, _tables, _clock, _groundLoot, _outbound);
        _progressionService = new CharacterProgressionService(_simulation, dependencies.Progression, _creatureCatalog, _tables,
            _clock, state => _changes!.MarkDirty(state, inventoryChanged: false), _commerce.QueueWalletSync, _entropy);
        _enchantHooks = new EnchantStrikeHooks(_simulation, _statusEffects, _entropy, _clock, this.ResolveMonsterArchetypeLocked);
        Dictionary<string, ushort> archetypeByMonsterId = BuildArchetypeByMonsterId(_creatureCatalog);
        _enchantHooks.Configure(_tables.ItemRules, archetypeByMonsterId);
        Hosting.Late<Combat.MonsterDeathService> deaths = new();
        void Die(Entity monster) => deaths.Value.Die(monster);
        _combat = new CombatService(_simulation, _chunkWorld, WorldLayers.Monster, _outbound, _area.CollectViewers,
            // The deaths are built further down, on top of combat.
            Die, _clock, _enchantHooks,
            (attacker, monster, damage, killed) => deaths.Value.OnHurt(attacker, monster, damage, killed));
        _statsSnapshots = new PlayerStatsSnapshotBuilder(_simulation, _progressionService, _needs, _clock, this.TickRate, _tables);
        _chat = new WorldChat.WorldChatService(_players, _simulation, _outbound, _progressionService, _clock, _bagLocks);
        _updates = new PlayerUpdateReplicator(_outbound, _area, _statsSnapshots, _chat, _tables);
        _power = new Progression.PowerAwardService(_simulation, _progressionService, _updates);
        _towerBests = new Tower.TowerBests(_gate, dependencies.TowerStore, _logger);
        // Only the rift world clears rifts, and it cannot without the progress it pays by.
        Rift.RiftLedger? riftLedger = _traits.IsRift || dependencies.RiftStore is not null
            ? new Rift.RiftLedger(dependencies.RiftStore ?? throw new ArgumentNullException(nameof(dependencies), "A rift world needs a rift store."))
            : null;
        QuestRules quests = QuestRules.Compile(
            dependencies.Quests, _creatureCatalog, _tables.ItemRules.ItemCatalog, _npcs);
        _storedBests = new Quests.StoredBests(_towerBests, riftLedger, _logger);
        QuestJournal questJournal = new(_outbound, _persistence, _chat, quests);
        _questGoals = new Quests.QuestGoals(quests, questJournal, _progressionService, _traits.IsRift);
        // What is built above reads it only inside lambdas, so it waits for the goals it reads again.
        _changes = new Persistence.CharacterChanges(_persistence, _codex, _questGoals);
        _questBest = new Quests.QuestStoredBest(_gate, _players, quests, _questGoals, _storedBests);
        QuestAcceptance questAcceptance = new(quests, questJournal, _questGoals, new Quests.QuestHeadStart(_chunkWorld, _construction), _questBest);
        _questEntry = new Quests.QuestEntry(quests, questJournal, questAcceptance, _questBest);
        QuestReward questReward = new(quests, _tables, _outbound, _clock, _power, _updates, _chat);
        QuestHandIn questHandIn = new(quests, questReward, questJournal, _changes, _actorsByNetworkId, _simulation);
        _questRequests = new Quests.QuestRequests(_gate, _players, _bagLocks, quests, questAcceptance, questHandIn, questJournal);

        _playerDeeds = new Deeds.PlayerDeeds(_achievementRecorder, _questGoals);
        _reach = new Construction.TileReach(_players, _simulation, _chunkWorld, _construction, _combat, this.TileSize);
        PropChangeNotice propNotice = new(_outbound, _area.AppendTileRecipients);
        _propRegrowth = new PropRegrowthService(
            _gate, _players, _simulation, _chunkWorld, dependencies.PropRegrowth, this.TileSize, this.TickRate,
            _tables, _outbound, _flusher.MarkTileDirty, propNotice, _reach.IsWithinRange, _clock, _changes);
        _gear = new WornGear(_progressionService, _simulation, _updates);
        _wear = new EquipmentWearService(_tables, _outbound, _changes, _gear);
        _boats = new Boats.BoatService(_simulation, _chunkWorld, _outbound, _tables, _wear);

        _mounts = new Mounts.MountService(
            _simulation, _chunkWorld, _statusEffects, _outbound, _tables, this.WorldKind, this.GeneratorKind, _wear, _chat);
        _vehicles = new PlayerVehicles(_boats, _mounts);
        PropSwingTarget swingTarget = new(_chunkWorld, this.TileSize, _reach.IsInSight);
        PropStrikeService propStrikes = new(
            new PropDamage(
                _chunkWorld, () => _propRegrowth.Rules.Trees, _propRegrowth.PropRegrowDelayTicksLocked, _clock, this.TickRate,
                _flusher.DirtyChunks),
            () => _propRegrowth.Rules.Trees,
            _tables,
            _wear,
            new PropHarvestReward(
                state =>
                {
                    _persistence.MarkDirty(state, inventoryChanged: false);
                    _persistence.MarkExchanged(state.SourceCharacter.Id);
                },
                state => _achievementRecorder.OnAchievementDeedLocked(state, AchievementDeed.PropHarvested),
                (state, xp) =>
                {
                    _power.Grant(state, xp);
                    _changes.MarkDirty(state, inventoryChanged: false);
                }),
            new PropYieldOnGround(
                _tables, _entropy, _clock, _groundLoot, this.TileSize,
                state => _statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer held)
                    ? held.HarvestYieldMultiplier(_statusEffects.Catalog)
                    : 1f));
        _propSwing = new PropSwing(
            _simulation, swingTarget, propStrikes, propNotice, _outbound, new StructureBlowService(_construction, _tables, _outbound));
        _projectiles = new ProjectileService(_simulation, _chunkWorld, WorldLayers.Monster, _ids);

        _stamina = new StaminaService(_simulation, dependencies.Stamina, _outbound);
        _protection = new Players.PlayerProtection(_simulation, _statusEffects, this.TickRate, _clock);
        void CollectKnowers(ulong networkId, List<ulong> knowers) => replication.Value.CollectKnowers(networkId, knowers);
        _acts = new PlayerActs(
            _players,
            _simulation,
            _outbound,
            _clock,
            this.TileSize,
            this.TickRate,
            CollectKnowers);
        ConsumableEffects consumables = new(_simulation, _combat, _statusEffects);
        _oxygen = new OxygenService(_simulation, _chunkWorld, _statusEffects, _outbound, _boats.IsAboardLocked);
        _weatherRules = dependencies.Weather;
        _creatures.Ai.GetDetectionScale = this.DetectionScaleAt;
        _commandExecutor = new WorldCommandExecutor(this, _acts);
        _treasureLedger = new TreasureHuntLedger(_gate, dependencies.TreasureStore);
        TraderBook traderBook = new(_entropy.TraderStockKey);
        TraderStockMessage traderStockMessage = new(traderBook, _outbound, _time);
        TraderCounter traderCounter = new(
            new TraderReach(_players, _simulation, _actorsByNetworkId, _tables, _time, this.StageOf),
            traderBook, traderStockMessage, _outbound, _clock, _time, s => _changes.MarkDirty(s));
        _trade = new TradeService(traderCounter, _bagLocks.IsBagLocked);
        _traderSales = new TraderSalesLedger(traderBook, dependencies.TraderStock);
        ushort furnaceTickRate = this.TickRate == 0 ? (ushort)30 : this.TickRate;
        FurnaceTiles furnaceTiles = new(_chunkWorld);
        FurnaceReach furnaceReach = new(_players, _simulation, _chunkWorld, _construction.Permissions, furnaceTiles, this.TileSize);
        _burningFurnaces = new BurningFurnaces(_chunkWorld, _area, _outbound, _flusher);
        _furnaceWatchers = new FurnaceWatchers(furnaceReach, furnaceTiles, _players, _burningFurnaces, _tables, _outbound, furnaceTickRate);
        FurnaceChanges furnaceChanges = new(_furnaceWatchers, _flusher);
        FurnaceSpill furnaceSpill = new(furnaceTiles, _chunkWorld, _groundLoot, this.TileSize, _flusher);
        _furnaceRebuild = new FurnaceRebuild(_chunkWorld, _burningFurnaces, furnaceSpill, _tables, _flusher);
        _furnaceHand = new FurnaceHand(
            furnaceReach, furnaceSpill, _burningFurnaces, furnaceChanges, _tables, _outbound, this.OnBagExchangedWithChunkLocked);
        _furnaceRound = new FurnaceRound(
            furnaceTiles, _burningFurnaces, furnaceChanges, furnaceSpill, _furnaceWatchers, _tables, furnaceTickRate);
        _furnaces = new FurnaceService(_furnaceHand, _furnaceWatchers, _bagLocks)
        {
            Succeeded = command => _acts.TellCommand(in command),
        };
        _chests = new ChestService(
            _players,
            _simulation,
            _chunkWorld,
            _construction.Permissions,
            this.TileSize,
            this.TickRate,
            _tables,
            _outbound,
            _groundLoot,
            _flusher.MarkTileDirty,
            this.OnBagExchangedWithChunkLocked,
            _bagLocks.IsBagLocked,
            _entropy,
            _clock,
            new CryptBossLock(_simulation, _actorsByNetworkId, this.TileSize, WorldLayers.Monster).IsLocked,
            this.WorldId)
        {
            Succeeded = command => _acts.TellCommand(in command),
        };
        Treasure.HuntingGround huntingGround = new(this.WorldKind, this.WorldId, this.TileSize);
        Treasure.TreasureStatuses treasureStatuses = new(_outbound, _tables);
        Treasure.TreasureRolls treasureRolls = new(_entropy, _clock);
        _treasureGuards = new Treasure.TreasureGuards(_simulation, _actorsByNetworkId);
        _hunts = new Treasure.RunningHunts(_treasureGuards, treasureStatuses, _treasureLedger, huntingGround, treasureRolls);
        _huntFlush = new Treasure.HuntFlush(_gate, _treasureLedger, _logger);
        _huntLoads = new Treasure.HuntLoads(_gate, _players, _treasureLedger, _hunts, treasureStatuses, huntingGround, _logger);
        _mapStudy = new Treasure.MapStudy(
            _players, _bagLocks, _tables, new Treasure.SiteSearches(_chunkWorld, _creatures, treasureRolls, _clock, this.Frequency, this.TickRate),
            new Treasure.UsedMaps(_outbound, _changes), _hunts, treasureStatuses);
        _mapUse = new Treasure.MapUse(huntingGround, _tables, _simulation, _bagLocks, _hunts, _mapStudy, treasureStatuses);
        Treasure.TreasureDig dig = new(
            _simulation, _bagLocks, _clock,
            new Treasure.GuardRaising(_simulation, _creatures, _creatureCatalog, treasureRolls, _treasureGuards, huntingGround),
            treasureStatuses, huntingGround, this.TickRate);
        _treasureRequests = new Treasure.TreasureRequests(_gate, _players, _simulation, _tables, _hunts, dig);
        Treasure.TreasurePrize prize = new(_treasureLedger, _bagLocks, _playerDeeds, _huntFlush);
        _huntStep = new Treasure.HuntStep(
            _players, _simulation, _tables, _hunts, dig,
            new Treasure.GuardWatch(_simulation, _treasureGuards, prize, treasureStatuses, huntingGround, _clock, this.TickRate));
        Treasure.TreasureLoot treasureLoot = new(_groundLoot, _tables, _clock, this.TickRate);
        _prizeDrop = new Treasure.PrizeDrop(_treasureLedger, _tables, treasureRolls, _players, treasureLoot, huntingGround, treasureStatuses);
        _mapSources = new Treasure.MapSources(_tables, treasureRolls, _commerce, _partyShare, _creatures, treasureLoot, huntingGround);
        _crypts = new CavernCryptCoordinator(
            _mapSources,
            _chunkWorld,
            _players,
            _chat,
            _monsterIdByArchetype,
            _tables,
            _time,
            _simulation,
            _actorsByNetworkId,
            _chests,
            _entropy,
            _clock,
            this.TileSize);
        Action<int, int> structureRemoved = _chests.OnStructureRemovedLocked;
        structureRemoved += furnaceSpill.OnStructureRemovedLocked;
        _construction.SetStructureLifecycleCallbacks(structureRemoved, this.OnStructureCompletedLocked);
        _defence = new DefenceGrounds(_chunkWorld, _construction.Permissions, _flusher.MarkTileDirty, _construction.Catalog.Rules.Defence);
        _construction.Grounds = _defence;
        VillageMaterializer villages = new(_chunkWorld, VillageBuildingCatalog.LoadEmbedded(_construction.Catalog), _construction.Catalog);
        _villageSites = new VillageSiteBuilder(
            _chunkWorld, villages, _flusher.DirtyChunks, (tx, ty, role, sx, sy, seeded) => _chests.SeedVillageChestLocked(tx, ty, role, sx, sy, seeded));
        _villagerRest = new VillagerRest(_simulation, _chunkWorld, this.TileSize);
        _villagerSpawner = new VillagerSpawner(
            _simulation, _actorsByNetworkId, _ids, _npcs, _villagerRest, this.TileSize, new VillagerBody(DefaultEntityRadius, WorldLayers.Npc, this.TickRate));
        VillagerPlacer villagerPlacer = new(_chunkWorld, _actorsByNetworkId, this.TileSize);
        VillagerStaffing villagerStaffing = new(villagerPlacer, _villagerSpawner);
        _villagePopulation = new VillagePopulation(_chunkWorld, _villageSites, villagerPlacer, _villagerSpawner, this.TileSize);
        _skyhaven = new SkyhavenPopulation(villagerStaffing);
        _wanderer = new WanderingTraderService(_entropy.WanderingTraderKey, _players, _simulation, _villageSites, villagerStaffing, this.WorldKind == WorldKind.Overworld ? _generator.Landmarks : null, _tables, _outbound, _time, this.TileSize);
        _seasons = new Seasons.SeasonService(_players, _simulation, villagerStaffing, _traits.IsTown && !_traits.IsWar, _tables, _outbound, _time, dependencies.SharedSeasonSwitch,
            _gate, _entropy, _groundLoot, _codex, this.TickRate, _clock, _changes);
        _cavePortals = new Carbon.Maps.Caverns.CavePortalStreamer(_chunkWorld, _crypts.SeedCavernChestLocked);
        _population = new WorldPopulation(_villagePopulation, _cavePortals, _flusher, this.TileSize);
        _worldBounties = new WorldBountyCoordinator(
            _gate,
            _players,
            _simulation,
            _chunkWorld,
            _clock,
            this.TickRate,
            this.TileSize,
            _tables,
            _bagLocks.IsBagLocked,
            _progressionService,
            _outbound,
            _changes.MarkDirty,
            _power.Grant,
            (pos, drop, owner) => _groundLoot.SpawnReward(pos, in drop, owner.SourceCharacter.Id, owner.Session.PlayerNetworkId),
            _logger,
            _commands,
            _chat,
            dependencies.SharedBountyService,
            dependencies.SharedBountyProgress)
        {
            Claimed = state => _achievementRecorder.OnAchievementDeedLocked(state, AchievementDeed.BountyClaimed),
        };
        if (_traits.IsTown && !_traits.IsWar)
        {
            _skyhaven.Populate();
        }
        _petIdentities = new Pets.PetIdentities(_monsterIdByArchetype, _creatureCatalog, creatureContent.Pets);
        _replication = new AoiReplicator(_simulation, _outbound, this.TileSize * 24f, DefaultEntityRadius, new SpawnIdentityLookup(_players, _actorsByNetworkId, new LootSpawnIdentity(_lyingLoot, _tables, _clock, _players.GetNetworkIdOfCharacter, this.TickRate), _projectiles, _tables, _petIdentities.TryResolve).Resolve);
        replication.Set(_replication);
        _creatures.Spawner.ViewHalfExtent = _replication.ViewRadius + SpatialAoiTracker.DefaultExitMargin;

        // ADR-111: the features that are classes of their own.
        _luckyWheel = new LuckyWheel.LuckyWheelQueue(new LuckyWheel.LuckyWheelSpin(
            _players, _simulation, _bagLocks, _tables,
            new LuckyWheel.FortuneTellerReach(_simulation, _actorsByNetworkId, _npcs),
            new LuckyWheel.LuckyWheelDraws(_entropy, _clock),
            new LuckyWheel.LuckyWheelAward(_outbound, _changes, _clock)));
        _worldBoss = new WorldBoss.WorldBossService(
            _gate, _players, _simulation, _chunkWorld, _actorsByNetworkId, _creatures, _creatureCatalog, _statusEffects,
            _progressionService, _construction.Catalog, _tables, _entropy, _groundLoot, _outbound, _time, _logger,
            this.WorldKind, _traits.IsArena, _traits.IsWar, this.TileSize, this.TickRate, WorldLayers.Monster, WorldLayers.Player, _clock, _changes, _bagLocks,
            _playerDeeds, _power, _notices, _chat, _area, new WorldBoss.BossKindCredit(_codex, _worldBounties));
        _weather = new Weather.WeatherService(
            _weatherRules, _players, _simulation, _chunkWorld, _environment, _statusEffects, _combat, _actorsByNetworkId, _entropy,
            _outbound, _time, this.WorldKind, this.TileSize, this.TickRate, WorldLayers.Player | WorldLayers.Monster, _clock, _area, _worldBoss, _treasureGuards);
        Fishing.FishingStatuses fishingStatuses = new(_outbound);
        Fishing.FishingRolls fishingRolls = new(_entropy, _clock);
        _fishingLines = new Fishing.FishingLines(_players, _simulation, _tables, _bagLocks, _clock, fishingStatuses, this.TickRate);
        _cast = new Fishing.FishingCast(
            _gate, _players, _tables, _fishingLines, new Fishing.CastTarget(_chunkWorld, _combat, this.TileSize),
            new Fishing.BiteWait(fishingRolls, _chunkWorld, _weather, _weatherRules?.RainFishingWaitMultiplier ?? 1f, this.TileSize, this.TickRate));
        Fishing.FishLanding landing = new(
            new Fishing.BitingFish(fishingRolls, _tables, _environment, _chunkWorld, _clock, this.TickRate),
            new Fishing.CatchBag(_codex, _groundLoot, _tables, _outbound, _changes, _clock, this.TickRate),
            _playerDeeds, _mapSources, _wear, _fishingLines);
        _reel = new Fishing.FishingReel(_gate, _players, _tables, _fishingLines, landing, _clock, this.TickRate);
        FastTravel.HomeBedRule homeBeds = new(_chunkWorld.Buildings, _chunkWorld.Construction, buildRights.Table);
        _survival = new Needs.SurvivalService(
            _gate, _players, _simulation, _chunkWorld, _needs, _tables, _statusEffects, _outbound, _codex, consumables,
            new Needs.RoomComfort(_simulation, _chunkWorld, _construction, _needs, this.TileSize), this.TileSize, this.TickRate,
            _traits.IsArena, _clock, _changes, _playerDeeds, _combat, _fishingLines, _vehicles,
            new Needs.HomeClaim(homeBeds, _changes, _chat, this.WorldId));

        _revival = new Death.PlayerRevival(_simulation, _chunkWorld, this.WorldKind, _survival, _changes);
        // Farming (ADR-103): a world without fields has no parts of it, and still answers a build.
        Farming.OwnerNotices ownerNotices = new(_players, _chat);
        Farming.NoFarmland noFarmland = new(ownerNotices);
        if (this.WorldKind == WorldKind.Overworld && dependencies.Farming is { } farmRules && dependencies.FarmingOdds is { } farmOdds)
        {
            Farming.FieldClimate climate = new(farmRules, _weatherRules, _entropy, _time);
            Farming.SprinklerCoverage sprinklers = new(_chunkWorld, _construction, _defence, farmRules);
            Farming.PlotNews plotNews = new(climate, _outbound, _area.AppendTileRecipients);
            Farming.PlotFootings footings = new(_chunkWorld, farmBook, sprinklers, _defence, climate, plotNews);
            Farming.PlotShelter shelter = new(_chunkWorld, farmBook, sprinklers, climate, plotNews);
            Farming.BuiltPlots builtPlots = new(farmBook, sprinklers, footings, shelter);
            Farming.HandBag handBag = new(_outbound, _changes);
            Farming.HarvestSavePace? pace = dependencies.FarmPlots is null ? null : new(_gate, _treasureLedger, saves, _clock, this.TickRate, _logger);
            Farming.PlotReaping reaping = new(
                climate, new Farming.HarvestRoll(farmOdds, _entropy, _clock), _tables, _codex, _playerDeeds, _construction);
            Farming.PlotWork work = new(
                _construction, new Farming.PlotTending(climate), reaping, new Farming.WorkedPlot(farmBook, plotNews, handBag, _persistence, pace));
            Farming.FarmHand hand = new(
                _gate,
                new Farming.HandReach(_players, _simulation, _bagLocks, _vehicles, _construction, this.TileSize),
                new Farming.HeldItems(_tables),
                new Farming.FieldPlots(_chunkWorld, builtPlots, farmBook),
                work,
                new Farming.WateringCanFill(farmRules, _chunkWorld, _tables, handBag));
            _fields = new Farming.FarmFields(
                hand,
                builtPlots,
                shelter,
                new(_gate, _players, _simulation, farmBook, climate, plotNews, this.TileSize),
                new(dependencies.FarmPlots, _chunkWorld, farmBook, sprinklers, footings, builtPlots, climate),
                pace,
                new(_chunkWorld, footings, farmBook, climate));
            _construction.PlotGate = new Farming.PlotPermission(
                farmRules, _chunkWorld, farmBook, sprinklers, ownerNotices, noFarmland).Check;
            _construction.FootprintChanged = builtPlots.Follow;
        }
        else
        {
            _construction.PlotGate = (ownerId, _, _, _) => noFarmland.Refuse(ownerId);
        }

        HeldCharacterSettlement settlement = _settlement = new(
            _players, _simulation, _persistence, characterWrites, _outbound, _groundLoot, _tables,
            s => _changes.MarkDirty(s, inventoryChanged: true), _clock,
            _fields?.Pace is { } harvests ? harvests.SaveBeforeHoldAsync : static _ => Task.CompletedTask,
            saves);
        _travel = new FastTravel.TravelRules(_persistence, _clock, this.TickRate, _traits.IsWar);
        _fastTravel = new FastTravel.FastTravelService(
            _gate, _players, _simulation, _chunkWorld, this.TileSize, this.Frequency, dependencies.NameMask, _flusher.MarkTileDirty, _travel, homeBeds,
            recall => _settlement.Deliver(recall.CharacterId, recall.Scroll, bagSlot: -1, gold: 0L, default), _outbound, _logger);
        _auction = new Auction.AuctionWorldService(
            _players, _simulation, _persistence, settlement, _tables, _npcReach.IsNearAuctioneer,
            _needs, s => _changes.MarkDirty(s, inventoryChanged: true), _bagLocks.IsBagLocked, _clock);
        _mail = new Mail.MailWorldService(
            _players, _simulation, _persistence, settlement, _tables, _chunkWorld,
            _needs, s => _changes.MarkDirty(s, inventoryChanged: true), _bagLocks.IsBagLocked, _clock);
        _guildVault = new GuildVaultWorldService(
            this.WorldId,
            _players,
            _simulation,
            _chunkWorld,
            this.TileSize,
            _persistence,
            settlement,
            _tables,
            s => _changes.MarkDirty(s, inventoryChanged: true),
            _bagLocks.IsBagLocked,
            _clock)
        {
            Opened = connectionId => _acts.TellOpening(
                WorldCommandKind.GuildVaultOpen, connectionId, GuildVaultWorldService.ChestTile.X, GuildVaultWorldService.ChestTile.Y),
        };
        Duels.DuelTable duels = _duelTable = new Duels.DuelTable(this.TickRate);
        Duels.DuelPairCheck duelPair = new(proximity, !_traits.IsTown && !_traits.IsArena,
            connectionId => trades.TryGet(connectionId, out _) || _guildVault.IsBusy(connectionId), blocks);
        Duels.DuelRing ring = new(_simulation, proximity, this.TileSize);
        Hosting.Late<Bouts.BoutService> duelBouts = new();
        Duels.DuelHold hold = new(_simulation, _statusEffects, duelBouts);
        Duels.DuelAnnouncer duelAnnouncer = new(_players, _outbound, _clock, this.TileSize, this.TickRate);
        Duels.DuelEnding ending = new(duels, hold, duelAnnouncer, _achievementRecorder);
        _duels = new Duels.DuelService(_players, _clock, duels, new Duels.DuelRequests(duels, duelPair, ring, hold, ending, duelAnnouncer, this.TickRate),
            ending, ring, _invitations, duelAnnouncer)
        {
            Doors = _shutdownDoors,
        };
        DefenceRules raidRules = _construction.Catalog.Rules.Defence;
        Defence.RaidDefenders raidDefenders = new(_players, _simulation, _defence, _construction.Permissions, raidRules, this.TileSize);
        Defence.GuardPosts posts = new(_chunkWorld);
        Defence.RaidMarks raidMarks = new(_chunkWorld, _flusher, _defence, raidRules, _clock, this.TickRate);
        Defence.RaidStatus raidStatus = new(_outbound, _players, raidDefenders, posts);
        Defence.OwedHorns owedHorns = new(raidMarks, _players, _bagLocks, _changes, _outbound, _tables, raidStatus);
        Defence.RaidWaves raidWaves = new(_simulation, _chunkWorld, _creatures, _creatureCatalog, _entropy, _clock, this.TileSize);
        _raidMonsters = new Defence.RaidMonsters(_simulation, _actorsByNetworkId, _defence);
        Defence.RaidSiege raidSiege = new(_simulation, _actorsByNetworkId, _chunkWorld, _construction, _defence, this.TileSize);
        Defence.RaidRuins raidRuins = new(_defence, _construction, _furnaceRebuild, _fields?.Built);
        Defence.RaidReward raidReward = new(_players, raidDefenders, _playerDeeds, _commerce, this.TileSize);
        Defence.RaidEnd raidEnd = new(_raidMonsters, _defence, raidRuins, raidMarks, raidStatus, raidReward);
        _raidRecovery = new Defence.RaidRecovery(_chunkWorld, _defence, raidRuins, raidMarks, owedHorns);
        Defence.HornGround hornGround = new(
            _simulation, _chunkWorld, posts, _construction, this.WorldKind, creatureContent.Spawning.VillageSafeMarginTiles, this.TileSize);
        Defence.PlotClaims plotClaims = new(_defence, raidMarks, raidRules);
        Defence.RaidMuster raidMuster = new(_defence, raidMarks, _changes, raidDefenders, _progressionService, raidWaves, raidStatus);
        _warHorn = new Defence.WarHorn(hornGround, plotClaims, _bagLocks, owedHorns, raidMuster, raidStatus)
        {
            Doors = _shutdownDoors,
        };
        Defence.RaidStep raidStep = new(_raidMonsters, raidDefenders, raidWaves, raidSiege, raidEnd, raidStatus, posts);
        _raidRound = new Defence.RaidRound(_defence, posts, owedHorns, raidStep, _clock, this.TickRate);
        _spawnedRules = new Monsters.SpawnedMonsterRules(_raidMonsters, _treasureGuards, _chat);
        _monsterSpawns = new Monsters.MonsterSpawnService(
            _simulation, _actorsByNetworkId, _creatures, _creatureCatalog, _chunkWorld, _statusEffects, _progressionService, _entropy,
            _outbound, _area, _tables, _ids, _clock, _worldBoss, _spawnedRules, _traits.IsArena, this.TileSize, WorldLayers.Monster, WorldLayers.Player);

        _arenas = new Arenas.ArenaGrounds(
            _actorsByNetworkId, _simulation, _creatures, _creatureCatalog, this.TileSize, WorldLayers.Monster, WorldLayers.Player, _monsterSpawns);
        _tower = new Tower.TowerService(
            _gate, _players, _simulation, _actorsByNetworkId, _npcs, _statusEffects, _tables, _entropy, _outbound,
            _time, _logger, dependencies.TowerStore, _towerBests, _traits.IsTower, this.TileSize, this.TickRate, _arenas, _clock, _changes, _bagLocks, _playerDeeds);
        _riftPayouts = dependencies.SharedRiftPayouts;
        _rift = new Rift.RiftService(
            _gate, _players, _simulation, _actorsByNetworkId, _npcs, _statusEffects, _tables, _entropy, _outbound, _time, _logger,
            riftLedger, _partyShare, _traits.IsRift, this.TileSize, this.TickRate, _arenas, _clock, _changes, _bagLocks, _revival, _aggro, _chat, _riftPayouts,
            new Rift.RiftItemRewards(_tables, _outbound, _changes, _bagLocks), _playerDeeds);
        _warfield = new War.WarfieldService(
            _gate,
            new War.WarGround(_players, _simulation, _statusEffects, _protection, _outbound, new War.WarTicks(_clock, this.TickRate), this.TileSize),
            _playerDeeds, _time, _logger, _notices, _shutdownDoors);
        _warReadiness = new War.WarReadiness(_gate, _players, _tradeTable, _guildVault, _persistence, raidDefenders);
        _partyRewards = new Parties.PartyRewards(
            _gate, _players, _simulation, _outbound, _partyShare, _progressionService, this.WorldId, this.TileSize, _clock, _changes, _power);

        _lootPickup = new GroundLootPickupService(
            _simulation,
            _lyingLoot,
            walkover,
            _clock,
            _reach.HasClearLine,
            new BagPickup(
                _tables, _lyingLoot, _outbound, _changes,
                state => _bagLocks.IsBagLocked(state.Session.ConnectionId), _codex.RecordItemDiscoveredLocked),
            new WalletPickup(_lyingLoot, _outbound, _clock, _changes, _partyRewards.ShareGoldLocked));
        Pets.LivingMonsters livingMonsters = new(_simulation);
        Pets.PetBag petBag = new(_bagLocks, _outbound);
        _petStable = new Pets.PetStable(_gate, _players, creatureContent.Pets, petBag, _changes);
        _tameClaims = new Pets.TameClaims(_simulation, _actorsByNetworkId, creatureContent.Pets);
        _petAttention = new Pets.PetAttention(_simulation, _clock, this.TickRate);
        _petGrowth = new Pets.PetGrowth(creatureContent.Pets, _changes);
        _petTaming = new Pets.PetTaming(
            creatureContent.Pets,
            new Pets.TameSearch(_simulation, _actorsByNetworkId, livingMonsters, _treasureGuards, _combat, _partyShare, this.TileSize, WorldLayers.Monster),
            petBag, _simulation, _actorsByNetworkId, _entropy, _clock, _playerDeeds, _changes, _traits.IsArena);
        Pets.PetDistraction petDistraction = new(_simulation, livingMonsters, _worldBoss, _clock, this.TickRate);
        Pets.PetTraits petTraits = new(
            new Pets.PetFetch(_lyingLoot, _lootPickup, _clock, this.TileSize, DefaultEntityRadius),
            new Pets.PetLookout(_simulation, livingMonsters, _chunkWorld, this.TileSize, WorldLayers.Monster),
            petDistraction, _clock, this.TickRate);
        _petSpawner = new Pets.PetSpawner(_simulation, _ids, _petIdentities, petDistraction, DefaultEntityRadius);
        Pets.PetVitals petVitals = new(_simulation, _changes);
        Pets.PetFight petFight = new(
            _simulation,
            new Pets.PetPursuit(_simulation, livingMonsters, _combat, _clock, this.TileSize),
            new Pets.PetMovement(_simulation, _chunkWorld, this.TickRate),
            new Pets.PetWounds(_simulation, _worldBoss, petVitals, _petSpawner, _time, _clock, this.TickRate),
            new Pets.PetBite(_combat, _tables, new Pets.PetSlow(_statusEffects, livingMonsters, _worldBoss), _clock, this.TickRate),
            _clock, this.TickRate);
        _petStep = new Pets.PetStep(
            creatureContent.Pets, _players, _simulation,
            new Pets.PetKeeper(_petSpawner, _vehicles, _changes, _time, _traits.IsArena),
            new Pets.PetUpkeep(petVitals, _changes, _clock, this.TickRate),
            petFight, petTraits, new Pets.PetStatusReport(_time, _outbound));


        _arenaFallen = new Death.ArenaFallen(_tower, _rift, _traits.IsTower, _traits.IsRift);
        _death = new Death.PlayerDeathService(
            _gate, _players, _simulation, _outbound, _tables, _actorsByNetworkId, _statusEffects, _persistence,
            _commerce, _progressionService, _duels, _traits.IsRift, _clock, _changes, _survival, _aggro, _revival, _warfield, _arenaFallen, _protection);

        _bouts = new Bouts.BoutService(
            _simulation, _combat, _statusEffects, _enchantHooks, _progressionService, _duels, _clock, _combat, _warfield, _survival, _mounts);
        duelBouts.Set(_bouts);

        _claims = new Combat.KillClaims(_worldBoss, _treasureGuards);
        _spoils = new Combat.KillSpoils(_mapSources, _seasons);
        _rewards = new Combat.MonsterRewardService(
            _simulation, _actorsByNetworkId, _progressionService, _commerce, _environment, _creatures, _entropy, _tables, _partyShare,
            _worldBounties, _codex, _lifecycleEvents, () => this.LifecycleObserver is not null, _monsterIdByArchetype, _clock, _power, _playerDeeds, _changes,
            _claims, _partyRewards, _spoils, _petAttention, _tameClaims, _petGrowth, this.WorldId, _traits.IsArena);
        _deaths = new Combat.MonsterDeathService(
            _simulation, _players, _actorsByNetworkId, _treasureGuards.TryTakeKilledLocked, _worldBoss.TryTakeKilledLocked,
            _rewards, _traits.IsArena, _rift.OnRiftMonsterKilledLocked, _crypts.OnMonsterDiedLocked);
        deaths.Set(_deaths);
        _pulses = new StatusEffects.MonsterPulses(_worldBoss, _rewards, _deaths);
        _statusPulses = new StatusEffects.StatusPulseService(
            _players, _simulation, _statusEffects, _needsStatuses, new OwnerStatusList(_statusEffects, _needsStatuses, this.TickRate),
            _oxygen, _needs, _outbound, _changes, _death, _combat, _bouts, _pulses);

        _boutExits = new Admin.BoutExits(_duels, _warfield);
        Creative.CreativeSwitch creativeSwitch = new(
            _simulation, _progressionService, _codexSender, _changes, _achievementRecorder, DefaultEntityRadius, WorldLayers.Player);
        Creative.CreativeAccess creativeAccess = new(
            dependencies.SingleplayerMode,
            dependencies.SingleplayerDefaultGameMode,
            dependencies.SingleplayerCheatsOverride,
            dependencies.RoleTracker);
        _creativeModes = new Creative.CreativeModes(_gate, _players, creativeAccess, creativeSwitch);
        _creativeFlight = new Creative.CreativeFlight(_gate, _players, creativeSwitch);
        _creativeHand = new Creative.CreativeHand(_gate, _players, _tables, _outbound, _changes, _progressionService, _gear);

        Admin.AdminTargets adminTargets = new(_players, _simulation);
        Admin.WorldSelectorEvaluator selectors = new(
            this.TileSize, _simulation, _chunkWorld, _players, _actorsByNetworkId, _creatureCatalog, adminTargets);
        _admin = new Admin.WorldAdminService(
            _gate, this.WorldId, this.TileSize, _players, _simulation, _chunkWorld, _generator, _environment, _progressionService, _clock, adminTargets,
            new Admin.WorldAdminNavigationService(this.WorldId, this.TileSize, _simulation, _chunkWorld, adminTargets, selectors, _population, _changes, _duels),
            new Admin.WorldAdminInventoryService(_simulation, _outbound, _tables, _groundLoot, adminTargets, _clock, _changes, _gear, _power, _updates),
            new Admin.WorldAdminCombatService(
                this.TileSize, WorldLayers.Monster, WorldLayers.Player, _simulation, _chunkWorld, _players, _actorsByNetworkId, _creatureCatalog, _creatures,
                _statusEffects, adminTargets, selectors, _combat, _boutExits, _death, _revival, _changes, _creativeModes),
            new Admin.WorldAdminEnvironmentService(this.TickRate, _environment, _players, _outbound, _clock));

        _enchanting = new Enchanting.EnchantingService(
            _gate, _players, _simulation, _inventory, _updates, _outbound, _tables, _progressionService, _changes, _bagLocks);
        _sockets = new Sockets.SocketService(
            _gate, _players, _simulation, _inventory, _updates, _outbound, _progressionService, _changes, _playerDeeds, _chat);
        _wallets = new Commerce.PlayerWalletService(
            _gate, _players, _simulation, _inventory, _updates, _outbound, _progressionService, _changes);
        _bag = new Inventory.InventoryCommandService(
            _gate, _players, _simulation, _inventory, _updates, _outbound, _tables, _progressionService, _changes,
            _chunkWorld, _codex, _power, _playerDeeds, _fishingLines, this.TileSize, _traits.IsArena, _chests);
        _enhancement = new Inventory.ForgeEnhancementService(
            _gate, _players, _simulation, _inventory, _updates, _outbound, _tables, _progressionService, _changes,
            _power, _playerDeeds);
        _shrines = new Shrines.ShrineService(
            _players, _simulation, _chunkWorld, _reach, _statusEffects, _outbound, _clock, _changes, _time, state => _mounts.IsRidingLocked(state), this.TickRate);
        if (dependencies.ClosedArrivalGround)
        {
            _arrivalGround = new Hosting.ArrivalGround(
                this.WorldKind == WorldKind.Overworld ? this.SpawnTile : null, this.CaveResolver, _construction.Catalog);
        }

        _reserved = new Construction.ReservedGround(_worldBoss, _arrivalGround);
        _saplings = new SaplingPlanting(_propRegrowth, _arrivalGround, _traits.IsBuildingForbidden);
        _building = new Construction.BuildingService(
            _gate, _players, _construction, _permissions, _doors, _reach, _area, _outbound,
            _tables, _stamina, _reserved, _saplings,
            new Construction.PlayerMaterialSource(_construction, _simulation, _groundLoot, _outbound, _changes, _chests, _bagLocks), this.TileSize, this.TickRate,
            _traits.IsBuildingForbidden, _chunkWorld.Buildings);
        _harvest = new Props.PropHarvestCommandService(
            _gate, _chunkWorld, propStrikes, propNotice, _reach, _cooldowns, _stamina, _needs, _updates,
            _tables, _vehicles, this.TickRate, _traits.IsBuildingForbidden);
        _chunkDeltas = new Replication.ChunkDeltaServer(
            _gate, _players, _simulation, _chunkWorld, _villageSites, _cavePortals, _flusher, _logger, _clock, this.TileSize, this.TickRate,
            ChunkRequestReach);

        Combat.MonsterBlowReader blows = new(_simulation, _actorsByNetworkId, _progressionService, _creatures, _creatureCatalog);
        _blows = new Combat.MonsterBlowReactions(_tower, _boats, _mounts, _survival, _rift, _chunkWorld);
        _damage = new Combat.PlayerDamageService(
            _players, _simulation, _actorsByNetworkId, _progressionService, _combat, _duels, _wear, _monsterHits, _creatures,
            _creatureCatalog, blows, _projectiles, _clock, _death, _blows, _petAttention);
        damage.Set(_damage);
        _projectileImpacts = new Combat.ProjectileImpactService(
            _players, _simulation, _combat, _statusEffects, _entropy, _damage, _clock, _bouts, _blows, DefaultEntityRadius);
        _skillStatuses = new Combat.SkillStatusService(_simulation, _statusEffects, _entropy, _clock);
        PlayerActionContext actionContext = new(
            _changes, _persistence, _survival, _protection, _boats, _mounts, _tables, _building, _fastTravel, _warHorn,
            _progressionService, _simulation, _updates, _combat, _petTaming, _mapUse, _codex, _bouts, _skillStatuses);
        _actions = new PlayerActionService(
            _simulation,
            this.TickRate,
            WorldLayers.Monster,
            WorldLayers.Player,
            _tables,
            _clock,
            _outbound,
            _combat,
            _projectiles,
            swingTarget,
            _propSwing,
            _inventory,
            _needs,
            _stamina,
            consumables,
            actionContext,
            _entropy,
            _wear,
            _gear,
            _acts,
            () => _progressionService.Config);

        _siege = new Construction.MonsterSiegeService(
            _simulation, _actorsByNetworkId, _chunkWorld, _construction, _defence, _combat, _deaths, _clock, _worldBoss, this.TickRate, this.TileSize);

        _saves = new Persistence.WorldSaveService(
            _gate, _players, _traderSales, _treasureLedger, _persistence, _flusher, _worldBounties, _codexSaver, _towerBests, _rift, _owed, _clock, _time,
            _warfield,
            _logger);
        saves.Set(_saves);

        _reload = new WorldReload(
            _tables, _enchantHooks, archetypeByMonsterId, _needs, _players, _progressionService, _statusEffects, _monsterHits,
            _stamina, _chunkWorld, _propRegrowth, _codexMetadata, _creatureCatalog);
        _worldBoss.PrepareSites();
        _moveInputs = new PlayerMoveInputs(_players);
        _night = new Weather.NightState(
            _environment, _clock, this.TickRate, _creatures, _lifecycleEvents, this.WorldId, () => this.LifecycleObserver is not null);
        _record = new DepartureRecord(_survival, _cooldowns, _cooldownLedger, _persistence, _owed, this.TickRate, _time);
        ConnectionRelease release = new(_furnaceWatchers, _chests, _replication, _chunkWorld);
        _departure = new PlayerDepartureService(
            _players, _playerTrade, _duels, _record,
            new DepartureCleanup(_warfield, _mapStudy, _hunts, _worldBounties, _codexSaver, _petSpawner), release, _simulation);
        _linger = new LingerService(
            _players, new LingerExit(_departure, _playerTrade, _duels, _survival, _simulation, release, _chunkWorld),
            !_traits.IsArena && !_traits.IsWar, this.TickRate, _clock);
        _transferExit = new PlayerTransferExit(
            _players, _travel, _duels, _simulation, _departure, _record, new ArenaAbandon(_traits, _arenas, _tower, _rift));
        (_admission, _resume) = this.ComposeEntry();
        _tick = new Hosting.WorldTickOrder(this.ComposeTick());
    }

    // Entry, fresh or over a lingering character (ADR-124 D6).
    private (PlayerAdmissionService Admission, PlayerResumeService Resume) ComposeEntry()
    {
        PlayerEntryService entry = new(_simulation, _tables, _progressionService, _needs, _statusEffects, _inventory, _commerce);
        AdmissionGate admission = new(_players, _record, _departure, _arenas);
        LookChoice looks = new(_tables, _time);
        PlayerExploration exploration = new(_traits, _chunkWorld, _codex, _questGoals, _population, this.TileSize);
        EntryDescription description = new(
            this.WorldId, new WorldSurface(this.WorldSeed, this.TileSize, this.Frequency, this.TickRate), _clock, _simulation, _traits);
        PlayerArrival arrival = new(
            _debugArrival,
            new ArrivalSpot(_debugArrival, _traits, _chunkWorld, this.TileSize),
            new PlayerBodySpawner(_chunkWorld, _population, _ids, _simulation, _traits, _creatures),
            entry);
        PlayerJoining joining = new(
            new PlayerRestore(_progressionService, _creativeModes, _cooldowns, _cooldownLedger, _time, this.TickRate),
            exploration,
            new PlayerRegistration(_players, _settlement, _warfield, _replication),
            new PlayerGreeting(_worldBounties, _codexSaver, _codex, _questEntry, _shrines),
            _changes);
        PlayerWelcome welcome = new(
            _environment, _clock, _night, _outboundSink, _codexLoader, _huntLoads,
            new EntryAnnouncement(_progressionService, () => this.LifecycleObserver, this.WorldId));
        LingerRefresh refresh = new(
            exploration, _commerce, _questEntry, _shrines, new LookChange(looks, _tables, _progressionService, _changes));

        return (
            new PlayerAdmissionService(_gate, looks, admission, arrival, joining, description, welcome),
            new PlayerResumeService(
                _gate, _linger, admission, new LingerReattach(_linger, _chunkWorld, _replication, _simulation), refresh, description,
                new PlayerReturn(_environment, _clock, _outboundSink, _codexSender)));
    }

    /// <summary>Gets who takes characters into this world.</summary>
    internal PlayerAdmissionService Admission => _admission;

    // The parts that only tick are made here; the rest the constructor already holds.
    private Hosting.WorldFeatures ComposeTick()
    {
        WorldBounds bounds = new(_players, _simulation, this.TileSize);
        Weather.LunarEventStep lunarEvents = new(
            _environment, _clock, this.TickRate, this.WorldKind == WorldKind.Overworld, _creatures, _entropy,
            new Weather.EnvironmentBroadcast(_players, _outbound));
        PlayerAttackStep playerAttacks = new(_players, _statusEffects, _actions);
        Rift.RiftPayoutStep riftPayouts = new(_traits, _riftPayouts, _players, _bagLocks, _changes, _chat, _outbound);
        Arenas.ArenaDispatch arenaDispatch = new(_arenas, _towerBests, _rift);
        DespawnStep despawns = new(_simulation, _lyingLoot, _actorsByNetworkId, _projectiles);
        Monsters.MonsterWatch monsterWatch = new(_creatures, _replication, this.TileSize, _players, _simulation);
        HealthRegeneration regeneration = new(_simulation, _clock, this.TickRate, _needs, _statusEffects, _needsStatuses);
        PlayerObservationStep observation = new(
            _players, _simulation,
            new PlayerExploration(_traits, _chunkWorld, _codex, _questGoals, _population, this.TileSize),
            new PlayerReport(_clock, _replication, _updates, _statusPulses, _oxygen, _stamina, _gear),
            regeneration, _lootPickup,
            new Progression.SkillTrainingPulse(_progressionService, _time, _clock, this.TickRate));
        CavernHazardStep cavernHazards = new(
            _traits, _clock, this.TileSize, _chunkWorld, _simulation,
            new CavernHazardStrike(_duels, _simulation, _survival, _statusEffects, _combat, _death, _clock));
        PlayerPreparationStep preparation = new(
            _players, _protection, _gear,
            new PlayerMovementStep(_simulation, _statusEffects, _survival, _boats, _mounts, _stamina, _needs),
            new PlayerRecovery(_enchanting, _simulation, _survival),
            cavernHazards, new QueuedPickupStep(_lootPickup, _acts, _simulation));

        return new Hosting.WorldFeatures
        {
            Clock = _clock,
            Outbound = _outbound,
            OutboundSink = _outboundSink,
            Players = _players,
            Simulation = _simulation,
            Bounds = bounds,
            MoveInputs = _moveInputs,
            Commands = _commands,
            CommandExecutor = _commandExecutor,
            Trade = _trade,
            Wanderer = _wanderer,
            Seasons = _seasons,
            LuckyWheel = _luckyWheel,
            Furnaces = _furnaces,
            FurnaceRound = _furnaceRound,
            Chests = _chests,
            GuildVault = _guildVault,
            Auction = _auction,
            Mail = _mail,
            PlayerTrade = _playerTrade,
            Duels = _duels,
            Warfield = _warfield,
            Chat = _chat,
            Admin = _admin,
            Preparation = preparation,
            LunarEvents = lunarEvents,
            Weather = _weather,
            Night = _night,
            MonsterWatch = monsterWatch,
            VillagerRest = _villagerRest,
            StatusPulses = _statusPulses,
            Survival = _survival,
            Death = _death,
            Bouts = _bouts,
            Oxygen = _oxygen,
            MonsterSpawns = _monsterSpawns,
            MapStudy = _mapStudy,
            Hunts = _huntStep,
            Prizes = _prizeDrop,
            BaseDefence = _raidRound,
            WorldBoss = _worldBoss,
            Projectiles = _projectiles,
            ProjectileImpacts = _projectileImpacts,
            PlayerAttacks = playerAttacks,
            Pets = _petStep,
            Building = _building,
            Doors = _doors,
            Siege = _siege,
            Blows = _blows,
            Despawns = despawns,
            Fishing = _fishingLines,
            Tower = _tower,
            Rift = _rift,
            RiftPayouts = riftPayouts,
            PropRegrowth = _propRegrowth,
            Observation = observation,
            Shrines = _shrines,
            Linger = _linger,
            Replication = _replication,
            Power = _power,
            FastTravel = _fastTravel,
            LifecycleEvents = _lifecycleEvents,
            Arenas = _arenas,
            ArenaDispatch = arenaDispatch,
            Invitations = _invitations,
            Notices = _notices,
            TickRate = this.TickRate,
            HarvestSaves = _fields?.Pace,
            Presence = () => this.Presence,
            LifecycleObserver = () => this.LifecycleObserver,
        };
    }

    /// <summary>Gets the world zone identifier (ADR-050).</summary>
    public string WorldId { get; }

    /// <summary>Gets the ruleset classification of this world zone (ADR-050).</summary>
    public WorldKind WorldKind => _traits.Kind;

    /// <summary>Gets the terrain generator key (ADR-050).</summary>
    public string GeneratorKind => _traits.GeneratorKind;

    /// <summary>
    /// Switches the running server domains to tables rebuilt from a new config snapshot (ADR-014 hot reload, ADR-069).
    /// Runs under the world lock between ticks, so a tick sees either the old or the new tables, never a mix.
    /// </summary>
    public void ApplyGameData(WorldCatalogSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(snapshot.NeedsConfig);
        ArgumentNullException.ThrowIfNull(snapshot.FoodCatalog);
        lock (_gate)
        {
            _reload.ApplyLocked(snapshot);
        }
    }

    /// <summary>Gets the playable races the server validates looks against (ADR-042).</summary>
    public RaceCatalog Races
    {
        get
        {
            lock (_gate)
            {
                return _tables.Races;
            }
        }
    }

    /// <summary>Gets the prop regrowth rules the simulation currently runs on (ADR-040).</summary>
    internal PropRegrowthRules PropRegrowth
    {
        get
        {
            lock (_gate)
            {
                return _propRegrowth.Rules;
            }
        }
    }

    /// <summary>Gets trading with village traders (ADR-025).</summary>
    public IWorldTradeService Trade => _trade;

    /// <inheritdoc/>
    public IWorldSmeltingService Smelting => _furnaces;

    /// <inheritdoc/>
    public IWorldStorageService Storage => _chests;

    /// <summary>Gets the chest service itself, for tests that seed and inspect chests.</summary>
    internal ChestService Chests => _chests;

    /// <inheritdoc/>
    public IWorldPlayerTradeService PlayerTrade => _playerTrade;

    /// <inheritdoc/>
    public IWorldBountyService Bounties => _worldBounties;

    internal Task WaitForCodexHydrationAsync() => _codexLoader.WaitForPendingHydrationsAsync();

    /// <summary>Gets the status effect definitions the simulation currently runs on (ADR-029; immutable, swapped atomically).</summary>
    internal StatusEffectCatalog StatusEffects => _statusEffects.Catalog;

    /// <summary>Gets the progression tuning the simulation currently runs on (an immutable snapshot, swapped atomically).</summary>
    public ProgressionConfig Progression => _progressionService.Config;

    /// <summary>Gets the economy the simulation currently runs on.</summary>
    internal GameEconomy? Economy
    {
        get
        {
            lock (_gate)
            {
                return _tables.Economy;
            }
        }
    }

    /// <summary>Gets the item stat and recipe rules the simulation currently runs on.</summary>
    public ItemRules ItemRules
    {
        get
        {
            lock (_gate)
            {
                return _tables.ItemRules;
            }
        }
    }

    /// <summary>Gets the stamina tuning the simulation currently runs on (ADR-033).</summary>
    internal StaminaConfig StaminaConfig
    {
        get
        {
            lock (_gate)
            {
                return _stamina.Config;
            }
        }
    }

    /// <summary>Gets the needs tuning the simulation currently runs on.</summary>
    internal NeedsConfig NeedsConfig
    {
        get
        {
            lock (_gate)
            {
                return _needs.Config;
            }
        }
    }

    /// <summary>Gets the food catalog the simulation currently runs on.</summary>
    internal FoodCatalog FoodCatalog
    {
        get
        {
            lock (_gate)
            {
                return _needs.Food;
            }
        }
    }

    /// <inheritdoc/>
    public ulong WorldSeed { get; }

    /// <summary>Gets the world generator version.</summary>
    public static ushort GeneratorVersion => ProceduralWorldGenerator.GeneratorVersion;

    /// <summary>Gets the world generator (tests: villages are planned with the served <c>structures.json</c>).</summary>
    internal IWorldGenerator Generator => _generator;

    /// <summary>Gets the world's cave entrance resolver when present (shared across overworld and matching cavern zones).</summary>
    internal Carbon.Maps.Caverns.CaveEntranceResolver? CaveResolver => _generator.Caves;

    /// <summary>Gets the simulation, for tests that drive entities directly (kill and respawn guards).</summary>
    internal WorldSimulation Simulation => _simulation;

    /// <summary>Test seam: the creature systems, to start a monster attack directly.</summary>
    internal CreatureSystems Creatures => _creatures;

    /// <summary>Gets the streamed chunk world (tests read chunk deltas through it).</summary>
    internal ChunkWorld2D Chunks => _chunkWorld;

    /// <summary>Test seam: the furnaces (ADR-053).</summary>
    internal BurningFurnaces BurningFurnaces => _burningFurnaces;

    internal FurnaceWatchers FurnaceWatchers => _furnaceWatchers;

    internal FurnaceHand FurnaceHand => _furnaceHand;

    internal FurnaceRebuild FurnaceRebuild => _furnaceRebuild;

    internal FurnaceRound FurnaceRound => _furnaceRound;

    /// <summary>Test seam: player-to-player trade (ADR-059).</summary>
    internal PlayerTradeService PlayerTrades => _playerTrade;

    /// <summary>Gets the requests and running trades (test seam).</summary>
    internal PlayerTradeTable TradeTable => _tradeTable;

    /// <summary>Gets the invitations and running duels (test seam).</summary>
    internal Duels.DuelTable DuelTable => _duelTable;

    /// <summary>Test seam: the wandering trader (ADR-089).</summary>
    internal WanderingTraderService Wanderer => _wanderer;

    internal ProjectileService Projectiles => _projectiles;

    internal StatusEffectService StatusRules => _statusEffects;

    /// <summary>Gets or sets the chat system-line API that mirrors trade requests in chat (ADR-058 D9, ADR-059 D10).</summary>
    public Carbon.Abstractions.Chat.ISystemNoticeService? Notices
    {
        get => _notices.Service;
        set => _notices.Service = value;
    }

    /// <summary>Gets or sets the chat block lists; without them nobody blocks anybody.</summary>
    public Carbon.Abstractions.Chat.IChatBlockList? BlockList { get; set; }

    /// <summary>Test seam: the players in this world.</summary>
    internal PlayerRegistry Players => _players;

    /// <summary>Test seam: death and respawn (ADR-031).</summary>
    internal Death.PlayerDeathService Death => _death;

    /// <summary>Test seam: what monsters forget when a player falls.</summary>
    internal MonsterAggro Aggro => _aggro;

    /// <inheritdoc/>
    public float TileSize { get; }

    /// <summary>Gets the macro terrain noise frequency.</summary>
    public float Frequency { get; }

    /// <inheritdoc/>
    public ushort TickRate { get; }

    /// <inheritdoc/>
    public ulong CurrentTick
    {
        get
        {
            lock (_gate)
            {
                return _clock.CurrentTick;
            }
        }
    }

    internal bool IsLockHeldByCurrentThread => _gate.IsHeldByCurrentThread;

    /// <summary>Test seam: whether the connected player has an attack queued for the next tick.</summary>
    internal bool HasPendingAttackForConnection(ulong connectionId)
    {
        lock (_gate)
        {
            return _players.TryGetByConnection(connectionId, out PlayerState? state) && state.HasPendingAttack;
        }
    }

    /// <inheritdoc/>
    public Vector2 DefaultSpawnWorldPosition => _chunkWorld.SpawnWorldPosition;

    /// <summary>The store this world's chunk rows come from.</summary>
    internal IChunkDeltaStore ChunkDeltaStore => _chunkDeltaStore;

    /// <summary>Hydrates persisted chunk deltas and trader state from storage into the world before accepting players.</summary>
    public async Task InitializeFromStoreAsync(CancellationToken ct = default) =>
        await this.InitializeFromStoreAsync(await _chunkDeltaStore.LoadAllAsync(ct).ConfigureAwait(false), ct).ConfigureAwait(false);

    /// <summary>The same, from chunk rows already read, which several worlds share.</summary>
    internal async Task InitializeFromStoreAsync(IReadOnlyList<ChunkDeltaRecord> deltas, CancellationToken ct)
    {
        IReadOnlyList<TraderStockRecord> sales = await _traderSales.ReadAsync(ct).ConfigureAwait(false);
        IReadOnlyList<FarmPlotRecord> plots = _fields is null ? [] : await _fields.Import.ReadAsync(this.WorldId, ct).ConfigureAwait(false);
        lock (_gate)
        {
            _traderSales.ImportLocked(sales);
            int otherGenerator = 0;
            for (int i = 0; i < deltas.Count; i++)
            {
                if (!string.Equals(deltas[i].WorldId, this.WorldId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                ChunkDelta domainDelta;
                try
                {
                    domainDelta = ChunkDelta.Deserialize(deltas[i].Payload, _clock.CurrentTick, _chunkWorld.Generator.Structures);
                }
                catch (FormatException ex)
                {
                    // An unreadable row is dropped, so the chunk comes back from its baseline (ADR-119). Boot never fails on a stored row.
                    if (_logger.IsEnabled(LogLevel.Warning))
                    {
                        _logger.LogWarning(
                            "Dropped the stored delta of chunk ({ChunkX}, {ChunkY}): {Reason}",
                            deltas[i].ChunkX,
                            deltas[i].ChunkY,
                            ex.Message);
                    }

                    continue;
                }

                if (domainDelta.Buildings.LeftOutStructureCount > 0 && _logger.IsEnabled(LogLevel.Warning))
                {
                    _logger.LogWarning(
                        "Left out {Count} stored structures of chunk ({ChunkX}, {ChunkY}): structures.json does not know their kind.",
                        domainDelta.Buildings.LeftOutStructureCount,
                        deltas[i].ChunkX,
                        deltas[i].ChunkY);
                }

                if (!_chunkWorld.ImportDelta(domainDelta))
                {
                    otherGenerator++;
                }
            }

            if (otherGenerator > 0 && _logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning(
                    "Skipped {Count} stored chunk deltas of world {WorldId}: another generator version made them, so those chunks grow from the seed.",
                    otherGenerator,
                    this.WorldId);
            }

            Vector2 originSpawn = _chunkWorld.SpawnWorldPosition;
            _chunkWorld.UpdateAroundPosition(originSpawn, chunkRadius: StreamChunkRadius, evictionRadius: 8);
            _population.PopulateAround(originSpawn);

            // ADR-096 D8: a restart cancels battles; what broke is built again before the furnaces are counted.
            List<(int X, int Y)> rebuilt = _raidRecovery.CancelSavedLocked();
            _fields?.Import.Import(plots, rebuilt);

            // ADR-053: furnaces that were smelting when the world was saved carry on.
            _furnaceRebuild.RebuildLocked();
            _chests.RebuildLocked();
            _doors.CloseAutoOpenedLocked();

            // Last: who is watered takes the plots, the sprinklers built again and the rights, which the host loaded before this.
            _fields?.Import.RestoreSprinklers();
        }
    }

    /// <inheritdoc/>
    public byte GetZoneTier(float positionX, float positionY) =>
        WorldProgression.GetZoneTier(
            this.WorldSeed,
            (int)MathF.Floor(positionX / this.TileSize),
            (int)MathF.Floor(positionY / this.TileSize));

    /// <summary>Gets the doors a stopping server closes.</summary>
    internal ShutdownDoors Doors => _shutdownDoors;

    /// <summary>Gets how many character saves are queued and not yet written.</summary>
    internal int PendingSaveCount
    {
        get
        {
            lock (_gate)
            {
                return _persistence.PendingCount;
            }
        }
    }

    /// <summary>Test seam: the order of this world's tick.</summary>
    internal Hosting.WorldTickOrder TickOrder => _tick;

    /// <inheritdoc/>
    public void StepFixedTick()
    {
        lock (_gate)
        {
            _tick.RunLocked();
        }

        _tick.RunUnlocked();
    }

    /// <inheritdoc/>
    public long GetCharacterSaveStamp(Guid characterId) => _characterWrites.FinishedCount(characterId);

    /// <inheritdoc/>
    public EnterWorldOutcome TryEnterWorld(ulong connectionId, CharacterRecord character, CharacterLook? look = null, long? saveStamp = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        return ResumeOrRefuse([this], connectionId, character, look, out _)
            ?? _admission.Admit(connectionId, character, look, unsaved: false);
    }

    /// <summary>
    /// The entry rule of ADR-124 D6, for one world and for all of them: a lingering character is taken over, another
    /// character of its account is refused with <see cref="OpStatus.Conflict"/>, and <see langword="null"/> says to
    /// enter as usual.
    /// </summary>
    internal static EnterWorldOutcome? ResumeOrRefuse(
        IReadOnlyList<AuthoritativeWorld> worlds,
        ulong connectionId,
        CharacterRecord character,
        CharacterLook? look,
        out AuthoritativeWorld? resumedIn)
    {
        for (int i = 0; i < worlds.Count; i++)
        {
            if (worlds[i]._resume.TryResume(connectionId, character.Id, look) is { } resumed)
            {
                resumedIn = worlds[i];
                return resumed;
            }
        }

        resumedIn = null;
        for (int i = 0; i < worlds.Count; i++)
        {
            lock (worlds[i]._gate)
            {
                if (worlds[i]._linger.HoldsAnother(character.AccountId, character.Id))
                {
                    return new EnterWorldOutcome(OpStatus.Conflict, 0, 0, 0, 0, 0, 0, 0, 0, 0);
                }
            }
        }

        return null;
    }

    /// <summary>Gets whether the connection's player plays another character and would linger if they left now.</summary>
    internal bool WouldLingerOnSwitch(ulong connectionId, Guid characterId)
    {
        lock (_gate)
        {
            return _players.TryGetByConnection(connectionId, out PlayerState? state) &&
                state.SourceCharacter.Id != characterId && _linger.WouldStay(state);
        }
    }

    /// <summary>The account was kicked or banned (ADR-124 D8).</summary>
    public void ExpelAccount(Guid accountId)
    {
        lock (_gate)
        {
            _linger.ExpelLocked(accountId);
        }
    }

    /// <summary>
    /// Ends every session of the character in this world and returns their connections. Its state stays pending here.
    /// </summary>
    internal List<ulong> EndSessionsOf(Guid characterId)
    {
        lock (_gate)
        {
            List<ulong> connections = [];
            foreach (KeyValuePair<ulong, PlayerState> pair in _players)
            {
                if (pair.Value.SourceCharacter.Id == characterId)
                {
                    connections.Add(pair.Key);
                }
            }

            foreach (ulong connectionId in connections)
            {
                _ = _departure.RemoveLocked(connectionId);
            }

            return connections;
        }
    }

    /// <summary>Gets whether a commit holds the character's saves here.</summary>
    internal bool IsSaveHeld(Guid characterId)
    {
        lock (_gate)
        {
            return _persistence.IsHeld(characterId);
        }
    }

    /// <summary>The character's newest state now lives in another world: this one stops writing it.</summary>
    internal void HandOn(Guid characterId)
    {
        lock (_gate)
        {
            if (_record.TryGetPendingLocked(_players.Values, characterId, out CharacterRecord? pending))
            {
                _record.HandOnLocked(characterId, pending);
            }
        }
    }

    /// <inheritdoc/>
    public bool LeaveWorld(ulong connectionId)
    {
        lock (_gate)
        {
            return _linger.TryStayLocked(connectionId) || _departure.RemoveLocked(connectionId);
        }
    }

    /// <inheritdoc/>
    public bool IsAccountOnline(Guid accountId)
    {
        if (accountId == Guid.Empty)
        {
            return false;
        }

        lock (_gate)
        {
            foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
            {
                // A lingering player is not online: the account signs in again and takes it over (ADR-124 D6).
                if (kvp.Value.SourceCharacter.AccountId == accountId && !kvp.Value.IsLingering)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Resolves the active session bound to a transport connection.</summary>
    internal bool TryGetSessionByConnection(ulong connectionId, out ConnectedPlayerSession? session)
    {
        lock (_gate)
        {
            if (_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                session = state.Session;
                return true;
            }

            session = null;
            return false;
        }
    }

    /// <inheritdoc/>
    public void RefreshPlayerVisibility(ulong connectionId)
    {
        lock (_gate)
        {
            // The client knows the world now: what belongs to the visit is told after that (ADR-138).
            if (_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                _replication.Track(connectionId);
                if (!state.KnowsWorld)
                {
                    state.KnowsWorld = true;
                    _seasons.ShowLocked(state, _clock.CurrentTick);
                    _hunts.ShowLocked(state);
                }
            }
        }
    }

    /// <inheritdoc/>
    public bool TryGetPendingCharacterSnapshot(Guid characterId, out CharacterRecord? character)
    {
        lock (_gate)
        {
            return _persistence.TryGetPending(_players.Values, characterId, out character);
        }
    }

    /// <inheritdoc/>
    public void EnqueueMoveInput(ulong connectionId, uint clientTick, Vector2 direction, bool sprint, bool jump = false)
    {
        if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y))
        {
            return;
        }

        _moveInputs.Enqueue(connectionId, clientTick, direction, sprint, jump);
    }

    /// <inheritdoc/>
    public OpStatus EnqueueAttackInput(ulong connectionId, ulong targetNetworkId, Vector2 aimWorldPosition, byte abilitySlot)
    {
        if (!float.IsFinite(aimWorldPosition.X) || !float.IsFinite(aimWorldPosition.Y))
        {
            return OpStatus.Invalid;
        }

        // The battlefield is closed to building and harvesting like a town, and open to the war's own blows (ADR-097).
        bool safeZone = _traits.IsSafeZone && !_traits.IsWar;
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead ||
                (safeZone && !_seasons.IsHoldingFireworkLocked(state, abilitySlot)))
            {
                return OpStatus.Forbidden;
            }

            state.PendingAttackFireworkOnly = safeZone;
            state.HasPendingAttack = true;
            state.HeldAttackSlot = -1;
            state.PendingAttackTargetId = targetNetworkId;
            state.PendingAttackAim = aimWorldPosition;
            state.PendingAttackAbility = abilitySlot;
            return OpStatus.Ok;
        }
    }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitAllocateCharacterPointAsync(ulong connectionId, PointAllocationKind kind, ushort targetId, ushort amount = 1) =>
        _commands.SubmitAsync(WorldCommandKind.AllocateCharacterPoint, connectionId, (ushort)kind, targetId, amount);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSkillTrainingAsync(ulong connectionId, ulong npcNetworkId, ushort skillId, Carbon.Contracts.Entities.SkillTrainingOp operation) =>
        _commands.SubmitEntityCommandAsync(WorldCommandKind.SkillTraining, connectionId, npcNetworkId, skillId, (ushort)operation);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitEquipSkillAsync(ulong connectionId, byte slotIndex, ushort skillId) =>
        _commands.SubmitAsync(WorldCommandKind.EquipSkillSlot, connectionId, slotIndex, skillId, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCharacterRespecAsync(ulong connectionId) =>
        _commands.SubmitAsync(WorldCommandKind.CharacterRespec, connectionId, 0);

    /// <summary>
    /// Allocates potential points to an attribute. Synchronous form used by the tick and tests; handlers use
    /// <see cref="SubmitAllocateCharacterPointAsync"/> (ADR-017).
    /// </summary>
    public OpStatus TryAllocateCharacterPoint(ulong connectionId, PointAllocationKind kind, ushort targetId, ushort amount = 1)
    {
        int requested = Math.Clamp((int)amount, 1, 1000);

        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !_simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            OpStatus allocStatus = kind switch
            {
                PointAllocationKind.Attribute => _progressionService.TryAllocateAttribute(state, (PrimaryAttributeId)targetId, (ushort)requested),
                PointAllocationKind.Skill => _progressionService.TryAllocateSkill(state, targetId, requested),
                _ => OpStatus.Invalid,
            };
            if (allocStatus != OpStatus.Ok)
            {
                return allocStatus;
            }

            _updates.StageStats(state, leveledUp: false);
        }

        return OpStatus.Ok;
    }

    /// <summary>
    /// Resets all 9 allocated primary attributes to <c>0</c> and refunds 100% of spent Potential (<c>TN</c>) by
    /// consuming one <c>ResetsAttributes</c> consumable from the backpack (free in Creative Mode; ADR-081).
    /// Synchronous form used by the tick and tests; handlers use <see cref="SubmitCharacterRespecAsync"/>.
    /// </summary>
    public OpStatus TryCharacterRespec(ulong connectionId)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !_simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            if (state.Progression.GetTotalSpentAttributePoints() == 0)
            {
                return OpStatus.Conflict;
            }

            ushort elixirSlot = ushort.MaxValue;
            uint elixirItemId = 0U;
            if (!state.IsCreative)
            {
                int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
                ushort held = state.Session.SelectedHotbarSlot;
                if (held < bagLimit && IsRespecElixirSlot(state.Inventory.GetSlot(held), out uint heldItemId))
                {
                    elixirSlot = held;
                    elixirItemId = heldItemId;
                }
                else
                {
                    for (ushort i = 0; i < bagLimit; i++)
                    {
                        if (IsRespecElixirSlot(state.Inventory.GetSlot(i), out uint candidateId))
                        {
                            elixirSlot = i;
                            elixirItemId = candidateId;
                            break;
                        }
                    }
                }

                if (elixirSlot == ushort.MaxValue)
                {
                    return OpStatus.NotFound;
                }
            }

            OpStatus resetStatus = _progressionService.TryResetAttributes(state, out _);
            if (resetStatus != OpStatus.Ok)
            {
                return resetStatus;
            }

            if (!state.IsCreative)
            {
                _ = state.Inventory.TryConsumeOne(elixirSlot, out ItemSlot updatedSlot);
                _codex.RecordItemDiscoveredLocked(state, elixirItemId);
                _changes.MarkDirty(state, inventoryChanged: true);
                _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, elixirSlot, updatedSlot));
            }

            if (_simulation.Entities.HasTransform(state.Entity))
            {
                Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
                _updates.StageEquipment(state, pos);
                _combat.QueueSkillCast(pos, Vector2.UnitX, state.Session.PlayerNetworkId, (byte)SkillCatalog.VitalSurgeId);
            }

            _updates.StageStats(state, leveledUp: false);
        }

        return OpStatus.Ok;

        bool IsRespecElixirSlot(in ItemSlot slot, out uint itemId)
        {
            itemId = slot.ItemId;
            return !slot.IsEmpty &&
                   slot.Quantity > 0 &&
                   _tables.ItemRules.Items.TryGet(slot.ItemId, out ItemArchetype? def) &&
                   def.ResetsAttributes;
        }
    }

    /// <summary>
    /// Starts, skips with Diamonds, or cancels timed skill training at a Skill Master NPC (ADR-080).
    /// </summary>
    public OpStatus TrySkillTraining(ulong connectionId, ulong npcNetworkId, ushort skillId, Carbon.Contracts.Entities.SkillTrainingOp operation)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !_simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            if (operation == Carbon.Contracts.Entities.SkillTrainingOp.Start || npcNetworkId != 0UL)
            {
                if (!_actorsByNetworkId.TryGetValue(npcNetworkId, out NpcActorProfile npcMeta) ||
                    npcMeta.Kind != EntityKind.Npc ||
                    (_npcs.GetSpec(npcMeta.ArchetypeId).Capabilities & NpcCapabilities.SkillMaster) == 0)
                {
                    return OpStatus.Invalid;
                }

                if (!_simulation.TryGetEntityByNetworkId(npcNetworkId, out Entity npcEntity) ||
                    !_simulation.Entities.HasTransform(state.Entity) ||
                    !_simulation.Entities.HasTransform(npcEntity) ||
                    Vector2.DistanceSquared(
                        _simulation.Entities.GetTransform(state.Entity).Position,
                        _simulation.Entities.GetTransform(npcEntity).Position) > EconomyService.VendorRangeSq)
                {
                    return OpStatus.Forbidden;
                }
            }

            long utcNowMs = _time.GetUtcNow().ToUnixTimeMilliseconds();
            OpStatus opStatus = operation switch
            {
                Carbon.Contracts.Entities.SkillTrainingOp.Start => _progressionService.TryStartSkillTraining(state, skillId, utcNowMs),
                Carbon.Contracts.Entities.SkillTrainingOp.SkipWithDiamonds => _progressionService.TrySkipSkillTraining(state, utcNowMs),
                Carbon.Contracts.Entities.SkillTrainingOp.Cancel => _progressionService.TryCancelSkillTraining(state),
                _ => OpStatus.Invalid,
            };
            if (opStatus != OpStatus.Ok)
            {
                return opStatus;
            }

            _updates.StageStats(state, leveledUp: false);
        }

        return OpStatus.Ok;
    }

    /// <summary>
    /// Assigns or clears an active skill bar slot (<c>0..8</c>); runs on the world tick (ADR-048).
    /// </summary>
    public OpStatus TryEquipSkillSlot(ulong connectionId, byte slotIndex, ushort skillId)
    {
        if (slotIndex >= CharacterProgressionState.MaxEquippedSkillSlots)
        {
            return OpStatus.Invalid;
        }

        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !_simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            OpStatus equipStatus = _progressionService.TryEquipSkill(state, slotIndex, skillId);
            if (equipStatus != OpStatus.Ok)
            {
                return equipStatus;
            }

            _updates.StageStats(state, leveledUp: false);
        }

        return OpStatus.Ok;
    }

    /// <summary>Captures a fresh character snapshot, removes the player from this world, and reports their departure coordinates (ADR-050).</summary>
    public bool TrySnapshotAndLeaveForTransfer(
        ulong connectionId,
        out CharacterRecord? snapshot,
        out float leaveX,
        out float leaveY,
        bool cancelDuel = false,
        bool refuseDead = false)
    {
        lock (_gate)
        {
            bool left = _transferExit.TryLeaveLocked(connectionId, out snapshot, out Vector2 position, cancelDuel, refuseDead);
            leaveX = position.X;
            leaveY = position.Y;
            return left;
        }
    }

    /// <summary>Flags the player bound to <paramref name="connectionId"/> dirty so an immediate cross-world transfer flush persists their new zone (ADR-050, ADR-076).</summary>
    public void MarkPlayerDirtyForTransfer(ulong connectionId)
    {
        lock (_gate)
        {
            if (_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                _changes.MarkDirty(state, inventoryChanged: false);
            }
        }
    }

    /// <summary>
    /// Flushes only the transferred character record and any dirty bounty progress for that character (ADR-050, ADR-077),
    /// avoiding a full-world persistence flush on zone transitions.
    /// </summary>
    internal async Task FlushTransferredPlayerAsync(CharacterRecord transferredRecord, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transferredRecord);

        // Before the first await: a save that fails must leave the record to be retried with the plots.
        lock (_gate)
        {
            _owed.HoldTransfer(transferredRecord);
        }

        await _huntFlush.FlushAsync(ct).ConfigureAwait(false);
        await _rift.SaveRiftProgressAsync(ct).ConfigureAwait(false); // Before the wallet it paid into.
        await _saves.SaveTransferredAsync(transferredRecord, ct).ConfigureAwait(false);
        await _worldBounties.FlushCharacterDirtyAsync(transferredRecord.Id, ct).ConfigureAwait(false);
        await _codexSaver.FlushCharacterDirtyAsync(transferredRecord.Id, ct).ConfigureAwait(false);
    }

    /// <summary>Checks whether <paramref name="tileX"/>, <paramref name="tileY"/> is a valid cave portal in this world.</summary>
    public bool TryResolveCavePortalAt(int tileX, int tileY, out Carbon.Maps.Caverns.CaveEntranceSite site)
    {
        if (_generator.Caves is { } caves)
        {
            (int cx, int cy) = Carbon.Maps.Caverns.CaveEntranceResolver.CellOfTile(tileX, tileY);
            Carbon.Maps.Caverns.CaveEntranceSite candidate = caves.GetCell(cx, cy);
            if (candidate.Exists && candidate.TileX == tileX && candidate.TileY == tileY)
            {
                site = candidate;
                return true;
            }
        }

        site = default;
        return false;
    }

    /// <summary>Finds the nearest cave entrance/exit site in this world within 8 cells of <paramref name="fromTileX"/>, <paramref name="fromTileY"/>.</summary>
    internal bool TryFindNearestCaveSite(int fromTileX, int fromTileY, out Carbon.Maps.Caverns.CaveEntranceSite site)
    {
        if (_generator.Caves is { } caves)
        {
            return caves.TryFindNearest(fromTileX, fromTileY, maxCellRadius: 8, out site);
        }

        site = default;
        return false;
    }

    /// <summary>Checks whether the player bound to <paramref name="connectionId"/> stands within reach of a cave mouth at <paramref name="tileX"/>, <paramref name="tileY"/>.</summary>
    public bool IsNearPortalTile(ulong connectionId, int tileX, int tileY)
    {
        lock (_gate)
        {
            return _players.TryGetByConnection(connectionId, out PlayerState? state) &&
                InteractionReach.Of(StructureKind.CaveEntrance).Covers(
                    _simulation.Entities.GetTransform(state.Entity).Position, this.TileSize, tileX, tileY);
        }
    }

    /// <inheritdoc/>
    public ValueTask<WorldTransferOutcome> SubmitPortalInteractAsync(
        ulong connectionId,
        string targetWorldId,
        int portalTileX,
        int portalTileY) =>
        ValueTask.FromResult(WorldTransferOutcome.Failed(OpStatus.NotFound));

    /// <inheritdoc/>
    public async ValueTask<WaystoneListOutcome> SubmitWaystoneCommandAsync(
        ulong connectionId,
        Carbon.Contracts.Maps.WaystoneCommandKind kind,
        int tileX,
        int tileY,
        string name)
    {
        if (kind == Carbon.Contracts.Maps.WaystoneCommandKind.Rename)
        {
            WorldMutationOutcome renamed = await this.SubmitWaystoneRenameAsync(connectionId, tileX, tileY, name).ConfigureAwait(false);
            if (renamed.Status != OpStatus.Ok)
            {
                return WaystoneListOutcome.Failed(renamed.Status);
            }
        }

        AuthoritativeWorld[] alone = [this];
        return FastTravel.WaystoneLists.Build(this, alone, this, connectionId, tileX, tileY);
    }

    /// <inheritdoc/>
    public void FailPendingCommands()
    {
        _commands.FailAll(OpStatus.Conflict);
        _trade.FailPendingCommands();
        _furnaces.FailPendingCommands();
        _chests.FailPendingCommands();
        lock (_gate)
        {
            _guildVault.Commits.CloseLocked();
            _auction.Commits.CloseLocked();
            _mail.Commits.CloseLocked();
        }

        _playerTrade.FailPendingCommands();
        _duels.FailPendingCommands();
        this.War?.Inbox.FailPendingCommands();
        lock (_gate)
        {
            // No more ticks: end duels so the final flush saves restored players, and let the lingering leave.
            _duels.CancelAllLocked();
            _linger.CloseLocked();
        }

        _luckyWheel.FailPending();
        _tower.FailPendingTowerPayments();
        _chat.FailNearbyLookups();
        _admin.FailPending();
    }

    /// <inheritdoc/>
    public bool StopBackgroundBuilds(TimeSpan timeout) =>
        (_generator as ProceduralWorldGenerator)?.StopBackgroundBuilds(timeout) ?? true;

    // Reads the tuning on every call: a hot reload replaces it.
    private int StageOf(ulong power) => _progressionService.Config.GetEquivalentStage(power);

    // A chest or furnace move on its own starts no save: it only waits to be saved with its other side.
    private void OnBagExchangedWithChunkLocked(PlayerState state)
    {
        _changes.MarkDirty(state, inventoryChanged: true);
        _persistence.MarkExchanged(state.SourceCharacter.Id);
    }

    /// <summary>Gets the monster archetype of <paramref name="networkId"/> (0 when it is not a monster or NPC).</summary>
    private ushort ResolveMonsterArchetypeLocked(ulong networkId) =>
        _actorsByNetworkId.TryGetValue(networkId, out NpcActorProfile meta) ? meta.ArchetypeId : (ushort)0;

    private static Dictionary<string, ushort> BuildArchetypeByMonsterId(MonsterCatalog catalog)
    {
        Dictionary<string, ushort> map = new(StringComparer.Ordinal);
        foreach (MonsterDefinition def in catalog.Definitions)
        {
            map[def.Id] = def.ArchetypeId;
        }

        return map;
    }

    /// <summary>After a player-to-player swap (ADR-059): the held item may have changed, so stats and look follow, and the character is saved.</summary>
    private void OnPlayerTradedLocked(PlayerState state)
    {
        _progressionService.RecomputeDerivedStats(state);
        _changes.MarkDirty(state, inventoryChanged: true);
        _persistence.MarkTraded(state.SourceCharacter.Id);
        _updates.StageStats(state, leveledUp: false);
        _achievementRecorder.OnAchievementDeedLocked(state, AchievementDeed.TradeCompleted);
        if (_simulation.Entities.HasTransform(state.Entity))
        {
            _updates.StageEquipment(state, _simulation.Entities.GetTransform(state.Entity).Position);
        }
    }

    /// <inheritdoc/>
    public bool IsBagFrozen(ulong connectionId) => _bagLocks.IsBagFrozen(connectionId);

    /// <inheritdoc cref="BagLocks.IsBagLocked"/>
    public bool IsBagLocked(ulong connectionId) => _bagLocks.IsBagLocked(connectionId);

    // Debug overrides (folded from AuthoritativeWorld.DebugOverrides.cs):
    // Developer-only overrides for the screenshot review tool: a forced spawn tile and a start hour. They come
    // from the host configuration (Debug builds only), never from a client packet.

    /// <summary>Gets the forced debug spawn position, if a debug override set one.</summary>
    internal Vector2? DebugSpawnPosition
    {
        get
        {
            lock (_gate)
            {
                return _debugArrival.SpawnPosition;
            }
        }
    }

    /// <summary>
    /// Applies developer-only overrides: resolves the debug spawn tile (explicit tile, else the nearest
    /// representative tile of a biome, else the world spawn, plus an offset) and winds the world clock to a
    /// start hour. Call once at boot, before players connect.
    /// </summary>
    /// <param name="overrides">The overrides read from the host configuration.</param>
    /// <returns>A one-line description of what was applied, for the boot log.</returns>
    /// <exception cref="ArgumentException">The biome name is unknown or no tile of it was found.</exception>
    public string ApplyDebugOverrides(WorldDebugOverrides overrides)
    {
        ArgumentNullException.ThrowIfNull(overrides);
        if (!overrides.IsActive)
        {
            return "none";
        }

        lock (_gate)
        {
            (int spawnX, int spawnY) = _chunkWorld.SpawnTile;
            bool movesSpawn = false;
            if (_generator is ProceduralWorldGenerator procGen)
            {
                (spawnX, spawnY) = DebugSpawnResolver.Resolve(procGen, _chunkWorld.SpawnTile, overrides, out movesSpawn);
                if (movesSpawn)
                {
                    _debugArrival.SpawnPosition = new Vector2((spawnX + 0.5f) * this.TileSize, (spawnY + 0.5f) * this.TileSize);
                }
            }
            else if (overrides.SpawnTile is (int tileX, int tileY))
            {
                // A hand-crafted hub (Skyhaven, ADR-050) has no biomes or villages to search, but an exact tile still works.
                (spawnX, spawnY) = (tileX, tileY);
                movesSpawn = true;
                _debugArrival.SpawnPosition = new Vector2((spawnX + 0.5f) * this.TileSize, (spawnY + 0.5f) * this.TileSize);
            }

            _debugArrival.StartLevel = overrides.StartLevel ?? 0;
            _debugArrival.StatusEffects = overrides.StatusEffects;
            if (overrides.StartHour is float hour)
            {
                // The clock is a pure function of the tick (WorldProgression), so the start hour is a tick offset.
                float hoursAhead = (((hour - WorldProgression.DefaultStartHour) % 24f) + 24f) % 24f;
                double seconds = hoursAhead / 24.0 * WorldProgression.DefaultDayLengthSeconds;
                _clock.WindTo((ulong)Math.Round(seconds * this.TickRate));
            }

            int staged = (overrides.UseTreeStages ? _propRegrowth.StageTreesAroundLocked(spawnX, spawnY) : 0) +
                (overrides.UsePlantedGrove ? _propRegrowth.PlantGroveLocked(spawnX, spawnY) : 0);
            if (overrides.UseFurnace)
            {
                this.PlaceDebugFurnaceLocked(spawnX, spawnY);
            }

            if (overrides.UseFarmField)
            {
                _fields?.Debug.Plant(spawnX, spawnY);
            }

            if (overrides.UseMeeting)
            {
                DebugMeeting.Stage(_villagerSpawner, spawnX, spawnY);
            }

            if (Carbon.Economy.Seasons.SeasonCodes.TryParse(overrides.Season, out Carbon.Contracts.Common.SeasonKind forced))
            {
                _seasons.Switch.Force(forced);
            }

            string spawnText = movesSpawn ? $"{spawnX},{spawnY}" : "default";
            string hourText = overrides.StartHour?.ToString("0.##", CultureInfo.InvariantCulture) ?? "default";
            return $"spawn={spawnText}, startHour={hourText}, startLevel={overrides.StartLevel?.ToString(CultureInfo.InvariantCulture) ?? "default"}, treeStages={staged}";
        }
    }

    /// <summary>
    /// Debug screenshots (<c>CARBON_DEBUG_FURNACE</c>, ADR-053): a furnace two tiles east of the spawn with copper ore, coal
    /// and two finished ingots, burning from the first tick.
    /// </summary>
    private void PlaceDebugFurnaceLocked(int spawnX, int spawnY)
    {
        int x = spawnX + 2;
        int y = spawnY;
        _chunkWorld.Buildings.ForcePlaceStructure(x, y, StructureKind.Furnace);
        ItemCatalog items = _tables.ItemRules.ItemCatalog;
        if (!_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta) || delta is null ||
            !items.TryGetByCode("copper_ore", out ItemCatalogEntry? ore) ||
            !items.TryGetByCode("coal", out ItemCatalogEntry? coal) ||
            !items.TryGetByCode("copper_ingot", out ItemCatalogEntry? ingot))
        {
            return;
        }

        FurnaceState loaded = new()
        {
            InputItemId = (ushort)ore.Id,
            InputCount = 12,
            FuelItemId = (ushort)coal.Id,
            FuelCount = 3,
            OutputItemId = (ushort)ingot.Id,
            OutputCount = 2,
        };
        delta.Contents.SetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), in loaded);
        _furnaceRebuild.RebuildLocked();
    }

    private (IWorldGenerator Generator, ChunkWorld2D ChunkWorld) InitializeGeneratorAndWorld(
        StructureCatalog structures,
        Carbon.Maps.Caverns.CaveEntranceResolver? sharedCaves)
    {
        IWorldGenerator generator = WorldGeneratorFactory.Create(
            this.GeneratorKind,
            this.WorldSeed,
            this.Frequency,
            this.TileSize,
            structures,
            sharedCaves);
        ChunkWorld2D chunkWorld = new(generator, this.TileSize, this.Frequency);
        if (string.Equals(this.GeneratorKind, WorldGeneratorFactory.SkyhavenKind, StringComparison.OrdinalIgnoreCase))
        {
            SkyhavenLayout.MaterializeSkyhaven(chunkWorld, structures);
        }
        else if (this.WorldKind == WorldKind.Overworld)
        {
            SkyhavenLayout.MaterializeOverworldSpawnBalloon(chunkWorld, structures, chunkWorld.SpawnTile);
        }

        return (generator, chunkWorld);
    }

    private static FrozenDictionary<ushort, string> BuildMonsterIdByArchetype(MonsterCatalog catalog)
    {
        ReadOnlySpan<MonsterDefinition> defs = catalog.Definitions;
        if (defs.IsEmpty)
        {
            return FrozenDictionary<ushort, string>.Empty;
        }

        Dictionary<ushort, string> map = new(defs.Length);
        for (int i = 0; i < defs.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(defs[i].Id))
            {
                _ = map.TryAdd(defs[i].ArchetypeId, defs[i].Id);
            }
        }

        return map.Count == 0 ? FrozenDictionary<ushort, string>.Empty : map.ToFrozenDictionary();
    }
}
