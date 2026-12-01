// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Threading;
using System;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Inventory;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Props;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Smelting;
using Carbon.Application.World.Stamina;
using Carbon.Application.World.StatusEffects;
using Carbon.Application.World.Water;
using Carbon.Combat.Cooldowns;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Progression;
using Carbon.Items.Races;
using Carbon.Items.Serialization;
using Carbon.Items.Systems;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;
using Carbon.Maps.Settlements;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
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
public sealed partial class AuthoritativeWorld : IAuthoritativeWorld, IWorldCommandHandlers
{
    /// <summary>Chunks streamed around each player, on each axis (the client requests the same ring).</summary>
    private const int StreamChunkRadius = 2;

    /// <summary>
    /// Chunks around its own chunk a player may request, on each axis (audit SA-10): the stream radius plus one chunk of
    /// slack for the client's predicted position and requests in flight across a chunk boundary or a teleport.
    /// </summary>
    internal const int ChunkRequestReach = StreamChunkRadius + 1;
    private const float DefaultEntityRadius = 7f;
    private const uint PlayerLayer = 1U;
    private const uint MonsterLayer = 2U;
    private const uint NpcLayer = 4U;
    private const int PlayerInventoryCapacity = PlayerInventoryLayout.TotalCapacity;
    private const uint AttackAbilityId = PlayerActionService.AttackAbilityId;
    private const uint SkillAbilityIdBase = PlayerActionService.SkillAbilityIdBase;

    private readonly Lock _gate = new();
    private readonly ILogger _logger;
    private readonly WorldCommandQueue _commands = new();
    private readonly WorldCommandExecutor _commandExecutor;
    private readonly TradeService _trade;
    private readonly FurnaceService _furnaces;
    private readonly PlayerTradeService _playerTrade;
    private readonly IWorldGenerator _generator;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly ConstructionService _construction;
    private readonly InventoryService _inventory;
    private readonly EconomyService _commerce;
    private readonly CombatService _combat;
    private readonly PropHarvestService _props;
    private readonly SettlementNpcSpawner _settlements;
    private readonly PlayerActionService _actions;
    private readonly PlayerMaterialAdapter _playerMaterials;
    private readonly WorldSimulation _simulation;
    private readonly AoiReplicator _replication;
    private readonly IChunkDeltaStore _chunkDeltaStore;
    private readonly ICharacterStore _characterStore;
    private readonly IBuildPermissionStore? _buildPermissionStore;
    private readonly IWorldOutboundSink _outboundSink;
    private readonly TimeProvider _time;
    private readonly NeedsService _needs;
    private readonly StaminaService _stamina;
    private GameEconomy? _economy;
    private ItemRules _itemRules;

    private readonly PlayerRegistry _players = new();
    private readonly Dictionary<ulong, NpcActorMeta> _actorsByNetworkId = new();
    private readonly GroundLootService _groundLoot;
    private readonly ProjectileService _projectiles;
    private readonly MonsterCatalog _creatureCatalog;
    private readonly EnchantStrikeHooks _enchantHooks;
    private readonly Entity[] _thornsScratch = new Entity[1];
    private readonly CharacterProgressionService _progressionService;
    private readonly CreatureSystems _creatures;
    private readonly HashSet<long> _dirtyChunks = new();
    private readonly CharacterPersistence _persistence;
    private readonly GameplayEntropy _entropy;
    private readonly StatusEffectService _statusEffects;
    private readonly OxygenService _oxygen;

    // Reusable scratch buffers (zero per-tick heap allocations under steady state).
    // Outbound replication, staged under _gate during the tick and dispatched after it (OutboundTickBuffer).
    private readonly OutboundTickBuffer _outbound = new();
    private readonly List<ulong> _aoiRecipientsScratch = new(64);
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _mutationSlotScratch = new(8);
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _spoiledSlotsScratch = new(8);
    private readonly List<CooldownEntry> _immediateCooldownScratch = new(16);
    private readonly List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)> _respawnedPropsScratch = new(16);
    private readonly List<DoorActor> _doorActorsScratch = new(8);
    private readonly List<(ulong OwnerId, ulong GuestId, bool Allow)> _pendingPermissionWrites = [];
    private readonly List<ulong> _killedByTrapScratch = new(4);
    private readonly Func<int, int, bool> _isPropTileBlocked;
    private readonly Func<int, int, bool> _isPropTileWatched;
    private readonly Func<int, int, bool> _isDoorBlocked;
    private PropRegrowthRules _propRegrowth;
    private RaceCatalog _races = RaceCatalog.LoadShippedDefaults();
    private readonly Entity[] _combatHitScratch = new Entity[32];

    private ulong _nextNetworkId = 1000UL;
    private ulong _currentTick;
    private bool _isTickDraining;

    private const int StackCooldownCap = 32;
    private const int StackRecipientCap = 64;
    private const int StackSlotCap = 16;

    // Audit SA-10: chunk requests refused since the last warning, and the earliest tick of the next warning.
    private long _refusedChunkRequests;
    private ulong _nextChunkRefusalLogTick;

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
        _propRegrowth = dependencies.PropRegrowth ?? PropRegrowthRules.LoadEmbedded();
        this.WorldId = string.IsNullOrWhiteSpace(dependencies.WorldId) ? "overworld" : dependencies.WorldId;
        this.WorldKind = dependencies.WorldKind;
        this.GeneratorKind = string.IsNullOrWhiteSpace(dependencies.GeneratorKind) ? "procedural" : dependencies.GeneratorKind;
        this.WorldSeed = dependencies.WorldSeed;
        this.TileSize = dependencies.TileSize > 0f ? dependencies.TileSize : 32f;
        this.Frequency = dependencies.Frequency > 0f ? dependencies.Frequency : 0.0008f;
        this.TickRate = dependencies.TickRate > 0 ? dependencies.TickRate : (ushort)30;
        _entropy = dependencies.Entropy ?? GameplayEntropy.CreateEphemeral(this.TickRate);

        _chunkDeltaStore = dependencies.ChunkDeltaStore;
        _characterStore = dependencies.CharacterStore;
        _buildPermissionStore = dependencies.BuildPermissions;
        _outboundSink = dependencies.OutboundSink;
        _time = dependencies.Time ?? TimeProvider.System;
        _economy = dependencies.Economy;
        _itemRules = dependencies.Economy?.ItemRules ?? ItemRules.LoadShippedDefaults();

        StructureCatalog structures = dependencies.StructureCatalog ?? StructureCatalog.LoadEmbedded();
        (_generator, _chunkWorld) = this.InitializeGeneratorAndWorld(structures);

        _playerMaterials = new PlayerMaterialAdapter(this);
        _simulation = new WorldSimulation(this.TickRate, this.TileSize)
        {
            WorldPhysics = _chunkWorld,
        };
        CreatureContent creatureContent = dependencies.Creatures ?? CreatureContent.LoadDefault();
        if (this.WorldKind == WorldKind.TownHub)
        {
            // Never mutate shared dependencies.Creatures.Spawning — use a fresh default instance for TownHub.
            creatureContent = CreatureContent.LoadDefault();
            creatureContent.Spawning.SafeZoneRadius = 1_000_000f;
        }
        _creatureCatalog = creatureContent.Catalog;
        _creatures = RegisterCreatureSystems(_simulation, creatureContent, _chunkWorld, _entropy, this.TileSize, new ServerAttackEffects(this));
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
            this.IsLivingEntityOnTileLocked,
            _simulation,
            this.TileSize,
            () => _itemRules,
            _outbound,
            _dirtyChunks,
            this.AppendTileRecipientsLocked,
            (pos, item) => this.SpawnGroundLootLocked(pos, in item));
        _inventory = new InventoryService(
            _simulation,
            _chunkWorld.Buildings,
            this.TileSize,
            _entropy,
            () => _itemRules,
            () => _economy,
            () => _currentTick,
            this.HasNearbyNpcWithCapabilityLocked,
            _groundLoot,
            _outbound,
            state => this.MarkCharacterDirtyLocked(state, inventoryChanged: true),
            this.TickRate);
        _commerce = new EconomyService(_entropy, this.TickRate, () => _economy, () => _currentTick, _groundLoot, _outbound);
        _progressionService = new CharacterProgressionService(_simulation, dependencies.Progression ?? ProgressionConfig.LoadShippedDefaults(), _creatureCatalog, () => _itemRules,
            () => _currentTick, state => this.MarkCharacterDirtyLocked(state, inventoryChanged: false), _commerce.QueueWalletSync, _entropy);
        _enchantHooks = new EnchantStrikeHooks(_simulation, () => _statusEffects!, _entropy, () => _currentTick, this.ResolveMonsterArchetypeLocked);
        _enchantHooks.Configure(_itemRules, BuildArchetypeByMonsterId(_creatureCatalog));
        _combat = new CombatService(_simulation, _chunkWorld, MonsterLayer, _outbound, this.CollectNearbyConnectionsAroundWorldLocked, this.OnMonsterKilledLocked, () => _currentTick, _enchantHooks);
        _isPropTileBlocked = this.IsPropTileBlockedLocked;
        _isPropTileWatched = this.IsPropTileWatchedLocked;
        _isDoorBlocked = this.IsDoorTileBlockedLocked;
        _props = new PropHarvestService(
            _simulation,
            _chunkWorld,
            this.TileSize,
            this.PropRegrowDelayTicksLocked,
            () => _propRegrowth.Trees,
            this.TickRate,
            _entropy,
            () => _itemRules,
            () => _currentTick,
            _groundLoot,
            _construction,
            _outbound,
            _dirtyChunks,
            this.AppendTileRecipientsLocked,
            this.IsWithinInteractRangeLocked,
            this.DegradeActiveSlotDurabilityLocked,
            (state, xp) =>
            {
                this.GrantExperienceLocked(state, xp, out _);
                this.MarkCharacterDirtyLocked(state, inventoryChanged: false);
            });
        VillageMaterializer villages = new(_chunkWorld, VillageBuildingCatalog.Default, _construction.Catalog);
        _settlements = new SettlementNpcSpawner(_simulation, _chunkWorld, _actorsByNetworkId, () => ++_nextNetworkId, this.TileSize, this.TickRate, DefaultEntityRadius, PlayerLayer, MonsterLayer, NpcLayer, villages, _dirtyChunks);
        if (this.WorldKind == WorldKind.TownHub)
        {
            _settlements.SpawnSkyhavenHub();
        }
        _projectiles = new ProjectileService(_simulation, _chunkWorld, MonsterLayer, () => ++_nextNetworkId, new ProjectileHits(this));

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
        _actions = new PlayerActionService(
            _simulation,
            this.TickRate,
            MonsterLayer,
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
            _entropy);
        _statusEffects = new StatusEffectService(_simulation, this.TickRate, dependencies.StatusEffects, _creatureCatalog, _entropy);
        _oxygen = new OxygenService(_simulation, _chunkWorld, _statusEffects, _outbound);
        _persistence = new CharacterPersistence(_simulation, _needs, _statusEffects, _time);
        _commandExecutor = new WorldCommandExecutor(this);
        _playerTrade = new PlayerTradeService(_players, _simulation, this.TileSize, this.TickRate, () => _currentTick, () => _itemRules, _outbound, this.OnPlayerTradedLocked, _logger);
        _trade = new TradeService(_gate, _entropy.TraderStockKey, _players, _simulation, _actorsByNetworkId, () => _economy, _outbound, _time, () => _currentTick, s => this.MarkCharacterDirtyLocked(s), dependencies.TraderStock, _playerTrade.IsBagFrozen);
        _furnaces = new FurnaceService(
            _players,
            _simulation,
            _chunkWorld,
            this.TileSize,
            this.TickRate,
            () => _itemRules,
            _outbound,
            _groundLoot,
            (x, y) => _dirtyChunks.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y))),
            this.ReplicateFurnaceLitLocked,
            s => this.MarkCharacterDirtyLocked(s, inventoryChanged: true),
            _playerTrade.IsBagFrozen);
        _replication = new AoiReplicator(_simulation, _outbound, this.TileSize * 24f, DefaultEntityRadius, this.ResolveSpawnIdentityLocked);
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
    public void ApplyGameData(
        GameEconomy? economy,
        NeedsConfig needsConfig,
        FoodCatalog foodCatalog,
        ProgressionConfig? progression = null,
        StatusEffectCatalog? statusEffects = null,
        StaminaConfig? stamina = null,
        WaterRules? water = null,
        PropRegrowthRules? propRegrowth = null,
        RaceCatalog? races = null)
    {
        ArgumentNullException.ThrowIfNull(needsConfig);
        ArgumentNullException.ThrowIfNull(foodCatalog);
        lock (_gate)
        {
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

            _progressionService.Reconfigure(progression, _players.Values);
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
                _propRegrowth = propRegrowth;
            }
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
    public PropRegrowthRules PropRegrowth
    {
        get
        {
            lock (_gate)
            {
                return _propRegrowth;
            }
        }
    }

    /// <summary>Gets trading with village traders (ADR-025).</summary>
    public IWorldTradeService Trade => _trade;

    /// <inheritdoc/>
    public IWorldSmeltingService Smelting => _furnaces;

    /// <inheritdoc/>
    public IWorldPlayerTradeService PlayerTrade => _playerTrade;

    /// <summary>Gets the status effect definitions the simulation currently runs on (ADR-029; immutable, swapped atomically).</summary>
    public StatusEffectCatalog StatusEffects => _statusEffects.Catalog;

    /// <summary>Gets the progression tuning the simulation currently runs on (an immutable snapshot, swapped atomically).</summary>
    public ProgressionConfig Progression => _progressionService.Config;

    /// <summary>Gets the economy the simulation currently runs on.</summary>
    public GameEconomy? Economy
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
    public StaminaConfig StaminaConfig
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
    public NeedsConfig NeedsConfig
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
    public FoodCatalog FoodCatalog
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

    /// <summary>Gets the simulation, for tests that drive entities directly (kill and respawn guards).</summary>
    internal WorldSimulation Simulation => _simulation;

    /// <summary>Gets the streamed chunk world (tests read chunk deltas through it).</summary>
    internal ChunkWorld2D Chunks => _chunkWorld;

    /// <summary>Test seam: the furnaces (ADR-053).</summary>
    internal FurnaceService Furnaces => _furnaces;

    /// <summary>Test seam: player-to-player trade (ADR-059).</summary>
    internal PlayerTradeService PlayerTrades => _playerTrade;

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

    /// <summary>Hydrates persisted chunk deltas and trader state from storage into the world before accepting players.</summary>
    public async Task InitializeFromStoreAsync(CancellationToken ct = default)
    {
        IReadOnlyList<PersistedChunkDelta> deltas = await _chunkDeltaStore.LoadAllAsync(ct).ConfigureAwait(false);
        await _trade.LoadAsync(ct).ConfigureAwait(false);
        lock (_gate)
        {
            for (int i = 0; i < deltas.Count; i++)
            {
                if (!string.Equals(deltas[i].WorldId, this.WorldId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                ChunkDelta domainDelta;
                try
                {
                    domainDelta = ChunkDelta.Deserialize(deltas[i].Payload, _currentTick);
                }
                catch (FormatException ex)
                {
                    // ADR-039: a row in a retired format, or a corrupt one, is dropped, so the chunk comes back from its
                    // baseline. Boot never fails on a stored row.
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

                _chunkWorld.ImportDelta(domainDelta);
            }

            Vector2 originSpawn = _chunkWorld.SpawnWorldPosition;
            _chunkWorld.UpdateAroundPosition(originSpawn, chunkRadius: StreamChunkRadius, evictionRadius: 8);
            _settlements.PopulateAround(originSpawn, radius: 2);

            // ADR-053: furnaces that were smelting when the world was saved carry on.
            _furnaces.RebuildLocked();
        }
    }

    /// <inheritdoc/>
    public byte GetZoneTier(float positionX, float positionY) =>
        WorldProgression.GetZoneTier(
            this.WorldSeed,
            (int)MathF.Floor(positionX / this.TileSize),
            (int)MathF.Floor(positionY / this.TileSize));

    /// <inheritdoc/>
    public EnterWorldOutcome TryEnterWorld(ulong connectionId, CharacterRecord character)
    {
        ArgumentNullException.ThrowIfNull(character);

        lock (_gate)
        {
            if (_players.ContainsConnection(connectionId))
            {
                _ = this.RemovePlayerLocked(connectionId);
            }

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
            _settlements.PopulateAround(spawnPos, radius: 2);

            ulong networkId = ++_nextNetworkId;
            Entity entity = _simulation.SpawnNetworkEntity(networkId, spawnPos, DefaultEntityRadius);
            // Players swim and dive: deep water does not block them (ADR-032 D10); it still blocks land creatures.
            _simulation.Entities.SetCollider(entity, SwimmingColliders.AsSwimmer(new Collider2D(ColliderKind.Circle, DefaultEntityRadius, default, false, PlayerLayer, uint.MaxValue)));
            _simulation.Entities.SetVelocity(entity, new Velocity2D(0f, 0f, 5f));
            _simulation.Entities.SetComponent(entity, default(SpawnAnchorComponent));
            if (this.WorldKind != WorldKind.TownHub)
            {
                _creatures.Spawner.RequestScan();
            }

            InventoryContainer inventory = new(PlayerInventoryCapacity);
            character = CharacterPersistence.LoadInventory(character, inventory);
            _ = CharacterPersistence.ClampDurability(_itemRules, inventory);

            ushort startLevel = (ushort)Math.Min(Math.Max(Math.Max((ushort)1, character.Level), _debugStartLevel), _progressionService.Config.MaxLevel);
            byte selectedSlot = character.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount ? character.SelectedHotbarSlot : (byte)0;
            CharacterProgressionState startProg = CharacterPersistence.LoadProgression(character);
            bool refunded = _progressionService.RefundIfOverBudget(startLevel, startProg);

            StatBlock? raceModifiers = _races.GetStatModifiers(character.Look);
            DerivedCharacterStats stats = CharacterStatCalculator.Compute(_itemRules, _progressionService.Config, startLevel, inventory, selectedSlot, startProg, raceModifiers);
            float startHp = diedBeforeLogout ? stats.MaxHealth : MathF.Min(stats.MaxHealth, MathF.Max(1f, character.CurrentHealth));
            _simulation.Entities.SetHealth(entity, new HealthComponent(startHp, stats.MaxHealth));
            _simulation.Entities.SetComponent(entity, _needs.Restore(character));
            _statusEffects.Restore(entity, character.StatusEffects, _needs.Config);
            if (_debugStatusEffects.Length > 0)
            {
                _statusEffects.Restore(entity, _debugStatusEffects, _needs.Config, persistedOnly: false);
            }

            _statusEffects.MirrorPoisonIntoNeeds(entity);
            if (diedBeforeLogout)
            {
                _statusEffects.Clear(entity);
                _needs.ResetAfterDeath(entity);
            }

            byte harvestTier = _inventory.ResolveHarvestTier(inventory, selectedSlot, startLevel);

            ConnectedPlayerSession session = new(
                connectionId,
                character.AccountId,
                character.Id,
                character.Name,
                networkId,
                selectedSlot,
                harvestTier);

            float startMana = diedBeforeLogout ? stats.MaxMana : Math.Clamp(character.CurrentMana, 0f, stats.MaxMana);
            float startStamina = diedBeforeLogout ? stats.MaxStamina : Math.Clamp(character.CurrentStamina, 0f, stats.MaxStamina);

            PlayerState playerState = new(session, entity, character, inventory)
            {
                RaceModifiers = raceModifiers,
                Level = startLevel,
                Experience = character.Experience,
                Stats = stats,
                CurrentMana = startMana,
                CurrentStamina = startStamina,
                IsStatsDirty = true,
                LastSavedPosition = spawnPos,
                Wallet = _economy is null
                    ? new Wallet(networkId)
                    : new Wallet(networkId, _economy.Config.Currencies.GoldCap, _economy.Config.Currencies.DiamondCap),
                LootPity = new LootPityState(Math.Max(0, character.DiamondPity)),
            };
            playerState.Wallet.Restore(
                Math.Clamp(character.Gold, 0L, playerState.Wallet.GoldCap),
                Math.Clamp(character.Diamonds, 0L, playerState.Wallet.DiamondCap),
                character.WalletSequence);
            _commerce.QueueWalletSync(playerState);
            startProg.CopyTo(playerState.Progression);

            _players.Add(playerState);
            _replication.Track(connectionId);
            if (refunded || diedBeforeLogout)
            {
                this.MarkCharacterDirtyLocked(playerState, inventoryChanged: false);
            }

            return new EnterWorldOutcome(
                OpStatus.Ok,
                networkId,
                this.WorldSeed,
                GeneratorVersion,
                this.TileSize,
                this.Frequency,
                spawnPos.X,
                spawnPos.Y,
                _currentTick,
                this.TickRate,
                character.Look,
                selectedSlot,
                startLevel,
                character.Experience,
                _progressionService.Config.GetXpToNextLevel(startLevel),
                startHp,
                stats.MaxHealth,
                startMana,
                stats.MaxMana,
                startStamina,
                stats.MaxStamina,
                stats.Defense,
                (byte)character.Class,
                character.Flags,
                (ulong)playerState.Progression.UnlockedSkillMask,
                CharacterProgressionBinaryCodec.GetOrSerializeShared(playerState.Progression),
                this.WorldId,
                this.WorldKind,
                this.GeneratorKind);
        }
    }

    /// <inheritdoc/>
    public bool LeaveWorld(ulong connectionId)
    {
        lock (_gate)
        {
            return this.RemovePlayerLocked(connectionId);
        }
    }

    /// <summary>Resolves the active session bound to a transport connection.</summary>
    public bool TryGetSessionByConnection(ulong connectionId, out ConnectedPlayerSession? session)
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

        lock (_gate)
        {
            if (_players.TryGetByConnection(connectionId, out PlayerState? state) && !state.IsDead)
            {
                state.PendingDirection = direction;
                state.IsPendingSprint = sprint;
                state.IsPendingJump |= jump;
                state.LastClientTick = clientTick;
                state.HasPendingInput = true;
            }
        }
    }

    /// <inheritdoc/>
    public OpStatus EnqueueAttackInput(ulong connectionId, ulong targetNetworkId, Vector2 aimWorldPosition, byte abilitySlot)
    {
        if (!float.IsFinite(aimWorldPosition.X) || !float.IsFinite(aimWorldPosition.Y))
        {
            return OpStatus.Invalid;
        }

        if (this.IsSafeZoneWorld)
        {
            return OpStatus.Forbidden;
        }

        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead)
            {
                return OpStatus.Forbidden;
            }

            state.HasPendingAttack = true;
            state.PendingAttackTargetId = targetNetworkId;
            state.PendingAttackAim = aimWorldPosition;
            state.PendingAttackAbility = abilitySlot;
            return OpStatus.Ok;
        }
    }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitAllocateCharacterPointAsync(ulong connectionId, PointAllocationKind kind, ushort targetId, byte amount = 1) =>
        _commands.SubmitAsync(WorldCommandKind.AllocateCharacterPoint, connectionId, (ushort)kind, targetId, amount);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitEquipSkillAsync(ulong connectionId, byte slotIndex, ushort skillId) =>
        _commands.SubmitAsync(WorldCommandKind.EquipSkillSlot, connectionId, slotIndex, skillId, 0);

    /// <summary>
    /// Allocates unspent attribute or skill mastery points. Synchronous form used by the tick and tests; handlers use
    /// <see cref="SubmitAllocateCharacterPointAsync"/> (ADR-017).
    /// </summary>
    public OpStatus TryAllocateCharacterPoint(ulong connectionId, PointAllocationKind kind, ushort targetId, byte amount = 1)
    {
        int requested = Math.Clamp((int)amount, 1, 10);
        PlayerStatsSnapshot immediateSync = default;
        Span<CooldownEntry> cooldownStack = stackalloc CooldownEntry[StackCooldownCap];
        CooldownEntry[]? cooldownRented = null;
        int cooldownCount = 0;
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

                CharacterProgressionState prog = state.Progression;
                if (kind == PointAllocationKind.Attribute)
                {
                    OpStatus allocStatus = _progressionService.TryAllocateAttribute(state, (PrimaryAttributeId)targetId, requested);
                    if (allocStatus != OpStatus.Ok)
                    {
                        return allocStatus;
                    }
                }
                else if (kind == PointAllocationKind.Skill)
                {
                    if (!SkillCatalog.Skills.TryGet(targetId, out SkillDefinition? skillDef))
                    {
                        return OpStatus.Invalid;
                    }

                    if (!SkillCatalog.CanRaceAccessSkill(
                        skillDef,
                        state.SourceCharacter.Look.RaceId,
                        state.Level,
                        state.SourceCharacter.Class,
                        state.SourceCharacter.Flags,
                        prog.UnlockedSkillMask))
                    {
                        return OpStatus.Forbidden;
                    }

                    ushort unspentSkills = CharacterProgressionPolicy.GetUnspentSkillPoints(state.Level, prog);
                    byte curRank = prog.GetSkillRank(targetId);
                    if (curRank == 0)
                    {
                        if (!skillDef.IsPassive || state.Level < skillDef.MinLevel)
                        {
                            // ADR-048: active skills require a Skill Scroll at Rank 0->1; passive masteries unlock with SP once level-eligible.
                            return OpStatus.Forbidden;
                        }
                    }

                    if (curRank >= skillDef.MaxRank)
                    {
                        return OpStatus.Conflict;
                    }

                    ushort remainingSp = unspentSkills;
                    byte nextRank = curRank;
                    for (int step = 0; step < requested && nextRank < skillDef.MaxRank; step++)
                    {
                        if (!CharacterProgressionPolicy.CanUpgradeSkill(skillDef, nextRank, state.Level, remainingSp, out int stepCost))
                        {
                            break;
                        }

                        remainingSp = (ushort)(remainingSp - stepCost);
                        nextRank++;
                    }

                    if (nextRank == curRank)
                    {
                        return OpStatus.Conflict;
                    }

                    prog.SetSkillRank(targetId, nextRank);
                    state.IsStatsDirty = true;
                    this.MarkCharacterDirtyLocked(state, inventoryChanged: false);
                }
                else
                {
                    return OpStatus.Invalid;
                }

                this.QueueStatsSyncLocked(state, ref immediateSync, cooldownStack, ref cooldownRented, ref cooldownCount, ref dispatchImmediate);
            }

            this.DispatchImmediateStatsSync(connectionId, dispatchImmediate, in immediateSync, cooldownStack, cooldownRented, cooldownCount);
            return OpStatus.Ok;
        }
        finally
        {
            if (cooldownRented is not null)
            {
                ArrayPool<CooldownEntry>.Shared.Return(cooldownRented);
            }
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
        Span<CooldownEntry> cooldownStack = stackalloc CooldownEntry[StackCooldownCap];
        CooldownEntry[]? cooldownRented = null;
        int cooldownCount = 0;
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

                if (skillId != 0)
                {
                    if (!SkillCatalog.Skills.TryGet(skillId, out SkillDefinition? equipDef) || equipDef.IsPassive)
                    {
                        return OpStatus.Invalid;
                    }

                    if (state.Progression.GetSkillRank(skillId) == 0)
                    {
                        return OpStatus.Forbidden;
                    }
                }

                state.Progression.SetEquippedSkill(slotIndex, skillId);
                state.IsStatsDirty = true;
                this.MarkCharacterDirtyLocked(state, inventoryChanged: false);

                this.QueueStatsSyncLocked(state, ref immediateSync, cooldownStack, ref cooldownRented, ref cooldownCount, ref dispatchImmediate);
            }

            this.DispatchImmediateStatsSync(connectionId, dispatchImmediate, in immediateSync, cooldownStack, cooldownRented, cooldownCount);
            return OpStatus.Ok;
        }
        finally
        {
            if (cooldownRented is not null)
            {
                ArrayPool<CooldownEntry>.Shared.Return(cooldownRented);
            }
        }
    }

    private bool RemovePlayerLocked(ulong connectionId)
    {
        // ADR-059: a trade in progress is cancelled while the player is still listed; nothing has moved yet.
        _playerTrade.RemovePlayerLocked(connectionId);
        if (!_players.TryRemove(connectionId, out PlayerState? state))
        {
            return false;
        }

        _persistence.SnapshotOnLeave(state);
        _furnaces.RemoveViewerLocked(connectionId);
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
        out float leaveY)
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

            Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
            leaveX = pos.X;
            leaveY = pos.Y;
            Guid charId = state.SourceCharacter.Id;

            if (!this.RemovePlayerLocked(connectionId))
            {
                snapshot = null;
                return false;
            }

            _ = _persistence.TryGetPending(_players.Values, charId, out snapshot);
            return snapshot is not null;
        }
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
    public bool StopBackgroundBuilds(TimeSpan timeout) =>
        (_generator as ProceduralWorldGenerator)?.StopBackgroundBuilds(timeout) ?? true;

    private void MarkCharacterDirtyLocked(PlayerState state, bool inventoryChanged = true) =>
        _persistence.MarkDirty(state, inventoryChanged);

    /// <summary>Resolves what a replicated entity is: a player (name, look, gear), an NPC, a loot stack or a projectile.</summary>
    private SpawnIdentity ResolveSpawnIdentityLocked(ulong networkId)
    {
        if (_players.TryGetByNetworkId(networkId, out PlayerState? state))
        {
            EquipmentLook look = EquipmentLook.Of(state, _itemRules.Enchantments);
            return new SpawnIdentity(
                EntityKind.Player,
                state.Session.CharacterName,
                0,
                look.HeadId,
                look.ChestId,
                look.LegsId,
                look.FeetId,
                look.WeaponId,
                look.Level,
                0,
                look.WeaponUpgrade,
                Look: state.SourceCharacter.Look,
                WeaponEnchantLines: look.WeaponEnchantLines,
                ArmorFx: look.ArmorFx);
        }

        if (_actorsByNetworkId.TryGetValue(networkId, out NpcActorMeta meta))
        {
            return SpawnIdentity.Unknown with
            {
                Kind = meta.Kind,
                Name = meta.Name,
                Archetype = meta.ArchetypeId,
                HeadId = meta.HeadId,
                ChestId = meta.ChestId,
                LegsId = meta.LegsId,
                FeetId = meta.FeetId,
                WeaponId = meta.WeaponId,
                Level = meta.Level,
                WeaponUpgrade = meta.WeaponUpgrade,
                MonsterRank = meta.Rank,
            };
        }

        if (_groundLoot.TryGetSpawnIdentity(networkId, this.TickRate, out SpawnIdentity lootIdentity))
        {
            return lootIdentity;
        }

        return _projectiles.TryGet(networkId, out ProjectileState projMeta)
            ? SpawnIdentity.Unknown with { Kind = EntityKind.Projectile, Name = string.Empty, Archetype = projMeta.VisualArchetype }
            : SpawnIdentity.Unknown;
    }

    private void RecomputeDerivedStatsLocked(PlayerState state) => _progressionService.RecomputeDerivedStats(state);

    /// <summary>Gets the monster archetype of <paramref name="networkId"/> (0 when it is not a monster or NPC).</summary>
    private ushort ResolveMonsterArchetypeLocked(ulong networkId) =>
        _actorsByNetworkId.TryGetValue(networkId, out NpcActorMeta meta) ? meta.ArchetypeId : (ushort)0;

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
        this.EnqueueStatsSyncLocked(state, leveledUp: false);
        if (_simulation.Entities.HasTransform(state.Entity))
        {
            this.EnqueueEquipmentBroadcastLocked(state, _simulation.Entities.GetTransform(state.Entity).Position);
        }
    }

    /// <inheritdoc/>
    public bool IsBagFrozen(ulong connectionId) => _playerTrade.IsBagFrozen(connectionId);

    private void EnqueueEquipmentBroadcastLocked(PlayerState state, Vector2 worldPos)
    {
        this.CollectNearbyConnectionsAroundWorldLocked(worldPos, _aoiRecipientsScratch);
        if (_aoiRecipientsScratch.Count == 0)
        {
            return;
        }

        int offset = _outbound.Pending.Recipients.Count;
        for (int i = 0; i < _aoiRecipientsScratch.Count; i++)
        {
            _outbound.Pending.Recipients.Add(_aoiRecipientsScratch[i]);
        }

        EquipmentLook look = EquipmentLook.Of(state, _itemRules.Enchantments);
        _outbound.Pending.EquipmentChanges.Add(new OutboundEquipmentChange(
            offset,
            _aoiRecipientsScratch.Count,
            look.NetworkId,
            look.HeadId,
            look.ChestId,
            look.LegsId,
            look.FeetId,
            look.WeaponId,
            look.WeaponUpgrade,
            look.Level,
            look.MaxHealth,
            look.WeaponEnchantLines,
            look.ArmorFx));
    }

    private PlayerStatsSnapshot BuildPlayerStatsSnapshotLocked(PlayerState state, bool clearLevelUpPending)
    {
        HealthComponent hp = _simulation.Entities.HasHealth(state.Entity)
            ? _simulation.Entities.GetHealth(state.Entity)
            : new HealthComponent(100f, state.Stats.MaxHealth);
        uint xpNext = _progressionService.Config.GetXpToNextLevel(state.Level);
        bool leveledUp = state.HasLeveledUpPending;
        if (clearLevelUpPending)
        {
            state.HasLeveledUpPending = false;
        }

        ushort unspentStats = _progressionService.Config.GetUnspentStatPoints(state.Level, state.Progression);
        ushort unspentSkills = CharacterProgressionPolicy.GetUnspentSkillPoints(state.Level, state.Progression);
        byte[] progBlob = CharacterProgressionBinaryCodec.GetOrSerializeShared(state.Progression);

        return new PlayerStatsSnapshot(
            state.Level,
            state.Experience,
            xpNext,
            hp.Current,
            hp.Max,
            state.CurrentMana,
            state.Stats.MaxMana,
            state.CurrentStamina,
            state.Stats.MaxStamina,
            state.Stats.Defense,
            leveledUp,
            state.SourceCharacter.Flags,
            state.Progression.UnlockedSkillMask,
            unspentStats,
            unspentSkills,
            progBlob,
            _needs.BuildSnapshot(state.Entity, state.RestMode),
            state.Progression.GetOrSerializeEquippedSkillsShared());
    }

    private void CollectCooldownsLocked(PlayerState state, List<CooldownEntry> sink)
    {
        if (!_simulation.Entities.GetAttachmentStore<CooldownTracker>().TryGet(state.Entity, out CooldownTracker? tracker))
        {
            return;
        }

        float lockRem = this.GetCooldownSecondsRemaining(tracker, PlayerActionService.ActionLockAbilityId);
        if (lockRem > 0f)
        {
            sink.Add(new CooldownEntry(AbilityInputEncoding.ActionLockCooldownId, lockRem));
        }

        ReadOnlySpan<SkillDefinition> skills = SkillCatalog.Skills.All;
        for (int i = 0; i < skills.Length; i++)
        {
            ushort sid = skills[i].Id;
            float rem = this.GetCooldownSecondsRemaining(tracker, SkillAbilityIdBase + sid);
            if (rem > 0f)
            {
                sink.Add(new CooldownEntry(sid, rem));
            }
        }
    }

    private int SnapshotCooldownsLocked(PlayerState state, Span<CooldownEntry> stackBuffer, out CooldownEntry[]? rented)
    {
        _immediateCooldownScratch.Clear();
        this.CollectCooldownsLocked(state, _immediateCooldownScratch);
        return CopyScratch(_immediateCooldownScratch, stackBuffer, out rented);
    }

    private static int CopyScratch<T>(List<T> source, Span<T> stackBuffer, out T[]? rented)
    {
        int count = source.Count;
        if (count == 0)
        {
            rented = null;
            return 0;
        }

        if (count <= stackBuffer.Length)
        {
            CollectionsMarshal.AsSpan(source).CopyTo(stackBuffer);
            rented = null;
            return count;
        }

        rented = ArrayPool<T>.Shared.Rent(count);
        CollectionsMarshal.AsSpan(source).CopyTo(rented);
        return count;
    }

    private void EnqueueStatsSyncLocked(PlayerState state, bool leveledUp)
    {
        PlayerStatsSnapshot snap = this.BuildPlayerStatsSnapshotLocked(state, clearLevelUpPending: leveledUp);
        if (leveledUp)
        {
            snap = snap with { LeveledUp = true };
            this.QueueLevelUpNoticeLocked(state);
        }

        int cooldownOffset = _outbound.Pending.CooldownEntries.Count;
        this.CollectCooldownsLocked(state, _outbound.Pending.CooldownEntries);
        int cooldownCount = _outbound.Pending.CooldownEntries.Count - cooldownOffset;
        _outbound.Pending.StatsSyncs.Add(new OutboundStatsSync(state.Session.ConnectionId, snap, cooldownOffset, cooldownCount));
    }

    private float GetCooldownSecondsRemaining(CooldownTracker tracker, uint abilityId)
    {
        uint remTicks = tracker.GetRemainingTicks(abilityId, _currentTick);
        return remTicks > 0U ? (float)remTicks / this.TickRate : 0f;
    }

    private bool IsCooldownReadyLocked(Entity entity, uint abilityId) =>
        !_simulation.Entities.GetAttachmentStore<CooldownTracker>().TryGet(entity, out CooldownTracker? tracker) ||
        tracker.IsReady(abilityId, _currentTick);

    private void StartCooldownLocked(Entity entity, uint abilityId, uint durationTicks) =>
        _simulation.Entities.GetAttachmentStore<CooldownTracker>()
            .GetOrAdd(entity, static () => new CooldownTracker())
            .StartCooldown(abilityId, _currentTick, durationTicks);

    private static (int X, int Y) UnpackKey(long key) =>
        ((int)(key >> 32), (int)(uint)key);

    // Debug overrides (folded from AuthoritativeWorld.DebugOverrides.cs):
    // Developer-only overrides for the screenshot review tool: a forced spawn tile and a start hour. They come
    // from the host configuration (Debug builds only), never from a client packet.

    // Where every character enters the world while a debug spawn override is active.
    private Vector2? _debugSpawnPosition;
    private ushort _debugStartLevel; // minimum level of entering characters (CARBON_DEBUG_START_LEVEL)
    private string _debugStatusEffects = string.Empty; // effects of entering characters (CARBON_DEBUG_STATUS_EFFECTS)

    /// <summary>Gets the forced debug spawn position, if a debug override set one.</summary>
    public Vector2? DebugSpawnPosition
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
        _chunkWorld.Buildings.ForcePlaceStructure(x, y, StructureType.Furnace);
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

    private (IWorldGenerator Generator, ChunkWorld2D ChunkWorld) InitializeGeneratorAndWorld(StructureCatalog structures)
    {
        bool isHandCraftedHub = string.Equals(this.GeneratorKind, "skyhaven", StringComparison.OrdinalIgnoreCase);
        IWorldGenerator generator = isHandCraftedHub
            ? new SkyhavenGenerator(this.WorldSeed, this.Frequency, this.TileSize, structures)
            : new ProceduralWorldGenerator(this.WorldSeed, structures: structures);
        ChunkWorld2D chunkWorld = new(generator, this.TileSize, this.Frequency);
        if (isHandCraftedHub)
        {
            SkyhavenLayout.MaterializeSkyhaven(chunkWorld, structures);
        }
        else
        {
            SkyhavenLayout.MaterializeOverworldSpawnBalloon(chunkWorld, structures, chunkWorld.SpawnTile);
        }

        return (generator, chunkWorld);
    }

    private void QueueStatsSyncLocked(
        PlayerState state,
        ref PlayerStatsSnapshot immediateSync,
        Span<CooldownEntry> cooldownStack,
        ref CooldownEntry[]? cooldownRented,
        ref int cooldownCount,
        ref bool dispatchImmediate)
    {
        if (_isTickDraining)
        {
            this.EnqueueStatsSyncLocked(state, leveledUp: false);
            return;
        }

        immediateSync = this.BuildPlayerStatsSnapshotLocked(state, clearLevelUpPending: false);
        cooldownCount = this.SnapshotCooldownsLocked(state, cooldownStack, out cooldownRented);
        dispatchImmediate = true;
    }

    private void DispatchImmediateStatsSync(
        ulong connectionId,
        bool dispatchImmediate,
        in PlayerStatsSnapshot immediateSync,
        Span<CooldownEntry> cooldownStack,
        CooldownEntry[]? cooldownRented,
        int cooldownCount)
    {
        if (!dispatchImmediate)
        {
            return;
        }

        ReadOnlySpan<CooldownEntry> cooldowns = cooldownRented is not null
            ? cooldownRented.AsSpan(0, cooldownCount)
            : cooldownStack[..cooldownCount];
        IPlayerStateSink playerSink = _outboundSink;
        playerSink.SendPlayerStatsSync(connectionId, in immediateSync, cooldowns);
    }
}
