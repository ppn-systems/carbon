// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Nalix.Abstractions.Primitives;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Networking.Chat;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Networking.Commerce;
using Carbon.Desktop.Networking.PlayerTrade;
using Carbon.Desktop.Networking.Smelting;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.World;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Progression;
using Carbon.Items.Repair;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Prediction.Reconciliation;
using Carbon.Prediction.Remote;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.World;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Online-only dual-transport multiplayer client session.
/// Runs reliable transactions over <see cref="TcpSession"/> (X25519 ECDH + AEAD) and streams
/// low-latency movement/combat state over Authenticated UDP (<see cref="DatagramSession"/>),
/// with automatic TCP fallback, background UDP auto-reconnect, prediction reconciliation, and snapshot interpolation.
/// </summary>
public sealed partial class MultiplayerSession : IWorldSession
{
    private const double InterpolationDelaySeconds = 0.065;
    private const float IdleKeepAliveSeconds = 2.5f;
    private const int MaxConcurrentChunkSyncs = 4;

    private readonly DesktopOptions _options;
    private readonly SyncedItemCatalog _items = new();
    private readonly SyncedFoodCatalog _foods = new();
    private readonly SyncedProgressionConfig _progression = new();
    private readonly SyncedRaceCatalog _races = new();
    private readonly EntityNameKeys _entityNames;
    private CompositeSubscription? _tcpSubscriptions;
    private CompositeSubscription? _udpSubscriptions;
    private SessionState? _resumeState;
    private readonly ConcurrentDictionary<ulong, RemoteEntityState> _remoteEntities = new();
    private readonly DyingMonsterBuffer _dyingMonsters = new();
    private readonly ChunkDeltaRequests _chunkRequests = new();
    private readonly ConcurrentDictionary<Guid, string> _characterNames = new();
    private readonly RemoteViewBuffer _remoteViewsA = new();
    private readonly RemoteViewBuffer _remoteViewsB = new();
    private readonly List<CombatFeedbackEvent> _combatEvents = new(32);
    private readonly List<PropImpactEvent> _propImpactEvents = new(16);
    private readonly List<StrikeImpactEvent> _strikeImpactEvents = new(16);
    private readonly List<ItemBreakEvent> _itemBreakEvents = new(4);
    private readonly List<WorldVfxEvent> _vfxEvents = new(32);
    private readonly List<(int ChunkX, int ChunkY)> _dirtyChunks = new(16);
    private readonly List<string> _hudNotifications = new(16);
    private readonly MapMutationApplier _mapMutations;
    private readonly TraderSession _trading;
    private readonly DeathSession _death;
    private readonly RepairSession _repair;
    private readonly FurnaceSession _furnace;
    private readonly PlayerTradeSession _playerTrade;

    private readonly ChatSession _chat;
    private readonly SocialSession _social;
    private readonly GameplayCommandSender _commands;
    private readonly LocalPlayerState _local = new();
    private readonly InventoryContainer _inventory = new(PlayerInventoryLayout.TotalCapacity);
    private readonly PredictionReconciler _reconciler = new(128);
    private readonly SemaphoreSlim _connectGate = new(1, 1);
    private readonly SemaphoreSlim _udpGate = new(1, 1);
    private readonly SemaphoreSlim _chunkSyncGate = new(MaxConcurrentChunkSyncs, MaxConcurrentChunkSyncs);
    private readonly CancellationTokenSource _disposeCts = new();
    private readonly Lock _worldGate = new();
    private int _disposedFlag;

    /// <summary>
    /// World mutations received on network threads, applied on the main thread at the start of <see cref="Update"/> so
    /// the renderer never reads <see cref="ChunkWorld"/> while a packet is changing it (audit TS-2).
    /// </summary>
    private readonly ConcurrentQueue<WorldInboxEvent> _worldInbox = new();
    private IReadOnlyList<RemoteEntityView> _cachedRemoteViews = [];
    private bool _remoteViewsDirty = true;
    private int _remoteViewsTextVersion;

    private TcpSession? _tcpSession;
    private DatagramSession? _udpSession;
    private CancellationTokenSource? _sessionCts;
    private float _udpReconnectTimer;
    private int _udpReconnectAttempt;
    private int _udpReconnectInFlight;
    private string _reconnectHost = string.Empty;
    private ushort _reconnectPort;
    private string _lastUsername = string.Empty;
    private string _lastPassword = string.Empty;
    private Bytes32 _lastToken;
    private Guid _activeCharacterId;
    private volatile bool _autoReconnectEnabled;
    private bool _wasTcpConnectedLastFrame;
    private float _tcpReconnectTimer;
    private int _tcpReconnectAttempt;
    private int _tcpReconnectInFlight;
    private string _connectedHost = string.Empty;
    private ushort _connectedPort;
    private bool _isAuthenticated;
    private string _activeCharacterName = string.Empty;

    private ChunkWorld2D? _chunkWorld;
    private WorldSimulation? _simulation;
    private Entity _localPlayer = Entity.Null;
    private ulong _localNetworkId;
    private ulong _worldSeed;
    private string _worldId = "skyhaven";
    private WorldKind _worldKind = WorldKind.TownHub;
    private string _generatorKind = "skyhaven";
    private float _tileSize = 32f;
    private ushort _tickRate = 30;
    private uint _clientTick;
    private double _latestServerTime;
    private Vector2 _pendingServerReconcile;
    private Vector2 _pendingServerVelocity;
    private uint _pendingServerAckTick;
    private bool _hasServerReconcile;
    private Vector2 _visualOffset;
    private byte _selectedSlot;
    private Vector2 _lastAttackDir = Vector2.UnitX;
    private float _attackSwingTimer;

    private const float MinLocalFreshnessSeconds = 0.01f;
    private ushort _itemSeqId;
    private bool _wasMovingLastTick;
    private bool _pendingJumpThisTick;
    private float _idleKeepAliveTimer;
    private bool _inventoryLoaded;
    private Vector2 _localFacingDir = new(0f, 1f);
    private float _localHitFlashTimer;
    private float _damageVignetteTimer;
    private LocalStatusEffect[] _localStatusEffects = [];
    private volatile StatusEffectCatalog _statusEffectDefinitions = StatusEffectCatalog.Empty;
    private ActionState _currentAction = ActionState.None;
    private AttackComboCounter _combo;
    private float _comboClock;
    private ulong _lockedTargetNetworkId;
    private float _forgeFeedbackTimer;
    private bool _lastForgeSucceeded;
    private EnhancementOutcome _lastForgeOutcome;
    private byte _lastForgeNewLevel;
    private uint _forgeResultSerial;
    private EnchantResultView _lastEnchantResult;
    private uint _enchantResultSerial;

    /// <inheritdoc/>
    public ITraderSession Trading => _trading;

    /// <inheritdoc/>
    public IRepairSession Repair => _repair;

    /// <inheritdoc/>
    public IFurnaceSession Smelting => _furnace;

    /// <inheritdoc/>
    public IPlayerTradeSession PlayerTrade => _playerTrade;

    /// <inheritdoc/>
    public IChatSession Chat => _chat;

    /// <inheritdoc/>
    public ISocialSession Social => _social;

    /// <inheritdoc/>
    public string GetGuildTag(string playerName) => _social.GetGuildTag(playerName);

    /// <summary>
    /// Initializes a new instance of the <see cref="MultiplayerSession"/> class.
    /// </summary>
    /// <param name="options">Client runtime options.</param>
    public MultiplayerSession(DesktopOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _config = this.CreateConfigSync();
        _entityNames = new EntityNameKeys(_items);
        _mapMutations = new MapMutationApplier(_dirtyChunks, _propImpactEvents, _combatEvents, _hudNotifications);
        _trading = new TraderSession(() => this.IsReady ? _tcpSession : null, text => { lock (_worldGate) { _hudNotifications.Add(text); } });
        _death = new DeathSession(this.SendRespawnRequestAsync, id => _entityNames.Resolve(EntityKind.Monster, id, LootCurrency.None, null));
        _repair = new RepairSession(() => this.IsReady ? _tcpSession : null, text => { lock (_worldGate) { _hudNotifications.Add(text); } });
        _playerTrade = new PlayerTradeSession(() => this.IsReady ? _tcpSession : null);
        _furnace = new FurnaceSession(() => this.IsReady ? _tcpSession : null, text => { lock (_worldGate) { _hudNotifications.Add(text); } });
        _chat = new ChatSession(() => this.IsReady ? _tcpSession : null);
        _social = new SocialSession(() => this.IsReady ? _tcpSession : null);
        _commands = new GameplayCommandSender(this);
    }

    /// <inheritdoc/>
    public ChunkWorld2D ChunkWorld =>
        _chunkWorld ?? throw new InvalidOperationException("Multiplayer session has not completed EnterWorld.");

    /// <inheritdoc/>
    public WorldSimulation Simulation =>
        _simulation ?? throw new InvalidOperationException("Multiplayer session has not completed EnterWorld.");

    /// <inheritdoc/>
    public Entity LocalPlayer => _localPlayer;

    /// <inheritdoc/>
    public Vector2 LocalPlayerInterpolatedPosition
    {
        get
        {
            lock (_worldGate)
            {
                return _simulation is not null && _simulation.Entities.IsAlive(_localPlayer)
                    ? _simulation.GetInterpolatedPosition(_localPlayer) + _visualOffset
                    : Vector2.Zero;
            }
        }
    }

    /// <inheritdoc/>
    public float LocalPlayerJumpHeight
    {
        get
        {
            lock (_worldGate)
            {
                return _simulation is not null && _simulation.Entities.IsAlive(_localPlayer)
                    ? _simulation.GetInterpolatedJumpHeight(_localPlayer)
                    : 0f;
            }
        }
    }

    /// <inheritdoc/>
    public float LocalPlayerHealth => _local.Health;

    /// <inheritdoc/>
    public float LocalPlayerMaxHealth => _local.MaxHealth;

    /// <inheritdoc/>
    public ushort LocalPlayerLevel => _local.Level;

    /// <inheritdoc/>
    public uint LocalPlayerExperience => _local.Experience;

    /// <inheritdoc/>
    public uint LocalPlayerXpToNext => _local.XpToNext;

    /// <inheritdoc/>
    public float LocalPlayerMana => _local.Mana;

    /// <inheritdoc/>
    public float LocalPlayerMaxMana => _local.MaxMana;

    /// <inheritdoc/>
    public float LocalPlayerStamina => _stamina.Current;

    /// <inheritdoc/>
    public float LocalPlayerMaxStamina => _local.MaxStamina;

    /// <inheritdoc/>
    public long LocalPlayerGold => _local.Gold;

    /// <inheritdoc/>
    public long LocalPlayerDiamonds => _local.Diamonds;

    /// <inheritdoc/>
    public float LocalPlayerFood => _local.Food;

    /// <inheritdoc/>
    public float LocalPlayerMaxFood => _local.MaxFood;

    /// <inheritdoc/>
    public byte LocalPlayerHungerState => _local.HungerState;

    /// <inheritdoc/>
    public bool LocalPlayerFoodPoisoned => _local.FoodPoisoned;

    /// <inheritdoc/>
    public float LocalPlayerEatProgress => _local.EatProgress;

    /// <inheritdoc/>
    public float LocalPlayerRest => _local.Rest;

    /// <inheritdoc/>
    public float LocalPlayerMaxRest => _local.MaxRest;

    /// <inheritdoc/>
    public byte LocalPlayerRestState => _local.RestState;

    /// <inheritdoc/>
    public RestMode LocalPlayerRestMode => _local.RestMode;

    /// <inheritdoc/>
    public HeroArchetypeClass LocalPlayerClass => _local.Class;

    /// <inheritdoc/>
    public CharacterTraits LocalCharacterTraits => _local.Traits;

    /// <inheritdoc/>
    public CharacterSkillMask LocalUnlockedSkillMask
    {
        get
        {
            lock (_worldGate)
            {
                return _local.Progression.UnlockedSkillMask;
            }
        }
    }

    /// <inheritdoc/>
    public float GetSkillCooldown(ushort skillId)
    {
        lock (_worldGate)
        {
            return _local.SkillCooldowns.TryGetValue(skillId, out float cd) ? cd : 0f;
        }
    }

    /// <inheritdoc/>
    public float SkillActionLockRemaining
    {
        get
        {
            lock (_worldGate)
            {
                return _local.SkillActionLockRemaining;
            }
        }
    }

    /// <inheritdoc/>
    public float SkillActionLockDuration
    {
        get
        {
            lock (_worldGate)
            {
                return _local.SkillActionLockDuration;
            }
        }
    }

    /// <inheritdoc/>
    public ushort LocalUnspentStatPoints => _local.UnspentStatPoints;

    /// <inheritdoc/>
    public ushort LocalUnspentSkillPoints => _local.UnspentSkillPoints;

    /// <inheritdoc/>
    public ushort GetAttributePoints(PrimaryAttributeId attribute)
    {
        lock (_worldGate)
        {
            return _local.Progression.GetAttribute(attribute);
        }
    }

    /// <inheritdoc/>
    public byte GetSkillRank(ushort skillId)
    {
        lock (_worldGate)
        {
            return _local.Progression.GetSkillRank(skillId);
        }
    }

    /// <inheritdoc/>
    public ushort LocalPlayerRaceId => _local.Look.RaceId == 0 ? (ushort)1 : _local.Look.RaceId;

    /// <inheritdoc/>
    public void CopyEquippedSkillSlots(Span<ushort> destination)
    {
        lock (_worldGate)
        {
            _local.Progression.CopyEquippedSkills(destination);
        }
    }

    /// <inheritdoc/>
    public byte SelectedHotbarSlot => _selectedSlot;

    /// <inheritdoc/>
    public InventoryContainer Inventory => _inventory;

    /// <inheritdoc/>
    public Vector2 LastAttackDirection => _lastAttackDir;

    /// <inheritdoc/>
    public float AttackSwingTimer => _attackSwingTimer;

    /// <inheritdoc/>
    public Vector2 LocalFacingDirection => _localFacingDir;

    /// <inheritdoc/>
    public float LocalHitFlashTimer => _localHitFlashTimer;

    /// <inheritdoc/>
    public IReadOnlyList<LocalStatusEffect> LocalStatusEffects => _localStatusEffects;

    /// <inheritdoc/>
    public float LocalDamageVignetteTimer => _damageVignetteTimer;

    /// <inheritdoc/>
    public StatusEffectCatalog StatusEffectDefinitions => _statusEffectDefinitions;

    /// <inheritdoc/>
    public string? ResolveMonsterNameKey(ushort archetypeId) => _entityNames.Resolve(EntityKind.Monster, archetypeId, LootCurrency.None, null);

    /// <inheritdoc/>
    public ActionState CurrentAction => _currentAction;

    /// <inheritdoc/>
    public ulong LockedTargetNetworkId => _lockedTargetNetworkId;

    /// <inheritdoc/>
    public float ForgeFeedbackTimer => _forgeFeedbackTimer;

    /// <inheritdoc/>
    public bool LastForgeSucceeded => _lastForgeSucceeded;

    /// <inheritdoc/>
    public EnhancementOutcome LastForgeOutcome => _lastForgeOutcome;

    /// <inheritdoc/>
    public byte LastForgeNewLevel => _lastForgeNewLevel;

    /// <inheritdoc/>
    public uint ForgeResultSerial => Volatile.Read(ref _forgeResultSerial);

    /// <inheritdoc/>
    public EnchantResultView LastEnchantResult
    {
        get
        {
            lock (_worldGate)
            {
                return _lastEnchantResult;
            }
        }
    }

    /// <inheritdoc/>
    public uint EnchantResultSerial => Volatile.Read(ref _enchantResultSerial);

    /// <inheritdoc/>
    public void CopyInventorySlots(Span<ItemSlot> destination)
    {
        lock (_worldGate)
        {
            ReadOnlySpan<ItemSlot> source = _inventory.Slots;
            int count = Math.Min(destination.Length, source.Length);
            source[..count].CopyTo(destination);
        }
    }

    /// <inheritdoc/>
    public bool IsNearForgeStation(float maxDistance = StationReach.NpcPx)
    {
        if (!this.IsReady || _chunkWorld is null)
        {
            return false;
        }

        Vector2 playerPos = this.LocalPlayerInterpolatedPosition;
        float maxDistSq = maxDistance * maxDistance;
        lock (_worldGate)
        {
            foreach (KeyValuePair<ulong, RemoteEntityState> kvp in _remoteEntities)
            {
                RemoteEntityState s = kvp.Value;
                if (s.Kind == EntityKind.Npc &&
                    (this.GetNpcCapabilities(s.ArchetypeId) & NpcCapabilities.ForgeArtisan) != 0 &&
                    Vector2.DistanceSquared(playerPos, s.Position) <= maxDistSq)
                {
                    return true;
                }
            }

            return IsAnvilInReach(_chunkWorld.Buildings, playerPos, _tileSize);
        }
    }

    /// <summary>Returns whether an intact forge anvil stands within the server's crafting reach (<see cref="StationReach"/>).</summary>
    internal static bool IsAnvilInReach(IReadOnlyBuildingGrid buildings, Vector2 playerPos, float tileSize) =>
        StationReach.IsNearStructure(buildings, playerPos, tileSize, StructureType.ForgeAnvil, StructureType.ForgeAnvil, StationReach.StructureTiles);

    /// <inheritdoc/>
    public int GetRepairStationTier(RepairVenue venue)
    {
        RepairTable table = _items.Rules.Repair;
        if (!this.IsReady || _chunkWorld is null || venue == RepairVenue.None)
        {
            return 0;
        }

        Vector2 playerPos = this.LocalPlayerInterpolatedPosition;
        lock (_worldGate)
        {
            if (venue == RepairVenue.Blacksmith)
            {
                foreach (KeyValuePair<ulong, RemoteEntityState> kvp in _remoteEntities)
                {
                    RemoteEntityState s = kvp.Value;
                    if (s.Kind == EntityKind.Npc &&
                        (this.GetNpcCapabilities(s.ArchetypeId) & NpcCapabilities.ForgeArtisan) != 0 &&
                        Vector2.DistanceSquared(playerPos, s.Position) <= table.BlacksmithReach * table.BlacksmithReach)
                    {
                        return table.BlacksmithTier;
                    }
                }

                return 0;
            }

            int ptx = (int)MathF.Floor(playerPos.X / _tileSize);
            int pty = (int)MathF.Floor(playerPos.Y / _tileSize);
            int best = 0;
            int reach = table.StationReachTiles;
            for (int dy = -reach; dy <= reach; dy++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    if (_chunkWorld.Buildings.TryGetStructure(ptx + dx, pty + dy, out StructureTile st) && !st.IsDestroyed)
                    {
                        int tier = st.Type == StructureType.ForgeAnvil ? table.ForgeAnvilTier
                            : st.Type == StructureType.Workbench ? table.WorkbenchTier
                            : 0;
                        best = Math.Max(best, tier);
                    }
                }
            }

            return best;
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<RemoteEntityView> RemoteEntities
    {
        get
        {
            lock (_worldGate)
            {
                ILocalizer text = GameText.Current;
                if (!_remoteViewsDirty && _remoteViewsTextVersion == text.Version)
                {
                    return _cachedRemoteViews;
                }

                // Alternate between two buffers so the list returned last time is not rewritten under its reader.
                RemoteViewBuffer target = ReferenceEquals(_cachedRemoteViews, _remoteViewsA) ? _remoteViewsB : _remoteViewsA;
                target.Clear();
                double renderTime = Math.Max(0.0, _latestServerTime - InterpolationDelaySeconds);
                foreach (KeyValuePair<ulong, RemoteEntityState> kvp in _remoteEntities)
                {
                    target.Add(this.BuildRemoteView(kvp.Value, text, renderTime));
                }

                _cachedRemoteViews = target;
                _remoteViewsDirty = false;
                _remoteViewsTextVersion = text.Version;
                return _cachedRemoteViews;
            }
        }
    }

    /// <summary>Advances remote entities by one frame: dying monsters, spawn age and hit-flash decay.</summary>
    /// <param name="fdt">Frame delta in seconds.</param>
    internal void AdvanceRemoteEntityPresentation(float fdt)
    {
        lock (_worldGate)
        {
            _dyingMonsters.Advance(fdt);

            foreach (KeyValuePair<ulong, RemoteEntityState> kvp in _remoteEntities)
            {
                RemoteEntityState rs = kvp.Value;
                rs.SpawnAgeSeconds += fdt;
                if (rs.AttackAnimTimer > 0f)
                {
                    rs.AttackAnimTimer = MathF.Max(0f, rs.AttackAnimTimer - fdt);
                    if (rs.AttackAnimTimer <= 0f)
                    {
                        rs.ActiveActionKind = ActionAnimationKind.None;
                    }
                }

                if (rs.HitFlashTimer > 0f)
                {
                    rs.HitFlashTimer = MathF.Max(0f, rs.HitFlashTimer - fdt);
                }

                if (rs.LootProtectionRemaining > 0f)
                {
                    rs.LootProtectionRemaining = MathF.Max(0f, rs.LootProtectionRemaining - fdt);
                }

                if (rs.AttackPhase != AttackPhase.None)
                {
                    // Advance the announced phase locally; hold the last pose until the next phase packet arrives.
                    rs.AttackPhaseElapsed = MathF.Min(rs.AttackPhaseDuration, rs.AttackPhaseElapsed + fdt);
                }
            }
        }
    }

    /// <inheritdoc/>
    public int CopyDyingMonstersTo(Span<DyingMonsterView> destination)
    {
        lock (_worldGate)
        {
            return _dyingMonsters.CopyTo(destination);
        }
    }

    private RemoteEntityView BuildRemoteView(RemoteEntityState s, ILocalizer text, double renderTime)
    {
        double sampleTime = s.Kind == EntityKind.Projectile ? _latestServerTime : renderTime;
        TransformSnapshot sampled = s.Interpolation.Count > 0
            ? s.Interpolation.Sample(sampleTime, maxExtrapolationSeconds: 0.1f)
            : new TransformSnapshot(0.0, s.Position, s.Velocity);
        Vector2 viewPos = s.Interpolation.Count > 0 ? sampled.Position : s.Position;
        Vector2 viewVel = s.Interpolation.Count > 0 ? sampled.Velocity : s.Velocity;
        float viewJumpHeight = s.Interpolation.Count > 0 ? sampled.JumpHeight : s.JumpHeight;

        return new RemoteEntityView(
            s.NetworkId,
            s.Kind,
            s.NameKey is not null && text.TryGet(s.NameKey, out string localizedName) ? localizedName : s.Name,
            viewPos,
            viewVel,
            s.Radius,
            s.CurrentHealth,
            s.MaxHealth,
            s.ArchetypeId,
            s.FacingDir,
            s.AttackAnimTimer,
            s.AttackAnimDuration,
            s.HitFlashTimer,
            s.EquippedHeadId,
            s.EquippedChestId,
            s.EquippedLegsId,
            s.EquippedFeetId,
            s.EquippedWeaponId,
            s.Level,
            s.LootCount,
            s.WeaponUpgradeLevel,
            s.ActiveActionKind,
            s.BuildAttackView(),
            s.LootCurrency,
            this.IsLootLockedForLocalPlayer(s),
            s.ComboStep,
            s.Look,
            s.Rank,
            viewJumpHeight,
            s.SpawnAgeSeconds,
            s.WeaponEnchantLines,
            s.ArmorFx);
    }

    /// <inheritdoc/>
    public bool IsConnected => _tcpSession is { IsConnected: true };

    /// <inheritdoc/>
    public bool IsAuthenticated => this.IsConnected && _isAuthenticated;

    /// <inheritdoc/>
    public bool IsUdpActive => _udpSession is { IsConnected: true };

    /// <inheritdoc/>
    public bool IsReady
    {
        get
        {
            lock (_worldGate)
            {
                return _chunkWorld is not null && _simulation is not null && _simulation.Entities.IsAlive(_localPlayer);
            }
        }
    }

    /// <inheritdoc/>
    public ChunkWorld2D? TryGetChunkWorld()
    {
        lock (_worldGate)
        {
            return _chunkWorld is not null && _simulation is not null && _simulation.Entities.IsAlive(_localPlayer)
                ? _chunkWorld
                : null;
        }
    }

    /// <inheritdoc/>
    public string ActiveCharacterName => _activeCharacterName;

    /// <inheritdoc/>
    public CharacterLook LocalPlayerLook => _local.Look;

    /// <inheritdoc/>
    public string ConnectionLabel =>
        !this.IsConnected
            ? (Volatile.Read(ref _tcpReconnectInFlight) != 0 ? GameText.Get("net.status_reconnecting") : GameText.Get("net.status_offline"))
            : GameText.Get("net.status_online");

    /// <inheritdoc/>
    public ulong WorldSeed => _worldSeed;

    /// <inheritdoc/>
    public string WorldId => _worldId;

    /// <inheritdoc/>
    public WorldKind WorldKind => _worldKind;

    /// <summary>Gets the active terrain generator key (ADR-050).</summary>
    public string GeneratorKind => _generatorKind;

    /// <inheritdoc/>
    public float? AuthoritativeTimeHour =>
        this.IsReady && _tcpSession is { IsConnected: true } && _tickRate > 0
            ? Carbon.Maps.Generators.WorldProgression.ComputeTimeOfDayHours((ulong)(_latestServerTime * _tickRate), _tickRate)
            : null;

    /// <inheritdoc/>
    public bool? AuthoritativeIsNight =>
        this.AuthoritativeTimeHour is float hour ? Carbon.Maps.Generators.WorldProgression.IsNightHour(hour) : null;

    /// <inheritdoc/>
    public NpcCapabilities GetNpcCapabilities(ushort archetypeId) => WorldActorCatalog.GetNpcSpec(archetypeId).Capabilities;

    /// <summary>
    /// Counts perishable stacks down locally between server updates (ADR-016). The server stays authoritative: it
    /// sends the spoiled replacement, and the local countdown never reaches zero (zero means not perishable).
    /// </summary>
    private void AgePerishableSlots(float dt)
    {
        lock (_worldGate)
        {
            for (int i = 0; i < _inventory.Capacity; i++)
            {
                ItemSlot slot = _inventory.GetSlot(i);
                if (slot.IsPerishable)
                {
                    _inventory.SetSlot(i, slot with { FreshnessSeconds = MathF.Max(MinLocalFreshnessSeconds, slot.FreshnessSeconds - dt) });
                }
            }
        }
    }

    /// <summary>Queues a world mutation from a network thread; it runs on the main thread in <see cref="Update"/>.</summary>
    private void PostWorldMutation(in WorldInboxEvent evt) => _worldInbox.Enqueue(evt);

    /// <summary>Applies queued network world mutations on the calling (main) thread, under the world lock.</summary>
    private void DrainWorldInbox()
    {
        if (_worldInbox.IsEmpty)
        {
            return;
        }

        lock (_worldGate)
        {
            while (_worldInbox.TryDequeue(out WorldInboxEvent evt))
            {
                switch (evt.Kind)
                {
                    case WorldInboxEventKind.RebuildForRejoin:
                        this.RebuildWorldForRejoin(evt.RejoinPosition, evt.WorldSeed, evt.Frequency);
                        break;
                    case WorldInboxEventKind.ImportChunkDelta:
                        if (_chunkWorld is not null && evt.Delta is not null)
                        {
                            _chunkWorld.ImportDelta(evt.Delta);
                            this.OnChunkDeltaImportedLocked(evt.Delta);
                        }

                        _dirtyChunks.Add((evt.TileX, evt.TileY));
                        break;
                    case WorldInboxEventKind.MapPropChanged:
                        this.ApplyMapPropChanged(evt.TileX, evt.TileY, evt.Durability, evt.IsDestroyed, evt.GrowthStage);
                        break;
                    case WorldInboxEventKind.MapStructureChanged:
                        this.ApplyMapStructureChanged(evt.TileX, evt.TileY, evt.StructureType, evt.DoorState);
                        break;
                    case WorldInboxEventKind.ConstructionMarker:
                        this.ApplyConstructionMarker(evt.Marker);
                        break;
                    case WorldInboxEventKind.ZoneTransfer:
                        this.ApplyZoneTransfer(in evt);
                        break;
                    default:
                        break;
                }
            }
        }
    }

    /// <inheritdoc/>
    public void Update(double dt, Vector2 moveDir, bool sprint, bool jump = false)
    {
        if (!this.IsReady)
        {
            return;
        }

        _pendingJumpThisTick |= jump;
        this.DrainWorldInbox();

        float fdt = (float)dt;
        this.MonitorConnectionHealth(fdt);

        _comboClock += fdt;
        if (_attackSwingTimer > 0f)
        {
            _attackSwingTimer = MathF.Max(0f, _attackSwingTimer - fdt);
        }

        if (_localHitFlashTimer > 0f)
        {
            _localHitFlashTimer = MathF.Max(0f, _localHitFlashTimer - fdt);
        }

        if (_damageVignetteTimer > 0f)
        {
            _damageVignetteTimer = MathF.Max(0f, _damageVignetteTimer - fdt);
        }

        // ADR-029 D9: the server sends status effects only when they change; the timers run down here.
        LocalStatusEffect[] effects = _localStatusEffects;
        for (int i = 0; i < effects.Length; i++)
        {
            if (effects[i].IsTimed && effects[i].RemainingSeconds > 0f)
            {
                effects[i] = effects[i] with { RemainingSeconds = MathF.Max(0f, effects[i].RemainingSeconds - fdt) };
            }
        }

        if (_forgeFeedbackTimer > 0f)
        {
            _forgeFeedbackTimer = MathF.Max(0f, _forgeFeedbackTimer - fdt);
        }

        this.AgePerishableSlots(fdt);

        if (_currentAction.IsActive)
        {
            float rem = _currentAction.RemainingSeconds - fdt;
            _currentAction = rem > 0f
                ? _currentAction with { RemainingSeconds = rem }
                : ActionState.None;
        }

        lock (_worldGate)
        {
            _local.TickCooldowns(fdt);
            this.AdvanceRemoteEntityPresentation(fdt);

            _remoteViewsDirty = true;

            if (_lockedTargetNetworkId != 0UL &&
                (!_remoteEntities.TryGetValue(_lockedTargetNetworkId, out RemoteEntityState? lockedState) ||
                 lockedState.CurrentHealth <= 0f))
            {
                _lockedTargetNetworkId = 0UL;
            }
        }

        _idleKeepAliveTimer += fdt;

        lock (_worldGate)
        {
            _visualOffset = VisualErrorSmoother.Decay(_visualOffset, fdt);

            if (_hasServerReconcile && _simulation!.Entities.IsAlive(_localPlayer))
            {
                ReconciliationOutcome result = _reconciler.Reconcile(
                    _pendingServerAckTick,
                    _pendingServerReconcile,
                    _pendingServerVelocity,
                    _simulation,
                    _localPlayer,
                    errorThreshold: 2.0f);

                if (result.WasCorrected)
                {
                    _simulation.Entities.GetTransform(_localPlayer).Position = result.CorrectedPosition;
                    _visualOffset += result.VisualErrorOffset;
                }
                else
                {
                    ref Transform2D tr = ref _simulation.Entities.GetTransform(_localPlayer);
                    float driftSq = Vector2.DistanceSquared(tr.Position, _pendingServerReconcile);
                    if (driftSq > (_tileSize * _tileSize * 4f))
                    {
                        _simulation.EnqueueCommand(SimulationCommand.Teleport(_localPlayer, _pendingServerReconcile));
                    }
                }

                _hasServerReconcile = false;
            }

            bool isMoving = moveDir.LengthSquared() > 0.001f;
            bool canSprint = this.PredictStaminaTick(fdt, sprint && isMoving, isMoving);
            this.ComputePredictedMovementAndMana(out float moveSpeedMultiplier, out float manaRegenPerSecond);
            float speed = (canSprint ? MovementSystem.SprintSpeed : MovementSystem.BaseWalkSpeed)
                * moveSpeedMultiplier
                * this.GetLocalStatusMoveScale();

            _local.RegenerateMana(fdt, manaRegenPerSecond);

            int plannedTicks = _simulation!.Clock.PeekStepCount(dt);
            if (plannedTicks > 0)
            {
                bool jumpThisTick = _pendingJumpThisTick;
                _pendingJumpThisTick = false;

                JumpComponent preJump = _simulation.Entities.TryGetComponent(_localPlayer, out JumpComponent existingJump)
                    ? existingJump
                    : default;
                uint preMask = _simulation.Entities.HasCollider(_localPlayer)
                    ? _simulation.Entities.GetCollider(_localPlayer).Mask
                    : uint.MaxValue;

                if (isMoving && !_currentAction.IsActive)
                {
                    _localFacingDir = Vector2.Normalize(moveDir);
                }

                if (isMoving || jumpThisTick)
                {
                    _simulation.EnqueueCommand(SimulationCommand.MoveInput(_localPlayer, moveDir, speed, _clientTick, jumpThisTick));
                }

                int ticks = _simulation.Update(dt);
                if (ticks > 0)
                {
                    Vector2 postPos = _simulation.Entities.GetTransform(_localPlayer).Position;
                    Vector2 postVel = _simulation.Entities.HasVelocity(_localPlayer)
                        ? _simulation.Entities.GetVelocity(_localPlayer).Linear
                        : Vector2.Zero;

                    for (int t = 0; t < ticks; t++)
                    {
                        _clientTick++;
                        _reconciler.RecordPredictedTick(new PredictedTickRecord(
                            _clientTick,
                            moveDir,
                            speed,
                            postPos,
                            postVel,
                            Jump: t == 0 && jumpThisTick,
                            HasPreJumpSnapshot: t == 0,
                            PreJumpState: preJump,
                            PreColliderMask: preMask));
                    }

                    bool shouldTransmit = isMoving || jumpThisTick || _wasMovingLastTick || _idleKeepAliveTimer >= IdleKeepAliveSeconds;
                    if (shouldTransmit && _tcpSession is { IsConnected: true })
                    {
                        _wasMovingLastTick = isMoving;
                        _idleKeepAliveTimer = 0f;
                        this.SendMoveInputAsync(moveDir, canSprint, jumpThisTick);
                    }
                }
            }
            else
            {
                if (isMoving && !_currentAction.IsActive)
                {
                    _localFacingDir = Vector2.Normalize(moveDir);
                }

                _ = _simulation.Update(dt);
            }

            Vector2 pos = _simulation.Entities.GetTransform(_localPlayer).Position;
            _chunkWorld!.UpdateAroundPosition(pos, chunkRadius: 4, evictionRadius: 7);
            this.RequestMissingChunkDeltasAround(pos);
        }
    }

    internal void ComputePredictedMovementAndMana(out float moveSpeedMultiplier, out float manaRegenPerSecond)
    {
        if (_progression.Current is { } progression)
        {
            StatBlock? raceModifiers = _races.Current?.GetStatModifiers(_local.Look);
            DerivedCharacterStats stats = CharacterStatCalculator.Compute(
                _items.Rules,
                progression,
                _local.Level,
                _inventory,
                _selectedSlot,
                _local.Progression,
                raceModifiers);
            moveSpeedMultiplier = stats.MoveSpeedMultiplier;
            manaRegenPerSecond = stats.ManaRegenPerSecond;
            return;
        }

        moveSpeedMultiplier = 1f;
        manaRegenPerSecond = 6f;
    }

    internal float GetLocalStatusMoveScale()
    {
        LocalStatusEffect[] effects = _localStatusEffects;
        StatusEffectCatalog definitions = _statusEffectDefinitions;
        float scale = 1f;
        for (int i = 0; i < effects.Length; i++)
        {
            if (!definitions.TryGet(effects[i].EffectId, out StatusEffectDefinition def))
            {
                continue;
            }

            if (def.Stun)
            {
                return 0f;
            }

            scale *= def.MoveSpeedMultiplierAt(effects[i].Level);
        }

        return scale;
    }

    internal float GetLocalStatusStaminaRegenMultiplier()
    {
        LocalStatusEffect[] effects = _localStatusEffects;
        StatusEffectCatalog definitions = _statusEffectDefinitions;
        float scale = 1f;
        for (int i = 0; i < effects.Length; i++)
        {
            if (definitions.TryGet(effects[i].EffectId, out StatusEffectDefinition def))
            {
                scale *= def.StaminaRegenMultiplierAt(effects[i].Level);
            }
        }

        return scale;
    }

    /// <summary>Tears down only the UDP datagram transport cleanly so unit tests can verify automatic UDP recovery.</summary>
    internal async Task DropUdpTransportForTestingAsync()
    {
        await this.TearDownUdpAsync().ConfigureAwait(false);
        _udpReconnectAttempt = 0;
        _udpReconnectTimer = 1.5f;
    }

    /// <summary>Tears down both TCP and UDP transports while keeping local world state alive to verify full OFFLINE recovery.</summary>
    internal async Task DropAllTransportsForTestingAsync()
    {
        await _connectGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await this.TearDownTransportsAsync().ConfigureAwait(false);
            _isAuthenticated = false;
            _wasTcpConnectedLastFrame = false;
            _tcpReconnectAttempt = 0;
            _tcpReconnectTimer = 0.5f;
        }
        finally
        {
            _ = _connectGate.Release();
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposedFlag, 1) != 0)
        {
            return;
        }

        _autoReconnectEnabled = false;
        _activeCharacterId = Guid.Empty;
        _lastUsername = string.Empty;
        _lastPassword = string.Empty;
        Bytes32.Wipe(ref _lastToken);
        await _disposeCts.CancelAsync().ConfigureAwait(false);

        await _connectGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await this.TearDownTransportsAsync().ConfigureAwait(false);
            this.ClearWorldState();
            _config.DiscardPendingManifest();
        }
        finally
        {
            _ = _connectGate.Release();
        }

        // Wait once on _udpGate so any in-flight UDP fault handler exits before disposal.
        await _udpGate.WaitAsync().ConfigureAwait(false);
        _ = _udpGate.Release();

        _sessionCts?.Dispose();
        _sessionCts = null;
        _connectGate.Dispose();
        _udpGate.Dispose();
        _chunkSyncGate.Dispose();
        _disposeCts.Dispose();
    }

    private void ClearWorldState()
    {
        _death.Reset();
        lock (_worldGate)
        {
            while (_worldInbox.TryDequeue(out _))
            {
            }

            _remoteEntities.Clear();
            _chunkRequests.Reset();
            _combatEvents.Clear();
            _propImpactEvents.Clear();
            _strikeImpactEvents.Clear();
            _itemBreakEvents.Clear();
            _dirtyChunks.Clear();
            _hudNotifications.Clear();
            _inventory.Clear();
            _inventoryLoaded = false;
            _reconciler.Clear();
            _chunkWorld = null;
            _constructionMarkers.Clear();
            _simulation = null;
            _localPlayer = Entity.Null;
            _localNetworkId = 0UL;
            _worldSeed = 0UL;
            _hasServerReconcile = false;
            _pendingJumpThisTick = false;
            _wasMovingLastTick = false;
            _visualOffset = Vector2.Zero;
            _localHitFlashTimer = 0f;
            _damageVignetteTimer = 0f;
            _localStatusEffects = [];
            _currentAction = ActionState.None;
            this.ResetStaminaPrediction(100f);
            _local.Reset();
            _cachedRemoteViews = [];
            _remoteViewsDirty = true;
            _lockedTargetNetworkId = 0UL;
            _forgeFeedbackTimer = 0f;
            _lastForgeSucceeded = false;
        }

        _playerTrade.Reset();
    }
}
