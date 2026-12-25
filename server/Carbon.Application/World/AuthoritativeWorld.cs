// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Threading.Tasks;
using System.Threading;
using System;
using AppBounties = Carbon.Application.Bounties;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World;
using Carbon.Application.World.Hosting;
using Carbon.Simulation.Networking;
using Carbon.Survival.Events;
using Carbon.Survival.Systems;
using Carbon.Application.World.Actions;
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
using Carbon.Application.World.Pets;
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
using Microsoft.Extensions.Logging.Abstractions;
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

    private readonly WanderingTraderService _wanderer;

    private readonly Seasons.SeasonService _seasons;

    private readonly FurnaceService _furnaces;

    private readonly ChestService _chests;

    private readonly GuildVaultWorldService _guildVault;

    private readonly Auction.AuctionWorldService _auction;

    private readonly Mail.MailWorldService _mail;

    private readonly HeldCharacterSettlement _settlement;

    private readonly CavernCryptCoordinator _crypts;
    private readonly Shrines.ShrineService _shrines;

    private readonly WorldBountyCoordinator _worldBounties;

    private readonly WorldCodexCoordinator _codex;

    private readonly PlayerTradeService _playerTrade;

    private readonly Duels.DuelService _duels;

    private readonly IWorldGenerator _generator;

    private readonly ChunkWorld2D _chunkWorld;

    private readonly ConstructionService _construction;

    private readonly BuildPermissionBook _permissions;

    private readonly DoorService _doors;

    private readonly InventoryService _inventory;

    private readonly EconomyService _commerce;

    private readonly CombatService _combat;

    private readonly PropHarvestService _props;

    private readonly SettlementNpcSpawner _settlements;

    private readonly Carbon.Maps.Caverns.CavePortalStreamer _cavePortals;

    private readonly PlayerActionService _actions;

    private readonly WorldSimulation _simulation;

    private readonly AoiReplicator _replication;

    private readonly IChunkDeltaStore _chunkDeltaStore;

    private readonly IWorldOutboundSink _outboundSink;

    private readonly TimeProvider _time;
    private readonly CharacterWriteLedger _characterWrites;

    private readonly NeedsService _needs;

    private readonly StaminaService _stamina;

    private GameEconomy? _economy;

    private ItemRules _itemRules;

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

    private DefinitionRegistry<ushort, SkillDefinition> _skills;

    private readonly GameplayEntropy _entropy;

    private readonly StatusEffectService _statusEffects;

    private readonly OxygenService _oxygen;

    private readonly PlayerStatsSnapshotBuilder _statsSnapshots;

    private readonly PlayerEntryService _playerEntry;

    // Reusable scratch buffers (zero per-tick heap allocations under steady state).
    // Outbound replication, staged under _gate during the tick and dispatched after it (OutboundTickBuffer).
    private readonly OutboundTickBuffer _outbound = new();

    private readonly AreaOfInterest _area;

    private readonly PlayerUpdateReplicator _updates;

    private PropHarvestTable _propHarvest = PropHarvestTable.LoadEmbedded();

    private RaceCatalog _races = RaceCatalog.LoadShippedDefaults();

    private readonly WorldEnvironmentState _environment = new();

    private readonly Entity[] _combatHitScratch = new Entity[32];

    private readonly WorldLifecycleEventBuffer _lifecycleEvents = new();

    private readonly System.Collections.Concurrent.ConcurrentQueue<PendingMoveInput> _pendingMoveInputs = new();

    private readonly record struct PendingMoveInput(ulong ConnectionId, uint ClientTick, Vector2 Direction, bool Sprint, bool Jump);

    /// <summary>Gets or sets optional domain lifecycle observer raised outside the world lock (ADR-069).</summary>
    public IWorldLifecycleObserver? LifecycleObserver { get; set; }

    /// <summary>Gets or sets who hears in-tick player level changes outside the world lock (ADR-066).</summary>
    internal Carbon.Abstractions.World.IPlayerPresenceObserver? Presence { get; set; }

    private ulong _nextNetworkId = 1000UL;

    private ulong _currentTick;

    private bool _isTickDraining;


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

        _logger = dependencies.Logger ?? NullLogger.Instance;
        _npcs = dependencies.Npcs ?? NpcCatalog.Embedded;
        _shutdownDoors = dependencies.Doors;
        _skills = dependencies.Skills ?? SkillBookCatalog.Embedded;
        this.LifecycleObserver = dependencies.LifecycleObserver;
        this.WorldId = string.IsNullOrWhiteSpace(dependencies.WorldId) ? "overworld" : dependencies.WorldId;
        this.WorldKind = dependencies.WorldKind;
        this.GeneratorKind = string.IsNullOrWhiteSpace(dependencies.GeneratorKind) ? "procedural" : dependencies.GeneratorKind;
        this.WorldSeed = dependencies.WorldSeed;
        this.TileSize = dependencies.TileSize > 0f ? dependencies.TileSize : 32f;
        this.Frequency = dependencies.Frequency > 0f ? dependencies.Frequency : 0.0008f;
        this.TickRate = dependencies.TickRate > 0 ? dependencies.TickRate : (ushort)30;
        _entropy = dependencies.Entropy ?? GameplayEntropy.CreateEphemeral(this.TickRate);

        _chunkDeltaStore = dependencies.ChunkDeltaStore;
        _outboundSink = dependencies.OutboundSink;
        _time = dependencies.Time ?? TimeProvider.System;
        _economy = dependencies.Economy;
        _itemRules = dependencies.Economy?.ItemRules ?? ItemRules.LoadShippedDefaults();

        StructureCatalog structures = dependencies.StructureCatalog ?? StructureCatalog.LoadEmbedded();
        (_generator, _chunkWorld) = this.InitializeGeneratorAndWorld(structures, dependencies.SharedCaveResolver);
        Farming.FarmPlotBook farmBook = new();
        Construction.BuildRights buildRights = dependencies.SharedBuildRights ?? new Construction.BuildRights();
        CharacterWriteLedger characterWrites = _characterWrites = dependencies.CharacterWrites ?? new CharacterWriteLedger();
        _flusher = new WorldPersistenceFlusher(_chunkWorld, _chunkDeltaStore, dependencies.CharacterStore, dependencies.BuildPermissions, this.WorldId, farmBook, dependencies.FarmPlots, buildRights, characterWrites);

        _simulation = new WorldSimulation(this.TickRate, this.TileSize)
        {
            WorldPhysics = _chunkWorld,
        };
        _area = new AreaOfInterest(_players, _simulation, _outbound, this.TileSize * 24f, this.TileSize);
        _npcReach = new Actors.NpcReach(_simulation, _actorsByNetworkId, _npcs, WorldLayers.Npc);
        _occupancy = new Construction.TileOccupancy(_players, _simulation, _actorsByNetworkId, this.TileSize);
        _cooldowns = new Combat.AbilityCooldowns(_simulation, this);
        _cooldownLedger = dependencies.SharedCooldowns ?? new Combat.CooldownLedger();
        CreatureContent creatureContent = dependencies.Creatures ?? CreatureContent.LoadDefault();
        if (this.WorldKind == WorldKind.TownHub)
        {
            // Never mutate shared dependencies.Creatures.Spawning — clone with an unbounded safe zone for TownHub.
            creatureContent = creatureContent with { Spawning = creatureContent.Spawning.WithSafeZoneRadius(1_000_000f) };
        }
        else if (this.IsArenaWorld)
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
        _groundLoot = new GroundLootService(
            _simulation,
            () => _itemRules,
            () => ++_nextNetworkId,
            () => _currentTick,
            this.QueueLootVisualRefreshLocked,
            _players.GetNetworkIdOfCharacter,
            () => _economy?.Config.GroundLoot);
        _construction = new ConstructionService(
            _chunkWorld,
            structures,
            _occupancy.IsLivingEntityOnTile,
            _simulation,
            this.TileSize,
            () => _itemRules,
            _outbound,
            _flusher.DirtyChunks,
            this.AppendTileRecipientsLocked,
            (pos, item) => this.SpawnGroundLootLocked(pos, in item),
            buildRights.Table);
        _permissions = new BuildPermissionBook(buildRights);
        _doors = new DoorService(_players, _simulation, _chunkWorld, _construction, _groundLoot, _flusher, _occupancy.IsFriendlyEntityOnTile, _occupancy.IsHostileNearDoor, this.TileSize);
        _inventory = new InventoryService(
            _simulation,
            _chunkWorld.Buildings,
            this.TileSize,
            _entropy,
            () => _itemRules,
            () => _economy,
            () => _currentTick,
            _npcReach.HasCapableNpcNear,
            _groundLoot,
            _outbound,
            state => this.MarkCharacterDirtyLocked(state, inventoryChanged: true),
            this.TickRate);
        _codex = new WorldCodexCoordinator(
            _gate,
            _players,
            dependencies.CodexStore,
            _outboundSink,
            _outbound,
            _creatureCatalog,
            dependencies.Economy,
            _logger,
            _time,
            dependencies.SharedCodexCache)
        {
            Discovered = (state, deed, subject) => this.OnAchievementDeedLocked(state, deed, subject),
        };
        _lootPickup = new GroundLootPickupService(
            _simulation,
            _groundLoot,
            () => _itemRules,
            () => _currentTick,
            _outbound,
            state => this.MarkCharacterDirtyLocked(state, inventoryChanged: true),
            _codex.RecordItemDiscoveredLocked,
            state => this.IsBagLocked(state.Session.ConnectionId),
            this.ShareGoldLocked,
            this.MarkBagExchangedLocked);
        _commerce = new EconomyService(_entropy, this.TickRate, () => _economy, () => _currentTick, _groundLoot, _outbound);
        _progressionService = new CharacterProgressionService(_simulation, dependencies.Progression ?? ProgressionConfig.LoadShippedDefaults(), _creatureCatalog, () => _itemRules,
            () => _currentTick, state => this.MarkCharacterDirtyLocked(state, inventoryChanged: false), _commerce.QueueWalletSync, _entropy, () => _skills);
        _enchantHooks = new EnchantStrikeHooks(_simulation, () => _statusEffects!, _entropy, () => _currentTick, this.ResolveMonsterArchetypeLocked);
        _enchantHooks.Configure(_itemRules, BuildArchetypeByMonsterId(_creatureCatalog));
        _combat = new CombatService(_simulation, _chunkWorld, WorldLayers.Monster, _outbound, this.CollectNearbyConnectionsAroundWorldLocked,
            // The rewards are built further down, so these bind when they run.
            (attacker, monster, position) => _rewards!.OnKilled(attacker, monster, position), () => _currentTick, _enchantHooks,
            (attacker, monster, damage, killed) => _rewards!.OnDamaged(attacker, monster, damage, killed));
        _propRegrowth = new PropRegrowthService(
            _gate, _players, _simulation, _chunkWorld, dependencies.PropRegrowth ?? PropRegrowthRules.LoadEmbedded(), this.TileSize, this.TickRate,
            () => _itemRules, _outbound, _flusher.MarkTileDirty, this.AppendTileRecipientsLocked, this.IsWithinInteractRangeLocked, this, this);
        _props = new PropHarvestService(
            _simulation,
            _chunkWorld,
            this.TileSize,
            _propRegrowth.PropRegrowDelayTicksLocked,
            () => _propRegrowth.Rules.Trees,
            () => _propHarvest,
            this.TickRate,
            _entropy,
            () => _itemRules,
            () => _currentTick,
            _groundLoot,
            _construction,
            _outbound,
            _flusher.DirtyChunks,
            this.AppendTileRecipientsLocked,
            this.IsWithinInteractRangeLocked,
            this.DegradeActiveSlotDurabilityLocked,
            (state, xp) =>
            {
                this.GrantPowerAndPotentialLocked(state, xp);
                this.MarkCharacterDirtyLocked(state, inventoryChanged: false);
            })
        {
            Harvested = this.OnPropHarvestedLocked,
        };
        _projectiles = new ProjectileService(_simulation, _chunkWorld, WorldLayers.Monster, () => ++_nextNetworkId, new ProjectileHits(this));

        _needs = new NeedsService(
            _simulation,
            _chunkWorld.Buildings,
            this.TileSize,
            () => _itemRules,
            () => _economy,
            dependencies.NeedsConfig,
            dependencies.FoodCatalog,
            _entropy);
        _stamina = new StaminaService(_simulation, dependencies.Stamina ?? StaminaConfig.LoadShippedDefaults(), _outbound);
        _statusEffects = new StatusEffectService(_simulation, this.TickRate, dependencies.StatusEffects, _creatureCatalog, _entropy);
        _protection = new Players.PlayerProtection(_simulation, _statusEffects, this.TickRate, () => _currentTick);
        _linger = new Players.LingerService(
            _players, this, !this.IsArenaWorld && !this.IsWarWorld, this.TickRate, () => _currentTick);
        _actions = new PlayerActionService(
            _simulation,
            this.TickRate,
            WorldLayers.Monster,
            WorldLayers.Player,
            () => _itemRules,
            () => _currentTick,
            _outbound,
            _combat,
            _projectiles,
            _props,
            _inventory,
            _needs,
            _stamina,
            new PlayerActionHost(this),
            _entropy,
            () => _skills,
            _statusEffects,
            () => _progressionService.Config);
        _oxygen = new OxygenService(_simulation, _chunkWorld, _statusEffects, _outbound, this.IsAboardLocked);
        _playerEntry = new PlayerEntryService(_simulation, () => _itemRules, () => _economy, () => _races, _progressionService, _needs, _statusEffects, _inventory, _commerce);
        _weatherRules = dependencies.Weather;
        _creatures.Ai.GetDetectionScale = this.DetectionScaleAt;
        _statsSnapshots = new PlayerStatsSnapshotBuilder(_simulation, _progressionService, _needs, () => _currentTick, this.TickRate, () => _skills);
        _persistence = new CharacterPersistenceService(_simulation, _needs, _statusEffects, _time, characterWrites);
        _chat = new WorldChat.WorldChatService(_players, _simulation, _outbound, _progressionService, this, this);
        _updates = new PlayerUpdateReplicator(_outbound, _area, _statsSnapshots, _chat, _outboundSink, () => _itemRules, this);
        _power = new Progression.PowerAwardService(_simulation, _progressionService, _updates);
        _commandExecutor = new WorldCommandExecutor(this);
        _treasureLedger = new TreasureHuntLedger(_gate, dependencies.TreasureStore);
        _playerTrade = new PlayerTradeService(_players, _simulation, this.TileSize, this.TickRate, () => _currentTick, () => _itemRules, _outbound, this.OnPlayerTradedLocked, _logger,
            state => _persistence.IsHeld(state.SourceCharacter.Id), () => this.Notices as Carbon.Abstractions.Chat.IChatBlockList);
        _duels = new Duels.DuelService(_players, _simulation, _statusEffects, this.TileSize, this.TickRate, this.WorldKind != WorldKind.TownHub && !this.IsArenaWorld, () => _currentTick,
            connectionId => _playerTrade.TryGetSession(connectionId, out _) || _guildVault!.IsBusy(connectionId), () => this.Notices as Carbon.Abstractions.Chat.IChatBlockList, this.OnDuelStartedLocked, _outbound)
        {
            Won = state => this.OnAchievementDeedLocked(state, AchievementDeed.DuelWon),
            Doors = _shutdownDoors,
        };
        _trade = new TradeService(_entropy.TraderStockKey, _players, _simulation, _actorsByNetworkId, () => _economy, _outbound, _time, () => _currentTick, s => this.MarkCharacterDirtyLocked(s), dependencies.TraderStock, this.StageOf, this.IsBagLocked);
        _furnaces = new FurnaceService(
            _players,
            _simulation,
            _chunkWorld,
            _construction.Permissions,
            this.TileSize,
            this.TickRate,
            () => _itemRules,
            _outbound,
            _groundLoot,
            _flusher.MarkTileDirty,
            this.ReplicateFurnaceLitLocked,
            this.OnBagExchangedWithChunkLocked,
            this.IsBagLocked);
        _chests = new ChestService(
            _players,
            _simulation,
            _chunkWorld,
            _construction.Permissions,
            this.TileSize,
            this.TickRate,
            () => _itemRules,
            _outbound,
            _groundLoot,
            _flusher.MarkTileDirty,
            this.OnBagExchangedWithChunkLocked,
            this.IsBagLocked,
            _entropy,
            () => _currentTick,
            (tx, ty) => _crypts!.IsCryptChestBossLocked(tx, ty),
            (tx, ty) => _guildVault!.IsGuildChest(tx, ty));
        HeldCharacterSettlement settlement = _settlement = new(
            _players, _simulation, _persistence, characterWrites, _outbound, _groundLoot, () => _itemRules,
            s => this.MarkCharacterDirtyLocked(s, inventoryChanged: true), () => _currentTick,
            this.SaveHarvestBeforeHoldLockedAsync,
            () => _saves!.SaveExchangesAsync());
        _auction = new Auction.AuctionWorldService(
            _players, _simulation, _persistence, settlement, () => _itemRules, () => _economy, _npcReach.IsNearAuctioneer,
            this.IsPerishableFoodLocked, s => this.MarkCharacterDirtyLocked(s, inventoryChanged: true), this.IsBagLocked, () => _currentTick);
        _mail = new Mail.MailWorldService(
            _players, _simulation, _persistence, settlement, () => _itemRules, this.IsNearMailboxLocked,
            this.IsPerishableFoodLocked, s => this.MarkCharacterDirtyLocked(s, inventoryChanged: true), this.IsBagLocked, () => _currentTick);
        _guildVault = new GuildVaultWorldService(
            this.WorldId,
            _players,
            _simulation,
            _chunkWorld,
            this.TileSize,
            _persistence,
            settlement,
            () => _itemRules,
            s => this.MarkCharacterDirtyLocked(s, inventoryChanged: true),
            this.IsBagLocked,
            () => _currentTick);
        _crypts = new CavernCryptCoordinator(
            this.RollCryptTreasureMapLocked,
            _chunkWorld,
            _players,
            this,
            _monsterIdByArchetype,
            () => _economy?.Treasure?.Settings.CryptRefillHours ?? 0f,
            _time,
            _simulation,
            _actorsByNetworkId,
            _chests,
            _entropy,
            () => _itemRules.ItemCatalog,
            () => _currentTick,
            this.TileSize,
            WorldLayers.Monster);
        _construction.SetStructureLifecycleCallbacks(_chests.OnStructureRemovedLocked, this.OnStructureCompletedLocked);
        _defence = new DefenceGrounds(_chunkWorld, _construction.Permissions, _flusher.MarkTileDirty)
        {
            RadiusTiles = _construction.Catalog.Rules.Defence.PlotRadiusTiles,
        };
        _construction.Grounds = _defence;
        VillageMaterializer villages = new(_chunkWorld, VillageBuildingCatalog.Default, _construction.Catalog);
        _settlements = new SettlementNpcSpawner(_simulation, _chunkWorld, _actorsByNetworkId, () => ++_nextNetworkId, this.TileSize, this.TickRate, DefaultEntityRadius, WorldLayers.Player, WorldLayers.Monster, WorldLayers.Npc, villages, _flusher.DirtyChunks, _npcs, (tx, ty, role, sx, sy, seeded) => _chests.SeedVillageChestLocked(tx, ty, role, sx, sy, seeded));
        _wanderer = new WanderingTraderService(_entropy.WanderingTraderKey, _players, _simulation, _settlements, _actorsByNetworkId, this.WorldKind == WorldKind.Overworld ? _generator.Landmarks : null, () => _economy, _outbound, _time, this.TileSize);
        _seasons = new Seasons.SeasonService(_players, _simulation, _settlements, _actorsByNetworkId, this.WorldKind == WorldKind.TownHub && !this.IsWarWorld, () => _economy, _outbound, _time, dependencies.SharedSeasonSwitch ?? new Seasons.SeasonSwitch(),
            _gate, _entropy, _groundLoot, _codex, () => _itemRules, this.TickRate, this, this);
        _cavePortals = new Carbon.Maps.Caverns.CavePortalStreamer(_chunkWorld, _crypts.SeedCavernChestLocked);
        AppBounties.BountyService? defaultBounties = dependencies.SharedBountyService
            ?? (dependencies.BountyStore is not null
                ? new AppBounties.BountyService(
                    _entropy,
                    dependencies.BountyStore,
                    AppBounties.BountyBoardPolicy.FromCatalogs(_creatureCatalog, _itemRules.ItemCatalog, creatureContent.Spawning))
                : null);
        _worldBounties = new WorldBountyCoordinator(
            _gate,
            _players,
            _simulation,
            _chunkWorld,
            _environment,
            () => _currentTick,
            this.TickRate,
            this.TileSize,
            () => _itemRules,
            this.IsBagLocked,
            power => _economy?.Config.Bounty.GetGoldCap(this.StageOf(power)) ?? long.MaxValue,
            _outbound,
            this.MarkCharacterDirtyLocked,
            this.GrantPowerAndPotentialLocked,
            (pos, drop, owner) => this.SpawnOwnedRewardLocked(pos, in drop, owner),
            _logger,
            _commands,
            this,
            defaultBounties,
            dependencies.SharedBountyProgress)
        {
            Claimed = state => this.OnAchievementDeedLocked(state, AchievementDeed.BountyClaimed),
        };
        if (this.WorldKind == WorldKind.TownHub && !this.IsWarWorld)
        {
            _settlements.SpawnSkyhavenHub();
        }
        _replication = new AoiReplicator(_simulation, _outbound, this.TileSize * 24f, DefaultEntityRadius, new SpawnIdentityLookup(_players, _actorsByNetworkId, _groundLoot, _projectiles, () => _itemRules, this.TickRate, this.TryResolvePetIdentity).Resolve);
        _creatures.Spawner.ViewHalfExtent = _replication.ViewRadius + SpatialAoiTracker.DefaultExitMargin;

        // ADR-111: the features that are classes of their own.
        _fastTravel = new FastTravel.FastTravelService(
            _gate, _players, _simulation, _chunkWorld, this.TileSize, this.Frequency, dependencies.NameMask, _flusher.MarkTileDirty, _logger);
        _luckyWheel = new LuckyWheel.LuckyWheelService(
            _gate, _players, _simulation, _actorsByNetworkId, _npcs, () => _itemRules, () => _economy, _entropy, _outbound, _outboundSink,
            this, this, this, this);
        _weather = new Weather.WeatherService(
            _weatherRules, _players, _simulation, _chunkWorld, _environment, _statusEffects, _combat, _actorsByNetworkId, _entropy,
            _outbound, _time, this.WorldKind, this.TileSize, this.TickRate, WorldLayers.Player | WorldLayers.Monster, this, this, this, this, this);
        _arenas = new Arenas.ArenaGrounds(
            _actorsByNetworkId, _simulation, _creatures, _creatureCatalog, this.TileSize, WorldLayers.Monster, WorldLayers.Player, this);
        _tower = new Tower.TowerService(
            _gate, _players, _simulation, _actorsByNetworkId, _npcs, _statusEffects, () => _itemRules, () => _economy, _entropy, _outbound,
            _time, _logger, dependencies.TowerStore, this.IsTowerWorld, this.TileSize, this.TickRate, _arenas, this, this, this, this);
        _riftPayouts = dependencies.SharedRiftPayouts ?? new Rift.RiftPayouts();
        _rift = new Rift.RiftService(
            _gate, _players, _simulation, _actorsByNetworkId, _npcs, _statusEffects, () => _economy, _entropy, _outbound, _time, _logger,
            dependencies.RiftStore, _partyShare, this.IsRiftWorld, this.TileSize, this.TickRate, _arenas, this, this, this, this, this, _riftPayouts,
            new Rift.RiftItemRewards(() => _economy, _outbound, this, this), this);
        _treasure = new Treasure.TreasureService(
            _gate, _players, _simulation, _chunkWorld, _actorsByNetworkId, _creatures, _creatureCatalog, () => _economy, _entropy, _outbound,
            _groundLoot, _commerce, _partyShare, _treasureLedger, _logger, this.WorldId, this.WorldKind, this.TileSize, this.TickRate,
            this.Frequency, WorldLayers.Monster, WorldLayers.Player, this, this, this, this);
        _fishing = new Fishing.FishingService(
            _gate, _players, _simulation, _chunkWorld, _environment, () => _economy, () => _itemRules, _entropy, _outbound, _groundLoot,
            _codex, _combat, this.TileSize, this.TickRate, _weatherRules?.RainFishingWaitMultiplier ?? 1f, _weather, this, this, this, this,
            this, _treasure);
        _farming = new Farming.FarmingService(
            dependencies, _gate, _players, _simulation, _chunkWorld, _construction, farmBook, _commands, () => _itemRules, _codex, _entropy,
            _outbound, _time, _logger, _fishing, _defence, _weatherRules, _treasureLedger, _flusher, _persistence, this.WorldId,
            this.WorldKind, this.TileSize, this, this.TickRate, this, this, this, this, this, this.AppendTileRecipientsLocked, this);
        _baseDefence = new Defence.BaseDefenceService(
            _players, _simulation, _chunkWorld, _actorsByNetworkId, _creatures, _creatureCatalog, _construction, _defence, _furnaces,
            _farming, _progressionService, _flusher, _commerce, () => _itemRules, _entropy, _outbound, this.WorldKind,
            creatureContent.Spawning.VillageSafeMarginTiles, this.TileSize, this.TickRate, WorldLayers.Monster, WorldLayers.Player, this, this, this, this)
        {
            Doors = _shutdownDoors,
        };
        _warfield = new War.WarfieldService(
            _gate, _players, _simulation, _statusEffects, this.TileSize, this.TickRate, _outbound, _time, _logger, _playerTrade, _guildVault,
            _persistence, this, this, _baseDefence, () => this.Notices, _protection)
        {
            Doors = _shutdownDoors,
        };
        _worldBoss = new WorldBoss.WorldBossService(
            _gate, _players, _simulation, _chunkWorld, _actorsByNetworkId, _creatures, _creatureCatalog, _statusEffects,
            _progressionService, _construction.Catalog, () => _economy, () => _itemRules, _entropy, _groundLoot, _outbound, _time, _logger,
            this.WorldKind, this.IsArenaWorld, this.IsWarWorld, this.TileSize, this.TickRate, WorldLayers.Monster, WorldLayers.Player, this, this, this,
            this, this, () => this.Notices, this, this)
        {
            CountedAsKind = this.CountBossKindLocked,
        };
        _pets = new Pets.PetService(
            _gate, _players, _simulation, _chunkWorld, _actorsByNetworkId, _combat, _statusEffects, _groundLoot, _lootPickup, _partyShare,
            _creatureCatalog, _monsterIdByArchetype, creatureContent.Pets, () => _itemRules, () => ++_nextNetworkId, _entropy, _outbound,
            _time, this.IsArenaWorld, this.TileSize, this.TickRate, WorldLayers.Monster, DefaultEntityRadius, this, this, this, this, _treasure,
            this, this);

        _achievementRecorder = new Deeds.AchievementRecorder(this.IsRiftWorld);

        QuestRules quests = QuestRules.Compile(
            dependencies.Quests ?? Carbon.Progression.Quests.QuestCatalog.Embedded, _creatureCatalog, _itemRules.ItemCatalog, _npcs);
        _questService = new Quests.QuestService(
            _gate, _players, _simulation, _chunkWorld, _construction, _actorsByNetworkId, _outbound, _progressionService, () => _itemRules,
            _persistence, quests, this.IsRiftWorld, this, this, this, this, this, this);

        _partyRewards = new Parties.PartyRewards(
            _gate, _players, _simulation, _outbound, _partyShare, _progressionService, this.WorldId, this.TileSize, this, this, this);

        _boats = new Boats.BoatService(_simulation, _chunkWorld, _outbound, () => _itemRules, this);

        _mounts = new Mounts.MountService(
            _simulation, _chunkWorld, _statusEffects, _outbound, () => _itemRules, this.WorldKind, this.GeneratorKind, this, this);

        _survival = new Needs.SurvivalService(
            _gate, _players, _simulation, _chunkWorld, _needs, () => _itemRules, _statusEffects, _outbound, _codex, _actions,
            new Needs.RoomComfort(_simulation, _chunkWorld, _construction, _needs, this.TileSize), this.TileSize, this.TickRate,
            this.IsArenaWorld, this, this, this, this, this, this, this, this);

        _death = new Death.PlayerDeathService(
            _gate, _players, _simulation, _chunkWorld, _outbound, () => _economy, _actorsByNetworkId, _statusEffects, _persistence,
            _commerce, _progressionService, _duels, this.WorldKind, this.IsTowerWorld, this.IsRiftWorld, this, this, this, this, this, this, _protection);

        _statusPulses = new StatusEffects.StatusPulseService(
            _players, _simulation, _statusEffects, _oxygen, _needs, _outbound, _actorsByNetworkId, this, this, this, this, this);

        _bouts = new Bouts.BoutService(
            _simulation, _combat, _statusEffects, _enchantHooks, _progressionService, _duels, () => this.Notices, this, this, this, this, this);

        _creative = new Creative.CreativeModeService(
            _gate, _players, _simulation, () => _itemRules, _playerTrade, _outbound, _outboundSink, _statsSnapshots, _codex, _progressionService,
            DefaultEntityRadius, WorldLayers.Player, this, this, _achievementRecorder, this, this, this);
        this.ConfigureAccessPolicy(
            dependencies.SingleplayerMode,
            dependencies.SingleplayerDefaultGameMode,
            dependencies.SingleplayerCheatsOverride,
            dependencies.RoleTracker);

        Admin.AdminTargets adminTargets = new(_players, _simulation);
        Admin.WorldSelectorEvaluator selectors = new(
            this.TileSize, _simulation, _chunkWorld, _players, _actorsByNetworkId, _creatureCatalog, adminTargets);
        _admin = new Admin.WorldAdminService(
            _gate, this.WorldId, this.TileSize, _players, _simulation, _chunkWorld, _generator, _environment, _progressionService, this, adminTargets,
            new Admin.WorldAdminNavigationService(this.WorldId, this.TileSize, _simulation, _chunkWorld, adminTargets, selectors, this, this, this),
            new Admin.WorldAdminInventoryService(_simulation, _outbound, () => _itemRules, _groundLoot, adminTargets, this, this, this, this),
            new Admin.WorldAdminCombatService(
                this.TileSize, WorldLayers.Monster, WorldLayers.Player, _simulation, _chunkWorld, _players, _actorsByNetworkId, _creatureCatalog, _creatures,
                _statusEffects, adminTargets, selectors, this, this, this, this, _creative),
            new Admin.WorldAdminEnvironmentService(this.TickRate, _environment, _players, _outbound, this));

        _enchanting = new Enchanting.EnchantingService(
            _gate, _players, _simulation, _inventory, _updates, _area, _outbound, _outboundSink, () => _itemRules, _progressionService, this, this);
        _sockets = new Sockets.SocketService(
            _gate, _players, _simulation, _inventory, _updates, _outbound, _outboundSink, _progressionService, this, this, this, this);
        _wallets = new Commerce.PlayerWalletService(
            _gate, _players, _simulation, _inventory, _updates, _outbound, _outboundSink, _progressionService, this, this);
        _bag = new Inventory.InventoryCommandService(
            _gate, _players, _simulation, _inventory, _updates, _area, _outbound, _outboundSink, () => _itemRules, _progressionService, this, this,
            _chunkWorld, _codex, _power, this, _fishing, this.TileSize, this.IsArenaWorld, _chests);
        _enhancement = new Inventory.ForgeEnhancementService(
            _gate, _players, _simulation, _inventory, _updates, _area, _outbound, _outboundSink, () => _itemRules, _progressionService, this, this,
            _power, this);
        _reach = new Construction.TileReach(_players, _simulation, _chunkWorld, _construction, _combat, this.TileSize);
        _shrines = new Shrines.ShrineService(
            _players, _simulation, _chunkWorld, _reach, _statusEffects, _outbound, this, this, _time, state => _mounts.IsRidingLocked(state), this.TickRate);
        _props.YieldMultiplier = state => _statusEffects.GetHarvestYieldMultiplier(state.Entity);
        if (dependencies.ClosedArrivalGround)
        {
            _arrivalGround = new Hosting.ArrivalGround(
                this.WorldKind == WorldKind.Overworld ? this.SpawnTile : null, this.CaveResolver, _construction.Catalog);
        }

        _building = new Construction.BuildingService(
            _gate, _players, _simulation, _construction, _permissions, _doors, _reach, _area, _outbound, _outboundSink,
            () => _itemRules, _stamina, this, _flusher, this, this,
            new Construction.PlayerMaterialSource(_construction, _simulation, _groundLoot, _outbound, this, _chests, this), this.TileSize, this.TickRate,
            this.IsBuildingForbidden);
        _harvest = new Props.PropHarvestCommandService(
            _gate, _chunkWorld, _props, _reach, _cooldowns, _stamina, _needs, _area, _updates, _outbound, _outboundSink,
            () => _itemRules, this, this, this.TickRate, this.IsBuildingForbidden);
        _chunkDeltas = new Replication.ChunkDeltaServer(
            _gate, _players, _simulation, _chunkWorld, _settlements, _cavePortals, _flusher, _logger, this, this.TileSize, this.TickRate,
            ChunkRequestReach);

        _damage = new Combat.PlayerDamageService(
            _players, _simulation, _actorsByNetworkId, _progressionService, _combat, _duels, _actions, _statusEffects, _creatures,
            _creatureCatalog, _projectiles, _chunkWorld, WorldLayers.Monster, this, this, this);
        _projectileImpacts = new Combat.ProjectileImpactService(
            _players, _simulation, _combat, _statusEffects, _entropy, _damage, this, this, this, DefaultEntityRadius);
        _skillStatuses = new Combat.SkillStatusService(_simulation, _statusEffects, _entropy, this);

        _monsterSpawns = new Monsters.MonsterSpawnService(
            _simulation, _actorsByNetworkId, _creatures, _creatureCatalog, _chunkWorld, _statusEffects, _progressionService, _entropy,
            _outbound, _area, () => _economy, () => ++_nextNetworkId, this, this, this, this.IsArenaWorld, this.TileSize, WorldLayers.Monster, WorldLayers.Player);

        _rewards = new Combat.MonsterRewardService(
            _simulation, _actorsByNetworkId, _progressionService, _commerce, _environment, _creatures, _entropy, () => _itemRules, _partyShare,
            _worldBounties, _codex, _lifecycleEvents, () => this.LifecycleObserver is not null, _monsterIdByArchetype, this, _power, this, this,
            this, this, this, this.WorldId, this.TickRate, this.IsArenaWorld,
            (archetypeId, home) => _crypts.OnMonsterDiedLocked(archetypeId, home));
        _siege = new Construction.MonsterSiegeService(
            _simulation, _actorsByNetworkId, _chunkWorld, _construction, _defence, _combat, this, () => _worldBoss.NetworkId, this.TickRate, this.TileSize);

        _saves = new Persistence.WorldSaveService(
            _gate, _players, _trade, _treasureLedger, _persistence, _flusher, _worldBounties, _codex, _tower, _rift, _farming, this, _time,
            () => this.War?.Saves,
            _logger);

        _worldBoss.PrepareSites();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthoritativeWorld"/> class.
    /// </summary>
    /// <param name="worldSeed">Procedural world seed. Public (clients mirror terrain from it), so it seeds terrain only, never a gameplay roll.</param>
    /// <param name="tileSize">Tile size in world units.</param>
    /// <param name="frequency">Terrain noise frequency.</param>
    /// <param name="tickRate">Fixed simulation tick rate.</param>
    /// <param name="chunkDeltaRepo">Chunk delta persistence.</param>
    /// <param name="characterStore">Character persistence.</param>
    /// <param name="outboundSink">Outbound packet sink.</param>
    /// <param name="time">Optional time provider.</param>
    /// <param name="needsConfig">Survival needs tuning (<c>needs.json</c>); defaults to built-in values.</param>
    /// <param name="foodCatalog">Edible items (<c>food.json</c>); defaults to none, so no item is eaten.</param>
    /// <param name="economy">Optional data-driven economy (items, loot, currencies).</param>
    /// <param name="structureCatalog">Optional data-driven building catalog.</param>
    /// <param name="creatures">Monster catalog and spawning config; defaults to <see cref="CreatureContent.LoadDefault"/> (<c>resources/config</c>).</param>
    /// <param name="progression">Character progression tuning (<c>progression.json</c>, ADR-021); defaults to the shipped copy.</param>
    /// <param name="traderStock">Trader sales store (ADR-025); defaults to in memory.</param>
    /// <param name="entropy">
    /// Secret source of every gameplay roll (ADR-026); defaults to a random secret that lives only in this process.
    /// </param>
    /// <param name="statusEffects">Status effect definitions (<c>status_effects.json</c>, ADR-029); defaults to the shipped copy.</param>
    /// <param name="stamina">Stamina tuning (<c>stamina.json</c>, ADR-033); defaults to the shipped copy.</param>
    /// <param name="logger">Diagnostics (chunk delta rows dropped at boot, ADR-039); defaults to none.</param>
    /// <param name="propRegrowth">Natural prop regrowth (<c>props.json</c>, ADR-040); defaults to the shipped copy.</param>
    /// <param name="buildPermissions">Optional build/door permission repository (ADR-046 D6); defaults to in-memory only.</param>
    public AuthoritativeWorld(
        ulong worldSeed,
        float tileSize,
        float frequency,
        ushort tickRate,
        IChunkDeltaStore chunkDeltaRepo,
        ICharacterStore characterStore,
        IWorldOutboundSink outboundSink,
        TimeProvider? time = null,
        NeedsConfig? needsConfig = null,
        FoodCatalog? foodCatalog = null,
        GameEconomy? economy = null,
        StructureCatalog? structureCatalog = null,
        CreatureContent? creatures = null,
        ProgressionConfig? progression = null,
        ITraderStockStore? traderStock = null,
        GameplayEntropy? entropy = null,
        StatusEffectCatalog? statusEffects = null,
        StaminaConfig? stamina = null,
        ILogger? logger = null,
        PropRegrowthRules? propRegrowth = null,
        IBuildPermissionStore? buildPermissions = null)
        : this(new AuthoritativeWorldDependencies
        {
            WorldSeed = worldSeed,
            TileSize = tileSize,
            Frequency = frequency,
            TickRate = tickRate,
            ChunkDeltaStore = chunkDeltaRepo,
            CharacterStore = characterStore,
            OutboundSink = outboundSink,
            Time = time,
            NeedsConfig = needsConfig,
            FoodCatalog = foodCatalog,
            Economy = economy,
            StructureCatalog = structureCatalog,
            Creatures = creatures,
            Progression = progression,
            TraderStock = traderStock,
            Entropy = entropy,
            StatusEffects = statusEffects,
            Stamina = stamina,
            Logger = logger,
            PropRegrowth = propRegrowth,
            BuildPermissions = buildPermissions,
        })
    {
    }

    /// <summary>Gets the world zone identifier (ADR-050).</summary>
    public string WorldId { get; }

    /// <summary>Gets the ruleset classification of this world zone (ADR-050).</summary>
    public WorldKind WorldKind { get; }

    /// <summary>ADR-050 D1: a TownHub is a safe zone — no combat, no building, no harvesting.</summary>
    private bool IsSafeZoneWorld => this.WorldKind == WorldKind.TownHub;

    /// <summary>Gets the terrain generator key (ADR-050).</summary>
    public string GeneratorKind { get; }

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
                _skills = skills;
            }
            _economy = economy;
            _itemRules = economy?.ItemRules ?? _itemRules;
            _enchantHooks.Configure(_itemRules, BuildArchetypeByMonsterId(_creatureCatalog));
            _needs.Reconfigure(needsConfig, foodCatalog);
            if (races is not null)
            {
                _races = races;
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
                _propHarvest = propHarvest;
            }

            _codex.RebuildMetadata(_creatureCatalog, _economy);
        }
    }

    /// <summary>Gets the playable races the server validates looks against (ADR-042).</summary>
    public RaceCatalog Races
    {
        get
        {
            lock (_gate)
            {
                return _races;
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

    internal Task WaitForCodexHydrationAsync() => _codex.WaitForPendingHydrationsAsync();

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
                return _economy;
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
                return _itemRules;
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
    internal FurnaceService Furnaces => _furnaces;

    /// <summary>Test seam: player-to-player trade (ADR-059).</summary>
    internal PlayerTradeService PlayerTrades => _playerTrade;

    /// <summary>Test seam: the wandering trader (ADR-089).</summary>
    internal WanderingTraderService Wanderer => _wanderer;

    internal ProjectileService Projectiles => _projectiles;

    internal StatusEffectService StatusRules => _statusEffects;

    /// <summary>Gets or sets the chat system-line API that mirrors trade requests in chat (ADR-058 D9, ADR-059 D10).</summary>
    public Carbon.Abstractions.Chat.ISystemNoticeService? Notices { get; set; }

    /// <summary>Test seam: the players in this world.</summary>
    internal PlayerRegistry Players => _players;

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
                return _currentTick;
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
        IReadOnlyList<TraderStockRecord> sales = await _trade.ReadSalesAsync(ct).ConfigureAwait(false);
        IReadOnlyList<FarmPlotRecord> plots = await _farming.ReadFarmPlotsAsync(ct).ConfigureAwait(false);
        lock (_gate)
        {
            _trade.ImportSalesLocked(sales);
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
                    domainDelta = ChunkDelta.Deserialize(deltas[i].Payload, _currentTick, _chunkWorld.Generator.Structures);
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

                if (domainDelta.LeftOutStructureCount > 0 && _logger.IsEnabled(LogLevel.Warning))
                {
                    _logger.LogWarning(
                        "Left out {Count} stored structures of chunk ({ChunkX}, {ChunkY}): structures.json does not know their kind.",
                        domainDelta.LeftOutStructureCount,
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
            this.PopulateWorldContentAroundLocked(originSpawn);

            // ADR-096 D8: a restart cancels battles; what broke is built again before the furnaces are counted.
            _farming.ImportFarmPlotsLocked(plots, _baseDefence.CancelSavedDefenceLocked());

            // ADR-053: furnaces that were smelting when the world was saved carry on.
            _furnaces.RebuildLocked();
            _chests.RebuildLocked();
            _doors.CloseAutoOpenedLocked();

            // Last: who is watered takes the plots, the sprinklers built again and the rights, which the host loaded before this.
            _farming.RestoreSprinklersLocked();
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
            state.Companion.IsDirty = !state.Pets.IsEmpty;
            _commerce.QueueWalletSync(state);
            this.EnterQuestLocked(state);
            _shrines.SendSnapshotLocked(state);
            _treasure.ResendLocked(connectionId, characterId);

            if (look is { } wanted && !state.SourceCharacter.Look.Equals(wanted) && _races.Check(in wanted) == CharacterLookStatus.Valid)
            {
                state.SourceCharacter = state.SourceCharacter with { Look = wanted, UpdatedAtUtc = _time.GetUtcNow() };
                state.RaceModifiers = _races.GetStatModifiers(wanted);
                this.RecomputeDerivedStatsLocked(state);
                this.MarkCharacterDirtyLocked(state, inventoryChanged: false);
            }

            player = state;
            environment = _environment.Snapshot(_currentTick);
            outcome = this.DescribeEntryLocked(state, position);
        }

        _outboundSink.SendWorldEnvironment(connectionId, in environment);
        _codex.ResendStatus(player);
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
            _currentTick,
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

    /// <summary>Ends every session of the character in this world. Its state stays pending here.</summary>
    internal bool EndSessionsOf(Guid characterId)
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

            return connections.Count > 0;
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
            _farming.OweUnsavedPlotsLocked(snapshot, exchanged);
        }
    }

    /// <summary>Spawns the record. <paramref name="unsaved"/> says the store does not hold it yet.</summary>
    internal EnterWorldOutcome Admit(ulong connectionId, CharacterRecord character, CharacterLook? look, bool unsaved)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (look is { } wanted && !character.Look.Equals(wanted) && _races.Check(in wanted) == CharacterLookStatus.Valid)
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
            bool invalidHubPos = this.WorldKind == WorldKind.TownHub && (
                (character.PositionX == 0f && character.PositionY == 0f) ||
                _chunkWorld.Generator.SampleTile(
                    (int)MathF.Floor(character.PositionX / this.TileSize),
                    (int)MathF.Floor(character.PositionY / this.TileSize)).IsSolid);
            Vector2 spawnPos = _debugSpawnPosition
                ?? (diedBeforeLogout || invalidHubPos ? _chunkWorld.SpawnWorldPosition : new Vector2(character.PositionX, character.PositionY));
            _chunkWorld.UpdateAroundPosition(spawnPos, chunkRadius: StreamChunkRadius, evictionRadius: 8, stream: connectionId);
            this.PopulateWorldContentAroundLocked(spawnPos);

            ulong networkId = ++_nextNetworkId;
            Entity entity = _simulation.SpawnNetworkEntity(networkId, spawnPos, DefaultEntityRadius);
            // Players swim and dive: deep water does not block them (ADR-032 D10); it still blocks land creatures.
            _simulation.Entities.SetCollider(entity, SwimmingColliders.AsSwimmer(new Collider2D(ColliderKind.Circle, DefaultEntityRadius, default, false, WorldLayers.Player, uint.MaxValue)));
            _simulation.Entities.SetVelocity(entity, new Velocity2D(0f, 0f, 5f));
            _simulation.Entities.SetComponent(entity, default(SpawnAnchorComponent));
            if (this.WorldKind != WorldKind.TownHub)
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
            this.EnforceEntryGameModeLocked(connectionId, playerState);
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

            PetService.AdmitLocked(playerState, character.Pets);
            _players.Add(playerState);
            _settlement.RestoreGoldRoom(playerState);
            this.Achievements?.SetCreative(character.Id, playerState.IsCreative);
            this.AttachWarFighterLocked(playerState);
            _replication.Track(connectionId);
            _worldBounties.OnPlayerEntered(
                character.Id,
                Math.Max(1, _environment.ComputeDayNumber(_currentTick, this.TickRate)));
            _codex.SeedEntryStateLocked(playerState, spawnBiome);
            this.EnterQuestLocked(playerState);
            _shrines.SendSnapshotLocked(playerState);
            enteredPlayer = playerState;
            if (refunded || diedBeforeLogout || completedTraining || unsaved)
            {
                this.MarkCharacterDirtyLocked(playerState, inventoryChanged: false);
            }

            initialEnvironment = _environment.Snapshot(_currentTick);
            joinedNight = _creatures.Spawner.IsNight;
            joinedBloodMoon = _environment.ActiveNightEvent == NightEventKind.BloodMoon
                && _environment.NightEventPhase == NightEventPhase.Active;
            outcome = this.DescribeEntryLocked(playerState, spawnPos);
        }

        _outboundSink.SendWorldEnvironment(connectionId, in initialEnvironment);
        _codex.StartHydration(enteredPlayer);
        this.StartTreasureLoad(connectionId, enteredPlayer);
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
            if (_players.ContainsConnection(connectionId))
            {
                _replication.Track(connectionId);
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
        bool safeZone = this.IsSafeZoneWorld && !this.IsWarWorld;
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead ||
                (safeZone && !this.IsHoldingFireworkLocked(state, abilitySlot)))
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

                this.QueueStatsSyncLocked(state, ref immediateSync, ref cooldownBuffer, ref dispatchImmediate);
            }

            this.DispatchImmediateStatsSync(connectionId, dispatchImmediate, in immediateSync, cooldownBuffer.Items);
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
                    this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
                    if (_isTickDraining)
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
                    this.EnqueueEquipmentBroadcastLocked(state, pos);
                    _combat.QueueSkillCast(pos, Vector2.UnitX, state.Session.PlayerNetworkId, (byte)SkillCatalog.VitalSurgeId);
                }

                this.QueueStatsSyncLocked(state, ref immediateSync, ref cooldownBuffer, ref dispatchImmediate);
            }

            if (hasSlotChange)
            {
                Span<(ushort, ItemSlot)> singleSlot = [consumedSlotChange];
                _updates.SendSlots(connectionId, singleSlot);
            }

            this.DispatchImmediateStatsSync(connectionId, dispatchImmediate, in immediateSync, cooldownBuffer.Items);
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
                   _itemRules.Items.TryGet(slot.ItemId, out ItemArchetype? def) &&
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

                this.QueueStatsSyncLocked(state, ref immediateSync, ref cooldownBuffer, ref dispatchImmediate);
            }

            this.DispatchImmediateStatsSync(connectionId, dispatchImmediate, in immediateSync, cooldownBuffer.Items);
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

                this.QueueStatsSyncLocked(state, ref immediateSync, ref cooldownBuffer, ref dispatchImmediate);
            }

            this.DispatchImmediateStatsSync(connectionId, dispatchImmediate, in immediateSync, cooldownBuffer.Items);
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
        this.WakeLocked(state);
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

        _furnaces.RemoveViewerLocked(connectionId);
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
        this.WakeLocked(state);
        _cooldowns.Keep(_cooldownLedger, state.SourceCharacter.Id, state.Entity, this.TickRate, _time.GetUtcNow());
        _persistence.SnapshotOnLeave(state);
        _farming.ReplaceOwedLocked(state.SourceCharacter);
        // After the snapshot: it must hold the values from before the war (ADR-097).
        this.War?.RemoveLocked(state);
        this.LeaveTreasureLocked(state.SourceCharacter.Id);
        _worldBounties.OnPlayerRemovedLocked(state.SourceCharacter.Id);
        _codex.OnPlayerRemovedLocked(state);
        this.RemovePetLocked(state);
        _furnaces.RemoveViewerLocked(connectionId);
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
            if (_persistence.IsHeld(state.SourceCharacter.Id) || _persistence.IsOwedElsewhere(state.SourceCharacter.Id))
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
            if (this.IsTowerWorld)
            {
                _arenas.Forget(connectionId);
                this.AbandonTowerRunLocked(charId);
            }

            // ADR-106 D7: likewise out of a rift, which is leaving the run.
            if (this.IsRiftWorld)
            {
                _arenas.Forget(connectionId);
                this.AbandonRiftLocked(charId);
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
                this.MarkCharacterDirtyLocked(state, inventoryChanged: false);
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
            _farming.HoldTransferLocked(transferredRecord);
        }

        await this.FlushTreasureAsync(ct).ConfigureAwait(false);
        await this.SaveRiftProgressAsync(ct).ConfigureAwait(false); // Before the wallet it paid into.
        await _farming.SaveTransferredCharacterAsync(transferredRecord, ct).ConfigureAwait(false);
        await _worldBounties.FlushCharacterDirtyAsync(transferredRecord.Id, ct).ConfigureAwait(false);
        await _codex.FlushCharacterDirtyAsync(transferredRecord.Id, ct).ConfigureAwait(false);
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

    private void PopulateWorldContentAroundLocked(Vector2 worldPos)
    {
        _settlements.PopulateAround(worldPos, radius: 2);
        int centerChunkX = Chunk2D.ToChunkCoord((int)MathF.Floor(worldPos.X / this.TileSize));
        int centerChunkY = Chunk2D.ToChunkCoord((int)MathF.Floor(worldPos.Y / this.TileSize));
        _ = _cavePortals.EnsureAroundChunkRadius(centerChunkX, centerChunkY, StreamChunkRadius, _flusher.DirtyChunks);
    }

    /// <summary>Checks whether the player bound to <paramref name="connectionId"/> stands within interaction reach of <paramref name="tileX"/>, <paramref name="tileY"/>.</summary>
    public bool IsNearPortalTile(ulong connectionId, int tileX, int tileY, float maxRadiusTiles = 4.5f)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                return false;
            }

            Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
            float cx = (tileX + 0.5f) * this.TileSize;
            float cy = (tileY + 0.5f) * this.TileSize;
            float maxDist = maxRadiusTiles * this.TileSize;
            float dx = pos.X - cx;
            float dy = pos.Y - cy;
            return ((dx * dx) + (dy * dy)) <= (maxDist * maxDist);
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
        this.War?.FailPendingCommands();
        lock (_gate)
        {
            // No more ticks: end duels so the final flush saves restored players, and let the lingering leave.
            _duels.CancelAllLocked();
            _linger.CloseLocked();
        }

        this.FailPendingLuckyWheelSpins();
        this.FailPendingTowerPayments();
        this.FailNearbyLookups();
        this.FailPendingAdminActions();
    }

    /// <inheritdoc/>
    public bool StopBackgroundBuilds(TimeSpan timeout) =>
        (_generator as ProceduralWorldGenerator)?.StopBackgroundBuilds(timeout) ?? true;

    // Reads the tuning on every call: a hot reload replaces it.
    private int StageOf(ulong power) => _progressionService.Config.GetEquivalentStage(power);

    private void MarkCharacterDirtyLocked(PlayerState state, bool inventoryChanged = true)
    {
        _persistence.MarkDirty(state, inventoryChanged);
        if (inventoryChanged)
        {
            _codex.RecordInventoryItemsLocked(state);
        }

        this.RefreshQuestLocked(state);
    }

    // What a felled prop drops reaches the bag, so the bag is saved together with the chunk that no longer holds the prop.
    private void OnPropHarvestedLocked(PlayerState state)
    {
        _persistence.MarkDirty(state, inventoryChanged: false);
        _persistence.MarkExchanged(state.SourceCharacter.Id);
        this.OnAchievementDeedLocked(state, AchievementDeed.PropHarvested);
    }

    private void MarkBagExchangedLocked(PlayerState state) => _persistence.MarkExchanged(state.SourceCharacter.Id);

    // A chest or furnace move on its own starts no save: it only waits to be saved with its other side.
    private void OnBagExchangedWithChunkLocked(PlayerState state)
    {
        this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
        _persistence.MarkExchanged(state.SourceCharacter.Id);
    }

    private void RecomputeDerivedStatsLocked(PlayerState state) => _progressionService.RecomputeDerivedStats(state);

    // Chests, shops, letters, crafting and pickups move items without saying so: compare what is held and worn.
    private void SyncGearLocked(PlayerState state)
    {
        GearSignature gear = GearSignature.Of(state);
        if (gear != state.StatsGear)
        {
            this.RecomputeDerivedStatsLocked(state);
            state.IsStatsDirty = true;
        }

        if (gear != state.LookGear && _simulation.Entities.HasTransform(state.Entity))
        {
            this.EnqueueEquipmentBroadcastLocked(state, _simulation.Entities.GetTransform(state.Entity).Position);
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
        this.RecomputeDerivedStatsLocked(state);
        this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
        _persistence.MarkTraded(state.SourceCharacter.Id);
        this.EnqueueStatsSyncLocked(state, leveledUp: false);
        this.OnAchievementDeedLocked(state, AchievementDeed.TradeCompleted);
        if (_simulation.Entities.HasTransform(state.Entity))
        {
            this.EnqueueEquipmentBroadcastLocked(state, _simulation.Entities.GetTransform(state.Entity).Position);
        }
    }

    /// <inheritdoc/>
    public bool IsBagFrozen(ulong connectionId) =>
        _playerTrade.IsBagFrozen(connectionId) ||
        // ADR-097 D5: nothing is used up or changed in a guild war.
        (_players.TryGetByConnection(connectionId, out PlayerState? fighter) && fighter.Bout is War.WarFighter);

    /// <summary>
    /// Gets whether nothing may move between this character and a place saved apart from it (another character, a chest, a
    /// furnace, the ground, a trader, a bounty): it is in a running trade or a duel, or a guild vault commit holds its saves
    /// (ADR-085 D5), so the two sides would not be saved together.
    /// </summary>
    public bool IsBagLocked(ulong connectionId) =>
        _playerTrade.IsBagFrozen(connectionId) ||
        (_players.TryGetByConnection(connectionId, out PlayerState? state) && (state.Bout is not null || _persistence.IsHeld(state.SourceCharacter.Id) ||
            _persistence.IsOwedElsewhere(state.SourceCharacter.Id)));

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
                _currentTick = (ulong)Math.Round(seconds * this.TickRate);
            }

            int staged = (overrides.UseTreeStages ? this.StageTreesAroundLocked(spawnX, spawnY) : 0) +
                (overrides.UsePlantedGrove ? this.PlantGroveLocked(spawnX, spawnY) : 0);
            if (overrides.UseFurnace)
            {
                this.PlaceDebugFurnaceLocked(spawnX, spawnY);
            }

            if (overrides.UseFarmField)
            {
                _farming.PlantDebugFarmLocked(spawnX, spawnY);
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
        ItemCatalog items = _itemRules.ItemCatalog;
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
        delta.SetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), in loaded);
        _furnaces.RebuildLocked();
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
