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
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World;
using Carbon.Application.World.Pairs;
using Carbon.Application.World.Hosting;
using Carbon.Simulation.Networking;
using Carbon.Survival.Events;
using Carbon.Survival.Systems;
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
using Carbon.Contracts.Maps;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures;
using Carbon.Data.Registry;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Systems;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Props;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Maps.Settlements;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Progression.Actors;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Progression.Races;
using Carbon.Progression.Serialization;
using Carbon.Progression.Skills;
using Carbon.Simulation.ECS.Components;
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

    private const float DefaultEntityRadius = 7f;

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
    private readonly IWornGear _gear;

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

    private readonly PropHarvestService _props;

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

    private readonly PlayerRegistry _players = new();

    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId = new();

    private readonly GroundLootService _groundLoot;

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

    private readonly PlayerEntryService _playerEntry;

    // Reusable scratch buffers (zero per-tick heap allocations under steady state).
    // Outbound replication, staged under _gate during the tick and dispatched after it (OutboundTickBuffer).
    private readonly OutboundTickBuffer _outbound = new();

    private readonly AreaOfInterest _area;

    private readonly PlayerUpdateReplicator _updates;

    private readonly WorldEnvironmentState _environment = new();

    private readonly Entity[] _combatHitScratch = new Entity[32];

    private readonly WorldLifecycleEventBuffer _lifecycleEvents = new();

    private readonly System.Collections.Concurrent.ConcurrentQueue<PendingMoveInput> _pendingMoveInputs = new();

    private readonly record struct PendingMoveInput(ulong ConnectionId, uint ClientTick, Vector2 Direction, bool Sprint, bool Jump);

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
            dependencies.Economy?.ItemRules ?? ItemRules.LoadShippedDefaults(), dependencies.Economy, dependencies.Skills);

        StructureCatalog structures = dependencies.StructureCatalog;
        (_generator, _chunkWorld) = this.InitializeGeneratorAndWorld(structures, dependencies.SharedCaveResolver);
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
        _creatures = Monsters.MonsterSpawnService.Register(_simulation, creatureContent, _chunkWorld, _entropy, this.TileSize, WorldLayers.Monster, WorldLayers.Player, new ServerAttackEffects(this), () => _statusEffects!.Catalog);
        _simulation.RegisterSystem(new LootExpirationSystem());
        _aggro = new MonsterAggro(_simulation, WorldLayers.Monster);
        _groundLoot = new GroundLootService(
            _simulation,
            _tables,
            _ids,
            _clock,
            this.QueueLootSpawnRefreshLocked,
            _players.GetNetworkIdOfCharacter);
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
        _doors = new DoorService(_players, _simulation, _chunkWorld, _construction, _groundLoot, _flusher, _occupancy.IsFriendlyEntityOnTile, _occupancy.IsHostileNearDoor, this.TileSize);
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
        StatusSaveCodec savedStatuses = new(() => _statusEffects!.Catalog, this.TickRate);
        _statusEffects = new StatusEffectService(_simulation, this.TickRate, dependencies.StatusEffects, savedStatuses);
        _needsStatuses = new NeedsStatusEffects(_simulation, () => _statusEffects.Catalog);
        _monsterHits = new MonsterHitStatuses(_statusEffects, _creatureCatalog, _entropy);
        _persistence = new CharacterPersistenceService(_simulation, _needs, _statusEffects, savedStatuses, _time, characterWrites);
        _owed = new Persistence.OwedCharacters(dependencies.FarmPlots is null ? null : farmBook, _persistence, _players, _flusher);
        Hosting.Late<Quests.QuestService> questLog = new();
        Hosting.Late<Persistence.WorldSaveService> saves = new();
        _changes = new Persistence.CharacterChanges(_persistence, _codex, questLog);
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
            state => _changes.MarkDirty(state, inventoryChanged: true),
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
        _lootPickup = new GroundLootPickupService(
            _simulation,
            _groundLoot,
            _tables,
            _clock,
            _outbound,
            state => _changes.MarkDirty(state, inventoryChanged: true),
            _codex.RecordItemDiscoveredLocked,
            state => _bagLocks.IsBagLocked(state.Session.ConnectionId),
            this.ShareGoldLocked,
            this.MarkBagExchangedLocked);
        _commerce = new EconomyService(_entropy, this.TickRate, _tables, _clock, _groundLoot, _outbound);
        _progressionService = new CharacterProgressionService(_simulation, dependencies.Progression, _creatureCatalog, _tables,
            _clock, state => _changes.MarkDirty(state, inventoryChanged: false), _commerce.QueueWalletSync, _entropy);
        _enchantHooks = new EnchantStrikeHooks(_simulation, () => _statusEffects, _entropy, _clock, this.ResolveMonsterArchetypeLocked);
        _enchantHooks.Configure(_tables.ItemRules, BuildArchetypeByMonsterId(_creatureCatalog));
        _combat = new CombatService(_simulation, _chunkWorld, WorldLayers.Monster, _outbound, _area.CollectViewers,
            // The rewards are built further down, so these bind when they run.
            monster => _deaths!.Die(monster), _clock, _enchantHooks,
            (attacker, monster, damage, killed) =>
            {
                _deaths!.NoteHurt(attacker, monster);
                _rewards!.OnDamaged(attacker, monster, damage, killed);
            });
        _statsSnapshots = new PlayerStatsSnapshotBuilder(_simulation, _progressionService, _needs, _clock, this.TickRate, _tables);
        _chat = new WorldChat.WorldChatService(_players, _simulation, _outbound, _progressionService, _clock, _bagLocks);
        _updates = new PlayerUpdateReplicator(_outbound, _area, _statsSnapshots, _chat, _outboundSink, _tables, _clock);
        _power = new Progression.PowerAwardService(_simulation, _progressionService, _updates);
        _towerBests = new Tower.TowerBests(_gate, dependencies.TowerStore, _logger);
        // Only the rift world clears rifts, and it cannot without the progress it pays by.
        Rift.RiftLedger? riftLedger = _traits.IsRift || dependencies.RiftStore is not null
            ? new Rift.RiftLedger(dependencies.RiftStore ?? throw new ArgumentNullException(nameof(dependencies), "A rift world needs a rift store."))
            : null;
        QuestRules quests = QuestRules.Compile(
            dependencies.Quests, _creatureCatalog, _tables.ItemRules.ItemCatalog, _npcs);
        _storedBests = new Quests.StoredBests(_towerBests, riftLedger, _logger);
        _questService = new Quests.QuestService(
            _gate, _players, _simulation, _chunkWorld, _construction, _actorsByNetworkId, _outbound, _progressionService, _tables,
            _persistence, quests, _traits.IsRift, _clock, _bagLocks, _changes, _chat, _power, _updates, _storedBests);
        questLog.Set(_questService);

        _playerDeeds = new Deeds.PlayerDeeds(_achievementRecorder, _questService);
        _reach = new Construction.TileReach(_players, _simulation, _chunkWorld, _construction, _combat, this.TileSize);
        _propRegrowth = new PropRegrowthService(
            _gate, _players, _simulation, _chunkWorld, dependencies.PropRegrowth, this.TileSize, this.TickRate,
            _tables, _outbound, _flusher.MarkTileDirty, _area.AppendTileRecipients, _reach.IsWithinRange, _clock, _changes);
        PlayerActionHost actionHost = new(this);
        _gear = new WornGear(_progressionService, _simulation, _updates);
        _wear = new EquipmentWearService(_tables, _outbound, _changes, _gear);
        _boats = new Boats.BoatService(_simulation, _chunkWorld, _outbound, _tables, _wear);

        _mounts = new Mounts.MountService(
            _simulation, _chunkWorld, _statusEffects, _outbound, _tables, this.WorldKind, this.GeneratorKind, _wear, _chat);
        _vehicles = new PlayerVehicles(_boats, _mounts);
        _props = new PropHarvestService(
            _simulation,
            _chunkWorld,
            this.TileSize,
            _propRegrowth.PropRegrowDelayTicksLocked,
            () => _propRegrowth.Rules.Trees,
            _tables,
            this.TickRate,
            _entropy,
            _clock,
            _groundLoot,
            new StructureBlowService(_construction, _tables, _outbound),
            _outbound,
            _flusher.DirtyChunks,
            _area.AppendTileRecipients,
            _reach.IsInSight,
            _wear.WearActiveTool,
            (state, xp) =>
            {
                _power.Grant(state, xp);
                _changes.MarkDirty(state, inventoryChanged: false);
            })
        {
            Harvested = this.OnPropHarvestedLocked,
        };
        _projectiles = new ProjectileService(_simulation, _chunkWorld, WorldLayers.Monster, _ids, new ProjectileHits(this));

        _stamina = new StaminaService(_simulation, dependencies.Stamina, _outbound);
        _protection = new Players.PlayerProtection(_simulation, _statusEffects, this.TickRate, _clock);
        _linger = new Players.LingerService(
            _players, this, !_traits.IsArena && !_traits.IsWar, this.TickRate, _clock);
        _acts = new PlayerActs(
            _players,
            _simulation,
            _outbound,
            _clock,
            this.TileSize,
            this.TickRate,
            (networkId, knowers) => _replication!.CollectKnowers(networkId, knowers));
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
            _props,
            _inventory,
            _needs,
            _stamina,
            actionHost,
            _entropy,
            _wear,
            _gear,
            _acts,
            _statusEffects,
            () => _progressionService.Config);
        _oxygen = new OxygenService(_simulation, _chunkWorld, _statusEffects, _outbound, _boats.IsAboardLocked);
        _playerEntry = new PlayerEntryService(_simulation, _tables, _progressionService, _needs, _statusEffects, _inventory, _commerce);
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
        _burningFurnaces = new BurningFurnaces(_chunkWorld, this.ReplicateFurnaceLitLocked);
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
            (tx, ty) => _guildVault!.IsGuildChest(tx, ty))
        {
            Succeeded = command => _acts.TellCommand(in command),
        };
        _crypts = new CavernCryptCoordinator(
            this.RollCryptTreasureMapLocked,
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
            _simulation, _actorsByNetworkId, _ids, _npcs, _villagerRest, this.TileSize, new VillagerBody(DefaultEntityRadius, WorldLayers.Npc));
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
        _replication = new AoiReplicator(_simulation, _outbound, this.TileSize * 24f, DefaultEntityRadius, new SpawnIdentityLookup(_players, _actorsByNetworkId, _groundLoot, _projectiles, _tables, this.TickRate, _petIdentities.TryResolve).Resolve);
        _creatures.Spawner.ViewHalfExtent = _replication.ViewRadius + SpatialAoiTracker.DefaultExitMargin;

        // ADR-111: the features that are classes of their own.
        _luckyWheel = new LuckyWheel.LuckyWheelService(
            _gate, _players, _simulation, _actorsByNetworkId, _npcs, _tables, _entropy, _outbound, _outboundSink,
            _clock, _changes, _bagLocks, _updates);
        _worldBoss = new WorldBoss.WorldBossService(
            _gate, _players, _simulation, _chunkWorld, _actorsByNetworkId, _creatures, _creatureCatalog, _statusEffects,
            _progressionService, _construction.Catalog, _tables, _entropy, _groundLoot, _outbound, _time, _logger,
            this.WorldKind, _traits.IsArena, _traits.IsWar, this.TileSize, this.TickRate, WorldLayers.Monster, WorldLayers.Player, _clock, _changes, _bagLocks,
            _playerDeeds, _power, () => this.Notices, _chat, _area)
        {
            CountedAsKind = this.CountBossKindLocked,
        };
        _treasure = new Treasure.TreasureService(
            _gate, _players, _simulation, _chunkWorld, _actorsByNetworkId, _creatures, _creatureCatalog, _tables, _entropy, _outbound,
            _groundLoot, _commerce, _partyShare, _treasureLedger, _logger, this.WorldId, this.WorldKind, this.TileSize, this.TickRate,
            this.Frequency, WorldLayers.Monster, WorldLayers.Player, _clock, _changes, _bagLocks, _playerDeeds);
        _weather = new Weather.WeatherService(
            _weatherRules, _players, _simulation, _chunkWorld, _environment, _statusEffects, _combat, _actorsByNetworkId, _entropy,
            _outbound, _time, this.WorldKind, this.TileSize, this.TickRate, WorldLayers.Player | WorldLayers.Monster, _clock, _area, _worldBoss, _treasure);
        _fishing = new Fishing.FishingService(
            _gate, _players, _simulation, _chunkWorld, _environment, _tables, _entropy, _outbound, _groundLoot,
            _codex, _combat, this.TileSize, this.TickRate, _weatherRules?.RainFishingWaitMultiplier ?? 1f, _weather, _clock, _changes, _bagLocks, _playerDeeds,
            _wear, _treasure);
        _survival = new Needs.SurvivalService(
            _gate, _players, _simulation, _chunkWorld, _needs, _tables, _statusEffects, _outbound, _codex, _actions,
            new Needs.RoomComfort(_simulation, _chunkWorld, _construction, _needs, this.TileSize), this.TileSize, this.TickRate,
            _traits.IsArena, _clock, _changes, _playerDeeds, _combat, _fishing, _vehicles);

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
                new Farming.WateringCanFill(farmRules, _fishing, _tables, handBag));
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
            _gate, _players, _simulation, _chunkWorld, this.TileSize, this.Frequency, dependencies.NameMask, _flusher.MarkTileDirty, _travel,
            recall => _settlement.Deliver(recall.CharacterId, recall.Scroll, bagSlot: -1, gold: 0L, default), _outbound, _logger);
        _auction = new Auction.AuctionWorldService(
            _players, _simulation, _persistence, settlement, _tables, _npcReach.IsNearAuctioneer,
            this.IsPerishableFoodLocked, s => _changes.MarkDirty(s, inventoryChanged: true), _bagLocks.IsBagLocked, _clock);
        _mail = new Mail.MailWorldService(
            _players, _simulation, _persistence, settlement, _tables, this.IsNearMailboxLocked,
            this.IsPerishableFoodLocked, s => _changes.MarkDirty(s, inventoryChanged: true), _bagLocks.IsBagLocked, _clock);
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
        Duels.DuelHold hold = new(_simulation, _statusEffects, this.OnDuelStartedLocked);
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
        Defence.OwedHorns owedHorns = new(raidMarks, _players, _bagLocks, _changes, _outbound, _tables);
        Defence.RaidStatus raidStatus = new(_outbound, _players, raidDefenders, posts);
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
        _warHorn = new Defence.WarHorn(hornGround, plotClaims, _bagLocks, owedHorns, raidMuster, raidStatus, raidRules)
        {
            Doors = _shutdownDoors,
        };
        Defence.RaidStep raidStep = new(_raidMonsters, raidDefenders, raidWaves, raidSiege, raidEnd, raidStatus, posts);
        _raidRound = new Defence.RaidRound(_defence, posts, owedHorns, raidStep, _clock, this.TickRate);
        _spawnedRules = new Monsters.SpawnedMonsterRules(_raidMonsters, _treasure, _chat);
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
            _playerDeeds, _time, _logger, () => this.Notices, _shutdownDoors);
        _warReadiness = new War.WarReadiness(_gate, _players, _tradeTable, _guildVault, _persistence, raidDefenders);
        Pets.LivingMonsters livingMonsters = new(_simulation);
        Pets.PetBag petBag = new(_bagLocks, _outbound);
        _petStable = new Pets.PetStable(_gate, _players, creatureContent.Pets, petBag, _changes);
        _tameClaims = new Pets.TameClaims(_simulation, _actorsByNetworkId, creatureContent.Pets);
        _petAttention = new Pets.PetAttention(_simulation, _clock, this.TickRate);
        _petGrowth = new Pets.PetGrowth(creatureContent.Pets, _changes);
        _petTaming = new Pets.PetTaming(
            creatureContent.Pets,
            new Pets.TameSearch(_simulation, _actorsByNetworkId, livingMonsters, _treasure, _combat, _partyShare, this.TileSize, WorldLayers.Monster),
            petBag, _simulation, _actorsByNetworkId, _entropy, _clock, _playerDeeds, _changes, _traits.IsArena);
        Pets.PetDistraction petDistraction = new(_simulation, livingMonsters, _worldBoss, _clock, this.TickRate);
        Pets.PetTraits petTraits = new(
            new Pets.PetFetch(_groundLoot, _lootPickup, this.TileSize, DefaultEntityRadius),
            new Pets.PetLookout(_simulation, livingMonsters, _chunkWorld, this.TileSize, WorldLayers.Monster),
            petDistraction, _clock, this.TickRate);
        _petSpawner = new Pets.PetSpawner(_simulation, _ids, _petIdentities, petDistraction, DefaultEntityRadius);
        Pets.PetVitals petVitals = new(_simulation, _changes);
        Pets.PetFight petFight = new(
            _simulation,
            new Pets.PetPursuit(_simulation, livingMonsters, _combat, _clock, this.TileSize),
            new Pets.PetMovement(_simulation),
            new Pets.PetWounds(_simulation, _worldBoss, petVitals, _petSpawner, _time, _clock, this.TickRate),
            new Pets.PetBite(_combat, _tables, new Pets.PetSlow(_statusEffects, livingMonsters, _worldBoss), _clock, this.TickRate),
            _clock, this.TickRate);
        _petStep = new Pets.PetStep(
            creatureContent.Pets, _players, _simulation,
            new Pets.PetKeeper(_petSpawner, _vehicles, _changes, _time, _traits.IsArena),
            new Pets.PetUpkeep(petVitals, _changes, _clock, this.TickRate),
            petFight, petTraits, new Pets.PetStatusReport(_time, _outbound));


        _partyRewards = new Parties.PartyRewards(
            _gate, _players, _simulation, _outbound, _partyShare, _progressionService, this.WorldId, this.TileSize, _clock, _changes, _power);

        _arenaFallen = new Death.ArenaFallen(_tower, _rift, _traits.IsTower, _traits.IsRift);
        _death = new Death.PlayerDeathService(
            _gate, _players, _simulation, _outbound, _tables, _actorsByNetworkId, _statusEffects, _persistence,
            _commerce, _progressionService, _duels, _traits.IsRift, _clock, _changes, _survival, _aggro, _revival, _warfield, _arenaFallen, _protection);

        _bouts = new Bouts.BoutService(
            _simulation, _combat, _statusEffects, _enchantHooks, _progressionService, _duels, _clock, _combat, _warfield, _survival, _mounts);

        _claims = new Combat.KillClaims(_worldBoss, _treasure);
        _spoils = new Combat.KillSpoils(_treasure, _seasons);
        _rewards = new Combat.MonsterRewardService(
            _simulation, _actorsByNetworkId, _progressionService, _commerce, _environment, _creatures, _entropy, _tables, _partyShare,
            _worldBounties, _codex, _lifecycleEvents, () => this.LifecycleObserver is not null, _monsterIdByArchetype, _clock, _power, _playerDeeds, _changes,
            _claims, _partyRewards, _spoils, _petAttention, _tameClaims, _petGrowth, this.WorldId, _traits.IsArena);
        _deaths = new Combat.MonsterDeathService(
            _simulation, _players, _actorsByNetworkId, _treasure.TryTakeKilledGuardLocked, _worldBoss.TryTakeKilledLocked,
            _rewards, _traits.IsArena, _rift.OnRiftMonsterKilledLocked, _crypts.OnMonsterDiedLocked);
        _pulses = new StatusEffects.MonsterPulses(_worldBoss, _rewards, _deaths);
        _statusPulses = new StatusEffects.StatusPulseService(
            _players, _simulation, _statusEffects, _needsStatuses, new OwnerStatusList(_statusEffects, _needsStatuses, this.TickRate),
            _oxygen, _needs, _outbound, _changes, _death, _combat, _bouts, _pulses);

        _boutExits = new Admin.BoutExits(_duels, _warfield);
        _creative = new Creative.CreativeModeService(
            _gate, _players, _simulation, _tables, _tradeTable, _outbound, _outboundSink, _statsSnapshots, _codexSender, _progressionService,
            DefaultEntityRadius, WorldLayers.Player, _clock, _changes, _achievementRecorder, _gear, _updates, _area);
        this.ConfigureAccessPolicy(
            dependencies.SingleplayerMode,
            dependencies.SingleplayerDefaultGameMode,
            dependencies.SingleplayerCheatsOverride,
            dependencies.RoleTracker);

        Admin.AdminTargets adminTargets = new(_players, _simulation);
        Admin.WorldSelectorEvaluator selectors = new(
            this.TileSize, _simulation, _chunkWorld, _players, _actorsByNetworkId, _creatureCatalog, adminTargets);
        _admin = new Admin.WorldAdminService(
            _gate, this.WorldId, this.TileSize, _players, _simulation, _chunkWorld, _generator, _environment, _progressionService, _clock, adminTargets,
            new Admin.WorldAdminNavigationService(this.WorldId, this.TileSize, _simulation, _chunkWorld, adminTargets, selectors, _population, _changes, _duels),
            new Admin.WorldAdminInventoryService(_simulation, _outbound, _tables, _groundLoot, adminTargets, _clock, _changes, _gear, _power, _updates),
            new Admin.WorldAdminCombatService(
                this.TileSize, WorldLayers.Monster, WorldLayers.Player, _simulation, _chunkWorld, _players, _actorsByNetworkId, _creatureCatalog, _creatures,
                _statusEffects, adminTargets, selectors, _combat, _boutExits, _death, _revival, _changes, _creative),
            new Admin.WorldAdminEnvironmentService(this.TickRate, _environment, _players, _outbound, _clock));

        _enchanting = new Enchanting.EnchantingService(
            _gate, _players, _simulation, _inventory, _updates, _area, _outbound, _outboundSink, _tables, _progressionService, _changes, _clock, _bagLocks);
        _sockets = new Sockets.SocketService(
            _gate, _players, _simulation, _inventory, _updates, _outbound, _outboundSink, _progressionService, _changes, _clock, _playerDeeds, _chat);
        _wallets = new Commerce.PlayerWalletService(
            _gate, _players, _simulation, _inventory, _updates, _outbound, _outboundSink, _progressionService, _changes, _clock);
        _bag = new Inventory.InventoryCommandService(
            _gate, _players, _simulation, _inventory, _updates, _area, _outbound, _outboundSink, _tables, _progressionService, _changes, _clock,
            _chunkWorld, _codex, _power, _playerDeeds, _fishing, this.TileSize, _traits.IsArena, _chests);
        _enhancement = new Inventory.ForgeEnhancementService(
            _gate, _players, _simulation, _inventory, _updates, _area, _outbound, _outboundSink, _tables, _progressionService, _changes, _clock,
            _power, _playerDeeds);
        _shrines = new Shrines.ShrineService(
            _players, _simulation, _chunkWorld, _reach, _statusEffects, _outbound, _clock, _changes, _time, state => _mounts.IsRidingLocked(state), this.TickRate);
        _props.YieldMultiplier = state =>
            _statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer held) ? held.HarvestYieldMultiplier(_statusEffects.Catalog) : 1f;
        if (dependencies.ClosedArrivalGround)
        {
            _arrivalGround = new Hosting.ArrivalGround(
                this.WorldKind == WorldKind.Overworld ? this.SpawnTile : null, this.CaveResolver, _construction.Catalog);
        }

        _reserved = new Construction.ReservedGround(_worldBoss, _arrivalGround);
        _saplings = new SaplingPlanting(_propRegrowth, _arrivalGround, _traits.IsBuildingForbidden);
        _building = new Construction.BuildingService(
            _gate, _players, _simulation, _construction, _permissions, _doors, _reach, _area, _outbound, _outboundSink,
            _tables, _stamina, _clock, _flusher, _reserved, _saplings,
            new Construction.PlayerMaterialSource(_construction, _simulation, _groundLoot, _outbound, _changes, _chests, _bagLocks), this.TileSize, this.TickRate,
            _traits.IsBuildingForbidden, _chunkWorld.Buildings);
        _harvest = new Props.PropHarvestCommandService(
            _gate, _chunkWorld, _props, _reach, _cooldowns, _stamina, _needs, _area, _updates, _outbound, _outboundSink,
            _tables, _clock, _vehicles, this.TickRate, _traits.IsBuildingForbidden);
        _chunkDeltas = new Replication.ChunkDeltaServer(
            _gate, _players, _simulation, _chunkWorld, _villageSites, _cavePortals, _flusher, _logger, _clock, this.TileSize, this.TickRate,
            ChunkRequestReach);

        Combat.MonsterBlowReader blows = new(_simulation, _actorsByNetworkId, _progressionService, _creatures, _creatureCatalog);
        _blows = new Combat.MonsterBlowReactions(_tower, _boats, _mounts, _survival, _rift, _chunkWorld);
        _damage = new Combat.PlayerDamageService(
            _players, _simulation, _actorsByNetworkId, _progressionService, _combat, _duels, _wear, _monsterHits, _creatures,
            _creatureCatalog, blows, _projectiles, _clock, _death, _blows, _petAttention);
        _projectileImpacts = new Combat.ProjectileImpactService(
            _players, _simulation, _combat, _statusEffects, _entropy, _damage, _clock, _bouts, _blows, DefaultEntityRadius);
        _skillStatuses = new Combat.SkillStatusService(_simulation, _statusEffects, _entropy, _clock);

        _siege = new Construction.MonsterSiegeService(
            _simulation, _actorsByNetworkId, _chunkWorld, _construction, _defence, _combat, _deaths, _clock, () => _worldBoss.NetworkId, this.TickRate, this.TileSize);

        _saves = new Persistence.WorldSaveService(
            _gate, _players, _traderSales, _treasureLedger, _persistence, _flusher, _worldBounties, _codexSaver, _towerBests, _rift, _owed, _clock, _time,
            _warfield,
            _logger);
        saves.Set(_saves);

        _worldBoss.PrepareSites();
    }

    /// <summary>Gets the world zone identifier (ADR-050).</summary>
    public string WorldId { get; }

    /// <summary>Gets the ruleset classification of this world zone (ADR-050).</summary>
    public WorldKind WorldKind => _traits.Kind;

    /// <summary>Gets the terrain generator key (ADR-050).</summary>
    public string GeneratorKind => _traits.GeneratorKind;

    /// <summary>
    /// Switches the running server domains to tables rebuilt from a <see cref="WorldCatalogSnapshot"/> (ADR-014, ADR-069).
    /// </summary>
    public void ApplyGameData(WorldCatalogSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        this.ApplyGameData(
            snapshot.Economy,
            snapshot.NeedsConfig,
            snapshot.FoodCatalog,
            snapshot.Progression,
            snapshot.StatusEffects,
            snapshot.Stamina,
            snapshot.Water,
            snapshot.PropRegrowth,
            snapshot.Races,
            snapshot.PropHarvest,
            snapshot.Skills);
    }

    /// <summary>
    /// Switches the running server domains to tables rebuilt from a new config snapshot (ADR-014 hot reload).
    /// Runs under the world lock between ticks, so a tick sees either the old or the new tables, never a mix.
    /// Meals in progress are remapped to the new food catalog (or cancelled when their food is gone). Existing players
    /// keep their current needs values and wallet caps; new limits apply to new state.
    /// </summary>
    /// <param name="economy">New economy (items, recipes, loot, tunables), or <see langword="null"/> to keep none.</param>
    /// <param name="needsConfig">New needs tuning.</param>
    /// <param name="foodCatalog">New edible items.</param>
    /// <param name="progression">New progression tuning (players are re-evaluated, ADR-021 D7), or <see langword="null"/> to keep it.</param>
    /// <param name="statusEffects">New status effect definitions (ADR-029), or <see langword="null"/> to keep them.</param>
    /// <param name="stamina">New stamina tuning (ADR-033), or <see langword="null"/> to keep it; meters keep their values.</param>
    /// <param name="water">New water movement and oxygen rules (<c>water.json</c>, ADR-032), or <see langword="null"/> to keep them.</param>
    /// <param name="propRegrowth">
    /// New prop regrowth rules (<c>props.json</c>, ADR-040), or <see langword="null"/> to keep them; props already
    /// waiting keep their scheduled tick.
    /// </param>
    /// <param name="races">
    /// New race catalog (<c>races.json</c>, ADR-042), or <see langword="null"/> to keep it; connected players' race stat
    /// changes are re-read and their stats recomputed.
    /// </param>
    /// <param name="propHarvest">New prop harvest table (<c>props.json</c> <c>harvest</c>), or <see langword="null"/> to keep it.</param>
    /// <param name="skills">Optional new skill registry (<c>skills.json</c>, ADR-069).</param>
    public void ApplyGameData(
        GameEconomy? economy,
        NeedsConfig needsConfig,
        FoodCatalog foodCatalog,
        ProgressionConfig? progression = null,
        StatusEffectCatalog? statusEffects = null,
        StaminaConfig? stamina = null,
        WaterRules? water = null,
        PropRegrowthRules? propRegrowth = null,
        RaceCatalog? races = null,
        PropHarvestTable? propHarvest = null,
        DefinitionRegistry<ushort, SkillDefinition>? skills = null)
    {
        ArgumentNullException.ThrowIfNull(needsConfig);
        ArgumentNullException.ThrowIfNull(foodCatalog);
        lock (_gate)
        {
            if (skills is not null)
            {
                _tables.SwapSkills(skills);
            }
            _tables.SwapEconomy(economy);
            _enchantHooks.Configure(_tables.ItemRules, BuildArchetypeByMonsterId(_creatureCatalog));
            _needs.Reconfigure(needsConfig, foodCatalog);
            if (races is not null)
            {
                _tables.SwapRaces(races);
                foreach (PlayerState player in _players.Values)
                {
                    player.RaceModifiers = races.GetStatModifiers(player.SourceCharacter.Look);
                    _progressionService.RecomputeDerivedStats(player);
                    player.IsStatsDirty = true;
                }
            }

            if (progression is not null)
            {
                _progressionService.Reconfigure(progression, _players.Values);
            }
            else
            {
                _progressionService.Reconfigure(null, _players.Values);
            }
            if (statusEffects is not null)
            {
                _statusEffects.Reconfigure(statusEffects);
                _monsterHits.RebuildProcTable();
            }

            if (stamina is not null)
            {
                _stamina.Reconfigure(stamina);
            }

            if (water is not null)
            {
                _chunkWorld.WaterRules = water;
            }

            if (propRegrowth is not null)
            {
                _propRegrowth.Rules = propRegrowth;
            }

            if (propHarvest is not null)
            {
                _tables.SwapPropHarvest(propHarvest);
            }

            _codexMetadata.Rebuild(_creatureCatalog, _tables.Economy);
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
    public Carbon.Abstractions.Chat.ISystemNoticeService? Notices { get; set; }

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

    /// <inheritdoc/>
    public long GetCharacterSaveStamp(Guid characterId) => _characterWrites.FinishedCount(characterId);

    /// <inheritdoc/>
    public EnterWorldOutcome TryEnterWorld(ulong connectionId, CharacterRecord character, CharacterLook? look = null, long? saveStamp = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        return ResumeOrRefuse([this], connectionId, character, look, out _)
            ?? this.Admit(connectionId, character, look, unsaved: false);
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
            if (worlds[i].TryResume(connectionId, character.Id, look) is { } resumed)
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
    /// Hands the lingering entity and state of the character to <paramref name="connectionId"/> (ADR-124 D6): no second
    /// copy, nothing read from the store. <see langword="null"/> when it does not linger here.
    /// </summary>
    private EnterWorldOutcome? TryResume(ulong connectionId, Guid characterId, CharacterLook? look)
    {
        EnterWorldOutcome outcome;
        PlayerState player;
        WorldEnvironmentSnapshot environment;
        lock (_gate)
        {
            if (_linger.Find(characterId) is not { } state)
            {
                return null;
            }

            if (state.IsDead)
            {
                _ = this.RemovePlayerLocked(state.Session.ConnectionId);
                return null;
            }

            if (_players.ContainsConnection(connectionId))
            {
                _ = this.RemovePlayerLocked(connectionId);
            }

            _arenas.Forget(connectionId);
            _chunkWorld.ReleaseStream(state.Session.ConnectionId);
            _linger.ResumeLocked(state, connectionId);
            _replication.Track(connectionId);

            Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
            _chunkWorld.UpdateAroundPosition(position, chunkRadius: StreamChunkRadius, evictionRadius: 8, stream: connectionId);

            // Everything the new client has not heard is sent again.
            state.ForgetSent();
            state.LastStreamedChunkX = Chunk2D.ToChunkCoord((int)MathF.Floor(position.X / this.TileSize));
            state.LastStreamedChunkY = Chunk2D.ToChunkCoord((int)MathF.Floor(position.Y / this.TileSize));
            state.IsStatsDirty = true;
            state.Companion.News.Restate(!state.Pets.IsEmpty);
            _commerce.QueueWalletSync(state);
            _questService.EnterQuestLocked(state);
            _shrines.SendSnapshotLocked(state);

            if (look is { } wanted && !state.SourceCharacter.Look.Equals(wanted) && _tables.Races.Check(in wanted) == CharacterLookStatus.Valid)
            {
                state.SourceCharacter = state.SourceCharacter with { Look = wanted, UpdatedAtUtc = _time.GetUtcNow() };
                state.RaceModifiers = _tables.Races.GetStatModifiers(wanted);
                _progressionService.RecomputeDerivedStats(state);
                _changes.MarkDirty(state, inventoryChanged: false);
            }

            player = state;
            environment = _environment.Snapshot(_clock.CurrentTick);
            outcome = this.DescribeEntryLocked(state, position);
        }

        _outboundSink.SendWorldEnvironment(connectionId, in environment);
        _codexSender.Resend(player);
        return outcome;
    }

    private EnterWorldOutcome DescribeEntryLocked(PlayerState state, Vector2 position) =>
        new(
            OpStatus.Ok,
            state.Session.PlayerNetworkId,
            this.WorldSeed,
            GeneratorVersion,
            this.TileSize,
            this.Frequency,
            position.X,
            position.Y,
            _clock.CurrentTick,
            this.TickRate,
            state.SourceCharacter.Look,
            state.Session.SelectedHotbarSlot,
            state.Power,
            state.Potential,
            _simulation.Entities.GetHealth(state.Entity).Current,
            state.Stats.MaxHealth,
            state.CurrentMana,
            state.Stats.MaxMana,
            state.CurrentStamina,
            state.Stats.MaxStamina,
            state.Stats.Defense,
            (byte)state.SourceCharacter.Class,
            state.SourceCharacter.Flags,
            (ulong)state.Progression.UnlockedSkillMask,
            CharacterProgressionBinaryCodec.GetOrSerializeShared(state.Progression),
            this.WorldId,
            this.WorldKind,
            this.GeneratorKind);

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
                _ = this.RemovePlayerLocked(connectionId);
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
            if (_persistence.TryGetPending(_players.Values, characterId, out CharacterRecord? pending))
            {
                this.HandOnLocked(characterId, pending);
            }
        }
    }

    // What it gave or got here and is not saved yet is saved here together with its own record (ADR-103 D9).
    private void HandOnLocked(Guid characterId, CharacterRecord? snapshot)
    {
        bool exchanged = _persistence.OwesExchange(characterId);
        _persistence.DiscardPending(characterId);
        if (snapshot is not null)
        {
            _owed.OweUnsaved(snapshot, exchanged);
        }
    }

    /// <summary>
    /// Spawns the record. <paramref name="unsaved"/> says the store does not hold it yet. Answers
    /// <see cref="OpStatus.Conflict"/> when a newer record waits here to be saved: the caller reads again.
    /// </summary>
    internal EnterWorldOutcome Admit(ulong connectionId, CharacterRecord character, CharacterLook? look, bool unsaved)
    {
        ArgumentNullException.ThrowIfNull(character);
        CharacterRecord given = character;

        if (look is { } wanted && !character.Look.Equals(wanted) && _tables.Races.Check(in wanted) == CharacterLookStatus.Valid)
        {
            character = character with { Look = wanted, UpdatedAtUtc = _time.GetUtcNow() };
            unsaved = true;
        }

        EnterWorldOutcome outcome;
        PlayerState enteredPlayer;
        WorldEnvironmentSnapshot initialEnvironment;
        bool joinedNight;
        bool joinedBloodMoon;

        lock (_gate)
        {
            // A commit may have put goods into the waiting record since the caller read it (ADR-103 D9), which gives it
            // a later time. A character still playing here has no waiting record to lose.
            bool playing = false;
            foreach (KeyValuePair<ulong, PlayerState> pair in _players)
            {
                playing |= pair.Value.SourceCharacter.Id == given.Id;
            }

            if (!playing && _persistence.TryGetPending(_players.Values, given.Id, out CharacterRecord? waiting) && waiting is not null &&
                waiting.UpdatedAtUtc > given.UpdatedAtUtc)
            {
                return new EnterWorldOutcome(OpStatus.Conflict, 0, 0, 0, 0, 0, 0, 0, 0, 0);
            }

            if (_players.ContainsConnection(connectionId))
            {
                _ = this.RemovePlayerLocked(connectionId);
            }

            _arenas.Forget(connectionId);

            // Anti-duplication guard: evict any duplicate active session for the same character ID.
            ulong duplicateConnectionId = 0UL;
            foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
            {
                if (kvp.Value.SourceCharacter.Id == character.Id)
                {
                    duplicateConnectionId = kvp.Key;
                    break;
                }
            }

            if (duplicateConnectionId != 0UL)
            {
                _ = this.RemovePlayerLocked(duplicateConnectionId);
            }

            // ADR-031: a character saved dead (it logged out before respawning) respawns at the sanctuary with full vitals.
            bool diedBeforeLogout = character.CurrentHealth <= 0f;
            bool invalidHubPos = _traits.IsTown && (
                (character.PositionX == 0f && character.PositionY == 0f) ||
                _chunkWorld.Generator.SampleTile(
                    (int)MathF.Floor(character.PositionX / this.TileSize),
                    (int)MathF.Floor(character.PositionY / this.TileSize)).IsSolid);
            Vector2 spawnPos = _debugSpawnPosition
                ?? (diedBeforeLogout || invalidHubPos ? _chunkWorld.SpawnWorldPosition : new Vector2(character.PositionX, character.PositionY));
            _chunkWorld.UpdateAroundPosition(spawnPos, chunkRadius: StreamChunkRadius, evictionRadius: 8, stream: connectionId);
            _population.PopulateAround(spawnPos);

            ulong networkId = _ids.Next();
            Entity entity = _simulation.SpawnNetworkEntity(networkId, spawnPos, DefaultEntityRadius);
            // Players swim and dive: deep water does not block them (ADR-032 D10); it still blocks land creatures.
            _simulation.Entities.SetCollider(entity, SwimmingColliders.AsSwimmer(new Collider2D(ColliderKind.Circle, DefaultEntityRadius, default, false, WorldLayers.Player, uint.MaxValue)));
            _simulation.Entities.SetVelocity(entity, new Velocity2D(0f, 0f, 5f));
            _simulation.Entities.SetComponent(entity, default(SpawnAnchorComponent));
            if (!_traits.IsTown)
            {
                _creatures.Spawner.RequestScan();
            }

            PlayerState playerState = _playerEntry.Admit(
                connectionId,
                networkId,
                entity,
                ref character,
                spawnPos,
                diedBeforeLogout,
                _debugStartLevel,
                _debugStatusEffects,
                out bool refunded,
                out _);
            bool completedTraining = _progressionService.TickSkillTraining(playerState, _time.GetUtcNow().ToUnixTimeMilliseconds());
            _creative.EnforceEntryGameModeLocked(connectionId, playerState);
            character = playerState.SourceCharacter;
            _cooldowns.Restore(_cooldownLedger, character.Id, entity, this.TickRate, _time.GetUtcNow());
            playerState.IsStatsDirty = true;
            int spawnTileX = (int)MathF.Floor(spawnPos.X / this.TileSize);
            int spawnTileY = (int)MathF.Floor(spawnPos.Y / this.TileSize);
            playerState.LastStreamedChunkX = Chunk2D.ToChunkCoord(spawnTileX);
            playerState.LastStreamedChunkY = Chunk2D.ToChunkCoord(spawnTileY);
            playerState.LastCodexTileX = spawnTileX;
            playerState.LastCodexTileY = spawnTileY;
            BiomeKind spawnBiome = _chunkWorld.GetTileAtWorld(spawnTileX, spawnTileY).Biome;

            Pets.PetStable.AdmitLocked(playerState, character.Pets);
            _players.Add(playerState);
            _settlement.RestoreGoldRoom(playerState);
            this.Achievements?.SetCreative(character.Id, playerState.IsCreative);
            _warfield.AttachWarFighterLocked(playerState);
            _replication.Track(connectionId);
            _worldBounties.OnPlayerEntered(character.Id);
            _codexSaver.OnPlayerEnteredLocked(playerState.SourceCharacter.Id);
            _codex.SeedEntryStateLocked(playerState, spawnBiome);
            _questService.EnterQuestLocked(playerState);
            _shrines.SendSnapshotLocked(playerState);
            enteredPlayer = playerState;
            if (refunded || diedBeforeLogout || completedTraining || unsaved)
            {
                _changes.MarkDirty(playerState, inventoryChanged: false);
            }

            initialEnvironment = _environment.Snapshot(_clock.CurrentTick);
            joinedNight = _creatures.Spawner.IsNight;
            joinedBloodMoon = _environment.ActiveNightEvent == NightEventKind.BloodMoon
                && _environment.NightEventPhase == NightEventPhase.Active;
            outcome = this.DescribeEntryLocked(playerState, spawnPos);
        }

        _outboundSink.SendWorldEnvironment(connectionId, in initialEnvironment);
        _codexLoader.StartHydration(enteredPlayer);
        _treasure.StartTreasureLoad(connectionId, enteredPlayer);
        if (outcome.Status == OpStatus.Ok && this.LifecycleObserver is { } observer)
        {
            WorldLifecycleEvent ev = new(
                WorldLifecycleEventKind.PlayerJoined,
                this.WorldId,
                IsNight: joinedNight,
                IsBloodMoon: joinedBloodMoon,
                PlayerConnectionId: connectionId,
                PlayerName: character.Name,
                PlayerLevel: (ushort)_progressionService.Config.GetEquivalentStage(outcome.Power));
            observer.OnWorldEvent(in ev);
        }

        return outcome;
    }

    /// <inheritdoc/>
    public bool LeaveWorld(ulong connectionId)
    {
        lock (_gate)
        {
            return _linger.TryStayLocked(connectionId) || this.RemovePlayerLocked(connectionId);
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
                    _treasure.ShowLocked(state);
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

        _pendingMoveInputs.Enqueue(new PendingMoveInput(connectionId, clientTick, direction, sprint, jump));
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
        PlayerStatsSnapshot immediateSync = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[Replication.PlayerUpdateReplicator.StackCooldownCap]);
        bool dispatchImmediate = false;

        try
        {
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

                _updates.PrepareStats(state, ref immediateSync, ref cooldownBuffer, ref dispatchImmediate);
            }

            _updates.DispatchStats(connectionId, dispatchImmediate, in immediateSync, cooldownBuffer.Items);
            return OpStatus.Ok;
        }
        finally
        {
            cooldownBuffer.Dispose();
        }
    }

    /// <summary>
    /// Resets all 9 allocated primary attributes to <c>0</c> and refunds 100% of spent Potential (<c>TN</c>) by
    /// consuming one <c>ResetsAttributes</c> consumable from the backpack (free in Creative Mode; ADR-081).
    /// Synchronous form used by the tick and tests; handlers use <see cref="SubmitCharacterRespecAsync"/>.
    /// </summary>
    public OpStatus TryCharacterRespec(ulong connectionId)
    {
        PlayerStatsSnapshot immediateSync = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[Replication.PlayerUpdateReplicator.StackCooldownCap]);
        bool dispatchImmediate = false;
        (ushort SlotIndex, ItemSlot Slot) consumedSlotChange = default;
        bool hasSlotChange = false;

        try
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
                    if (_clock.IsDrainingCommands)
                    {
                        _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, elixirSlot, updatedSlot));
                    }
                    else
                    {
                        consumedSlotChange = (elixirSlot, updatedSlot);
                        hasSlotChange = true;
                    }
                }

                if (_simulation.Entities.HasTransform(state.Entity))
                {
                    Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
                    _updates.StageEquipment(state, pos);
                    _combat.QueueSkillCast(pos, Vector2.UnitX, state.Session.PlayerNetworkId, (byte)SkillCatalog.VitalSurgeId);
                }

                _updates.PrepareStats(state, ref immediateSync, ref cooldownBuffer, ref dispatchImmediate);
            }

            if (hasSlotChange)
            {
                Span<(ushort, ItemSlot)> singleSlot = [consumedSlotChange];
                _updates.SendSlots(connectionId, singleSlot);
            }

            _updates.DispatchStats(connectionId, dispatchImmediate, in immediateSync, cooldownBuffer.Items);
            return OpStatus.Ok;
        }
        finally
        {
            cooldownBuffer.Dispose();
        }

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
        PlayerStatsSnapshot immediateSync = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[Replication.PlayerUpdateReplicator.StackCooldownCap]);
        bool dispatchImmediate = false;

        try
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

                _updates.PrepareStats(state, ref immediateSync, ref cooldownBuffer, ref dispatchImmediate);
            }

            _updates.DispatchStats(connectionId, dispatchImmediate, in immediateSync, cooldownBuffer.Items);
            return OpStatus.Ok;
        }
        finally
        {
            cooldownBuffer.Dispose();
        }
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

        PlayerStatsSnapshot immediateSync = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[Replication.PlayerUpdateReplicator.StackCooldownCap]);
        bool dispatchImmediate = false;

        try
        {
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

                _updates.PrepareStats(state, ref immediateSync, ref cooldownBuffer, ref dispatchImmediate);
            }

            _updates.DispatchStats(connectionId, dispatchImmediate, in immediateSync, cooldownBuffer.Items);
            return OpStatus.Ok;
        }
        finally
        {
            cooldownBuffer.Dispose();
        }
    }

    void ILingerHost.Remove(ulong connectionId) => _ = this.RemovePlayerLocked(connectionId);

    // ADR-124 D5/D7: what belongs to the connection ends now; the character stays as it stands.
    void ILingerHost.Detach(PlayerState state, ulong connectionId, ulong lingerId)
    {
        _playerTrade.RemovePlayerLocked(connectionId);
        _duels.RemovePlayerLocked(connectionId); // Only an invitation can be open: a fighter never lingers.
        _survival.WakeLocked(state);
        state.PendingDirection = default;
        state.HasPendingInput = false;
        state.IsPendingSprint = false;
        state.IsPendingJump = false;
        state.HasPendingAttack = false;
        state.PendingPickupLootId = 0UL;
        state.Build.Clear();
        state.Fishing = default;
        _ = EatActionSystem.CancelEat(_simulation, state.Entity, MealInterruptReason.Cancelled);
        state.EatingSlot = -1;
        if (_simulation.Entities.HasVelocity(state.Entity))
        {
            _simulation.Entities.GetVelocity(state.Entity).Linear = default;
            _simulation.MarkDirty(state.Entity, EntityDirtyMask.Velocity);
        }

        _furnaceWatchers.Remove(connectionId);
        _chests.RemoveViewerLocked(connectionId);
        _replication.Untrack(connectionId);
        _chunkWorld.ReleaseStream(connectionId);
        _chunkWorld.UpdateAroundPosition(
            _simulation.Entities.GetTransform(state.Entity).Position, chunkRadius: StreamChunkRadius, evictionRadius: 8, stream: lingerId);
    }

    private bool RemovePlayerLocked(ulong connectionId)
    {
        // ADR-059: a trade in progress is cancelled while the player is still listed; nothing has moved yet.
        _playerTrade.RemovePlayerLocked(connectionId);
        // ADR-084: the duel ends, and both are restored, before the character is snapshotted.
        _duels.RemovePlayerLocked(connectionId);
        if (!_players.TryRemove(connectionId, out PlayerState? state))
        {
            return false;
        }

        // Leaving stands the player up first, so a sleeper's Rested buff is in the record.
        _survival.WakeLocked(state);
        _cooldowns.Keep(_cooldownLedger, state.SourceCharacter.Id, state.Entity, this.TickRate, _time.GetUtcNow());
        _persistence.SnapshotOnLeave(state);
        _owed.Replace(state.SourceCharacter);
        // After the snapshot: it must hold the values from before the war (ADR-097).
        this.War?.Fighters.RemoveLocked(state);
        _treasure.LeaveTreasureLocked(state.SourceCharacter.Id);
        _worldBounties.OnPlayerRemovedLocked(state.SourceCharacter.Id);
        _codexSaver.OnPlayerRemovedLocked(state);
        _petSpawner.RemoveLocked(state);
        _furnaceWatchers.Remove(connectionId);
        _chests.RemoveViewerLocked(connectionId);
        _replication.Untrack(connectionId);
        _chunkWorld.ReleaseStream(connectionId);
        _simulation.DespawnEntity(state.Entity);
        return true;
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
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                snapshot = null;
                leaveX = 0f;
                leaveY = 0f;
                return false;
            }

            // A vault commit in flight (ADR-085) holds this world's record; the player moves on once it is known. So does
            // a world that still has to save them with their plots.
            if (_travel.IsRecordHeld(state))
            {
                snapshot = null;
                leaveX = 0f;
                leaveY = 0f;
                return false;
            }

            // Entering a world revives, so the dead leave only by respawning (ADR-031). Asked under the same lock as the
            // removal: a hit on the tick cannot land in between.
            if (refuseDead && state.IsDead)
            {
                snapshot = null;
                leaveX = 0f;
                leaveY = 0f;
                return false;
            }

            // An operator's move calls the duel off; leaving the world would lose it.
            if (cancelDuel)
            {
                _duels.CancelLocked(state);
            }

            Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
            leaveX = pos.X;
            leaveY = pos.Y;
            Guid charId = state.SourceCharacter.Id;

            if (!this.RemovePlayerLocked(connectionId))
            {
                snapshot = null;
                return false;
            }

            // ADR-095: moving out of the tower ends the run; only a disconnect keeps it for a while.
            if (_traits.IsTower)
            {
                _arenas.Forget(connectionId);
                _tower.AbandonTowerRunLocked(charId);
            }

            // ADR-106 D7: likewise out of a rift, which is leaving the run.
            if (_traits.IsRift)
            {
                _arenas.Forget(connectionId);
                _rift.AbandonRiftLocked(charId);
            }

            _ = _persistence.TryGetPending(_players.Values, charId, out snapshot);
            this.HandOnLocked(charId, snapshot);

            return snapshot is not null;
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

        await _treasure.FlushTreasureAsync(ct).ConfigureAwait(false);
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

        _luckyWheel.FailPendingSpins();
        _tower.FailPendingTowerPayments();
        _chat.FailNearbyLookups();
        _admin.FailPending();
    }

    /// <inheritdoc/>
    public bool StopBackgroundBuilds(TimeSpan timeout) =>
        (_generator as ProceduralWorldGenerator)?.StopBackgroundBuilds(timeout) ?? true;

    // Reads the tuning on every call: a hot reload replaces it.
    private int StageOf(ulong power) => _progressionService.Config.GetEquivalentStage(power);

    // What a felled prop drops reaches the bag, so the bag is saved together with the chunk that no longer holds the prop.
    private void OnPropHarvestedLocked(PlayerState state)
    {
        _persistence.MarkDirty(state, inventoryChanged: false);
        _persistence.MarkExchanged(state.SourceCharacter.Id);
        _achievementRecorder.OnAchievementDeedLocked(state, AchievementDeed.PropHarvested);
    }

    private void MarkBagExchangedLocked(PlayerState state) => _persistence.MarkExchanged(state.SourceCharacter.Id);

    // A chest or furnace move on its own starts no save: it only waits to be saved with its other side.
    private void OnBagExchangedWithChunkLocked(PlayerState state)
    {
        _changes.MarkDirty(state, inventoryChanged: true);
        _persistence.MarkExchanged(state.SourceCharacter.Id);
    }

    // Chests, shops, letters, crafting and pickups move items without saying so: compare what is held and worn.
    private void SyncGearLocked(PlayerState state)
    {
        GearSignature gear = GearSignature.Of(state);
        if (gear != state.StatsGear)
        {
            _progressionService.RecomputeDerivedStats(state);
            state.IsStatsDirty = true;
        }

        if (gear != state.LookGear && _simulation.Entities.HasTransform(state.Entity))
        {
            _updates.StageEquipment(state, _simulation.Entities.GetTransform(state.Entity).Position);
        }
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

    // Where every character enters the world while a debug spawn override is active.
    private Vector2? _debugSpawnPosition;

    private ushort _debugStartLevel; // minimum level of entering characters (CARBON_DEBUG_START_LEVEL)

    private string _debugStatusEffects = string.Empty; // effects of entering characters (CARBON_DEBUG_STATUS_EFFECTS)

    /// <summary>Gets the forced debug spawn position, if a debug override set one.</summary>
    internal Vector2? DebugSpawnPosition
    {
        get
        {
            lock (_gate)
            {
                return _debugSpawnPosition;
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
                    _debugSpawnPosition = new Vector2((spawnX + 0.5f) * this.TileSize, (spawnY + 0.5f) * this.TileSize);
                }
            }
            else if (overrides.SpawnTile is (int tileX, int tileY))
            {
                // A hand-crafted hub (Skyhaven, ADR-050) has no biomes or villages to search, but an exact tile still works.
                (spawnX, spawnY) = (tileX, tileY);
                movesSpawn = true;
                _debugSpawnPosition = new Vector2((spawnX + 0.5f) * this.TileSize, (spawnY + 0.5f) * this.TileSize);
            }

            _debugStartLevel = overrides.StartLevel ?? 0;
            _debugStatusEffects = overrides.StatusEffects;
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
