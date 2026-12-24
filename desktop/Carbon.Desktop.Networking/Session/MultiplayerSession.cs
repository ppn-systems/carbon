// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Duels;
using Carbon.Desktop.Abstractions.World.GuildWars;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Repair;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Networking.Auction;
using Carbon.Desktop.Networking.Mail;
using Carbon.Desktop.Networking.Bounties;
using Carbon.Desktop.Networking.Chat;
using Carbon.Desktop.Abstractions.World.Achievements;
using Carbon.Desktop.Networking.Achievements;
using Carbon.Progression.Achievements;
using Carbon.Desktop.Networking.Codex;
using Carbon.Desktop.Networking.Commerce;
using Carbon.Desktop.Networking.Crafting;
using Carbon.Desktop.Networking.Duels;
using Carbon.Desktop.Networking.GuildWars;
using Carbon.Desktop.Networking.Parties;
using Carbon.Desktop.Networking.Pets;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.PlayerTrade;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Smelting;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Networking.Storage;
using Carbon.Desktop.Networking.World;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Repair;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Prediction.Reconciliation;
using Carbon.Prediction.Remote;
using Carbon.Progression.Actors;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.World;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Online-only dual-transport multiplayer client session.
/// Runs reliable transactions over <see cref="TcpSession"/> (X25519 ECDH + AEAD) and streams
/// low-latency movement/combat state over Authenticated UDP (<see cref="DatagramSession"/>),
/// with automatic TCP fallback, background UDP auto-reconnect, prediction reconciliation, and snapshot interpolation.
/// </summary>
public sealed partial class MultiplayerSession : IWorldSession, IWorldInboxSink,
    IAchievementSession
{
    private const double InterpolationDelaySeconds = 0.065;
    private const float IdleKeepAliveSeconds = 2.5f;
    private const int MaxConcurrentChunkSyncs = 4;

    private readonly DesktopOptions _options;
    private readonly SyncedItemCatalog _items = new();
    private readonly SyncedFoodCatalog _foods = new();
    private readonly SyncedProgressionConfig _progression = new();
    private readonly SyncedRaceCatalog _races = new();
    private readonly SyncedSkillCatalog _skills = new();
    private readonly SyncedMonsterCatalog _monsters = new();
    private readonly SyncedNpcCatalog _npcs = new();
    private readonly EntityNameKeys _entityNames;
    private readonly ChunkDeltaRequests _chunkRequests = new();
    private readonly ConcurrentDictionary<Guid, string> _characterNames = new();
    private readonly RemoteViewBuffer _remoteViewsA = new();
    private readonly RemoteViewBuffer _remoteViewsB = new();
    private readonly SessionFeedback _feedback;
    private int _signedOutFlag;
    private readonly MapMutationApplier _mapMutations;
    private readonly TraderSession _trading;
    private readonly DeathSession _death;
    private readonly FishingSession _fishing;
    private readonly TreasureSession _treasure;
    private readonly LightningSession _lightning = new(TimeProvider.System);
    private readonly RepairSession _repair;
    private readonly FurnaceSession _furnace;
    private readonly AuctionSession _auction;
    private readonly MailSession _mail;
    private readonly ChestSession _chest;
    private readonly BountySession _bounties;
    private readonly CodexSession _codex = new();
    private readonly PlayerTradeSession _playerTrade;
    private readonly DuelSession _duels;
    private readonly GuildWarSession _guildWars;
    private readonly Bosses.WorldBossSession _worldBoss;
    private readonly PartySession _party;
    private readonly PetSession _pets;

    private readonly ChatSession _chat;
    private readonly SocialSession _social;
    private readonly AchievementSession _achievements;
    private readonly SyncedAchievementCatalog _achievementCatalog = new();
    private readonly GameplayCommandSender _commands;
    private readonly ForgeSession _forge;
    private readonly LuckyWheelSession _luckyWheel;
    private readonly TowerSession _tower;
    private readonly RiftSession _rift;
    private readonly LocalPlayerState _local = new();
    private readonly InventoryContainer _inventory = new(PlayerInventoryLayout.TotalCapacity);
    private readonly PredictionReconciler _reconciler = new(128);
    private readonly SemaphoreSlim _chunkSyncGate = new(MaxConcurrentChunkSyncs, MaxConcurrentChunkSyncs);
    private readonly CancellationTokenSource _disposeCts = new();
    internal ChunkDeltaRequests ChunkRequests => _chunkRequests;

    internal ReplicatedWorld ReplicatedWorld => _world;

    private readonly SessionTransport _connection;
    private readonly Action _onConnectionLost;
    private readonly Func<Task> _fullReconnect;
    private readonly ReplicatedWorld _world = new();
    private int _disposedFlag;

    private IReadOnlyList<RemoteEntityView> _cachedRemoteViews = [];
    private bool _remoteViewsDirty = true;
    private int _remoteViewsTextVersion;
    private ChunkWorld2D? _lastStreamedChunkWorld;
    private int _lastStreamedChunkX;
    private int _lastStreamedChunkY;
    private Carbon.Maps.Caverns.CavePortalStreamer? _cavePortals;
    private readonly HashSet<long> _touchedCaveChunksScratch = new(4);

    private Guid _activeCharacterId;
    private string _activeCharacterName = string.Empty;

    private Entity _localPlayer = Entity.Null;
    private ulong _localNetworkId;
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
    private volatile LocalStatusEffect[] _localStatusEffects = [];
    private volatile bool _isWorldReady;
    private volatile ItemSlot[] _publishedSlots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private volatile StatusEffectCatalog _statusEffectDefinitions = StatusEffectCatalog.Empty;
    private volatile string[] _knownWorldIds = LoadEmbeddedWorldIds();
    private ActionState _currentAction = ActionState.None;
    private AttackComboCounter _combo;
    private float _comboClock;
    private ulong _lockedTargetNetworkId;
    private volatile ReplicatedEnvironmentState? _environment;

    private sealed record ReplicatedEnvironmentState(
        long TimeOffsetTicks,
        bool IsTimeFrozen,
        float FrozenHour,
        WeatherKind Weather,
        float RainIntensity,
        ulong ServerTick,
        NightEventKind ActiveNightEvent,
        NightEventPhase NightEventPhase,
        byte MoonPhaseOverride);

    /// <inheritdoc/>
    public ITraderSession Trading => _trading;

    /// <inheritdoc/>
    public IRepairSession Repair => _repair;

    /// <inheritdoc/>
    public IFurnaceSession Smelting => _furnace;

    /// <inheritdoc/>
    public IAuctionSession Auction => _auction;

    /// <inheritdoc/>
    public IMailSession Mail => _mail;

    /// <inheritdoc/>
    public IChestSession Storage => _chest;

    /// <inheritdoc/>
    public BountyBoardView BountyBoard => _bounties.CurrentView;

    /// <inheritdoc/>
    public IBountySession Bounties => _bounties;

    /// <inheritdoc/>
    public CodexView Codex => _codex.CurrentView;

    /// <inheritdoc/>
    public IPlayerTradeSession PlayerTrade => _playerTrade;

    /// <inheritdoc/>
    public IDuelSession Duels => _duels;

    /// <inheritdoc/>
    public IGuildWarSession GuildWars => _guildWars;

    /// <inheritdoc/>
    public IPartySession Parties => _party;

    /// <inheritdoc/>
    public IChatSession Chat => _chat;

    /// <inheritdoc/>
    public ISocialSession Social => _social;

    /// <inheritdoc/>
    public AchievementView Achievements => _achievements.View;

    /// <inheritdoc/>
    public AchievementCatalog AchievementCatalog => _achievementCatalog.Current;

    /// <inheritdoc/>
    public string GetPlayerTitle(string playerName) => _achievements.GetTitle(playerName);

    /// <inheritdoc/>
    public void RefreshAchievements() => _achievements.RefreshAchievements();

    /// <inheritdoc/>
    public void SelectTitle(string titleId) => _achievements.SelectTitle(titleId);

    /// <inheritdoc/>
    public bool TryTakeEarnedAchievement(out string achievementId) => _achievements.TryTakeEarnedAchievement(out achievementId);

    /// <inheritdoc/>
    public string GetGuildTag(string playerName) => _social.GetGuildTag(playerName);

    /// <summary>
    /// Initializes a new instance of the <see cref="MultiplayerSession"/> class.
    /// </summary>
    /// <param name="options">Client runtime options.</param>
    public MultiplayerSession(DesktopOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _connection = new SessionTransport(
            options.ServerPublicKeyHex,
            this.SubscribeTcp,
            this.SubscribeUdp,
            () => this.IsReady,
            () => Volatile.Read(ref _disposedFlag) != 0,
            _disposeCts.Token);
        _onConnectionLost = this.OnConnectionLost;
        _fullReconnect = this.ReconnectFullSessionBackgroundAsync;
        _config = this.CreateConfigSync();
        _modAssets = this.CreateModAssetSync();
        _entityNames = new EntityNameKeys(_items);
        _feedback = new SessionFeedback(_world.Gate);
        _mapMutations = new MapMutationApplier(_world.DirtyChunks, _feedback.PropImpacts, _feedback.Combat, _feedback.Notices);
        _trading = new TraderSession(() => this.IsReady ? _connection.Tcp : null, text => { _feedback.Notify(HudNotice.Info(text)); });
        _fishing = new FishingSession(this.SendFishingCastAsync, this.SendFishingReelAsync, this.ShowFishingRefusal);
        _treasure = new TreasureSession(this.ShowTreasureAnswer);
        _defence = new DefenceSession(this.ShowDefenceNotice);
        _death = new DeathSession(this.SendRespawnRequestAsync, id => _entityNames.Resolve(EntityKind.Monster, id, LootCurrency.None, null));
        _repair = new RepairSession(() => this.IsReady ? _connection.Tcp : null, text => { _feedback.Notify(HudNotice.Info(text)); });
        _playerTrade = new PlayerTradeSession(() => this.IsReady ? _connection.Tcp : null);
        _duels = new DuelSession(() => this.IsReady ? _connection.Tcp : null);
        _guildWars = new GuildWarSession(() => this.IsReady ? _connection.Tcp : null);
        _worldBoss = new Bosses.WorldBossSession(this.ResolveMonsterNameKey);
        _party = new PartySession(() => this.IsReady ? _connection.Tcp : null);
        _pets = new PetSession(() => this.IsReady ? _connection.Tcp : null);
        _furnace = new FurnaceSession(() => this.IsReady ? _connection.Tcp : null);
        _auction = new AuctionSession(() => this.IsReady ? _connection.Tcp : null);
        _mail = new MailSession(() => this.IsReady ? _connection.Tcp : null);
        _chest = new ChestSession(() => this.IsReady ? _connection.Tcp : null);
        _bounties = new BountySession(() => this.IsReady ? _connection.Tcp : null);
        _chat = new ChatSession(() => this.IsReady ? _connection.Tcp : null);
        _achievements = new AchievementSession(() => this.IsReady ? _connection.Tcp : null);
        _social = new SocialSession(() => this.IsReady ? _connection.Tcp : null, _achievements.GetTitle);
        _commands = new GameplayCommandSender(this);
        _forge = new ForgeSession(() => _connection.Tcp, _world.Gate, this.OnForgeResultLocked, this.OnEnchantResultLocked);
        _luckyWheel = new LuckyWheelSession(() => _connection.Tcp, _world.Gate);
        _tower = new TowerSession(() => _connection.Tcp, this.ShowTowerEnd);
        _rift = new RiftSession(() => _connection.Tcp);
    }

    /// <inheritdoc/>
    public ChunkWorld2D ChunkWorld =>
        _world.ChunkWorld ?? throw new InvalidOperationException("Multiplayer session has not completed EnterWorld.");

    /// <inheritdoc/>
    public WorldSimulation Simulation =>
        _world.Simulation ?? throw new InvalidOperationException("Multiplayer session has not completed EnterWorld.");

    /// <inheritdoc/>
    public Entity LocalPlayer => _localPlayer;

    /// <inheritdoc/>
    public Vector2 LocalPlayerInterpolatedPosition
    {
        get
        {
            lock (_world.Gate)
            {
                return _world.Simulation is not null && _world.Simulation.Entities.IsAlive(_localPlayer)
                    ? _world.Simulation.GetInterpolatedPosition(_localPlayer) + _visualOffset
                    : Vector2.Zero;
            }
        }
    }

    /// <inheritdoc/>
    public float LocalPlayerJumpHeight
    {
        get
        {
            lock (_world.Gate)
            {
                return _world.Simulation is not null && _world.Simulation.Entities.IsAlive(_localPlayer)
                    ? _world.Simulation.GetInterpolatedJumpHeight(_localPlayer)
                    : 0f;
            }
        }
    }

    /// <inheritdoc/>
    public float LocalPlayerHealth => _local.Health;

    /// <inheritdoc/>
    public float LocalPlayerMaxHealth => _local.MaxHealth;

    /// <inheritdoc/>
    public ulong LocalPlayerPower => _local.Power;

    /// <inheritdoc/>
    public ulong LocalPlayerPotential => _local.Potential;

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
    public bool IsCreativeBuildMode => (_local.Traits & CharacterTraits.CreativeMode) != 0;

    /// <inheritdoc/>
    public CharacterSkillMask LocalUnlockedSkillMask
    {
        get
        {
            lock (_world.Gate)
            {
                return _local.Progression.UnlockedSkillMask;
            }
        }
    }

    /// <inheritdoc/>
    public float GetSkillCooldown(ushort skillId)
    {
        lock (_world.Gate)
        {
            return _local.SkillCooldowns.TryGetValue(skillId, out float cd) ? cd : 0f;
        }
    }

    /// <inheritdoc/>
    public float SkillActionLockRemaining
    {
        get
        {
            lock (_world.Gate)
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
            lock (_world.Gate)
            {
                return _local.SkillActionLockDuration;
            }
        }
    }

    /// <inheritdoc/>
    public ushort LocalTrainingSkillId => _local.TrainingSkillId;

    /// <inheritdoc/>
    public byte LocalTrainingTargetRank => _local.TrainingTargetRank;

    /// <inheritdoc/>
    public long LocalTrainingFinishUtcMs => _local.TrainingFinishUtcMs;

    /// <inheritdoc/>
    public uint GetAttributePoints(PrimaryAttributeId attribute)
    {
        lock (_world.Gate)
        {
            return _local.Progression.GetAttribute(attribute);
        }
    }

    /// <inheritdoc/>
    public byte GetSkillRank(ushort skillId)
    {
        lock (_world.Gate)
        {
            return _local.Progression.GetSkillRank(skillId);
        }
    }

    /// <inheritdoc/>
    public ushort LocalPlayerRaceId => _local.Look.RaceId == 0 ? (ushort)1 : _local.Look.RaceId;

    /// <inheritdoc/>
    public void CopyEquippedSkillSlots(Span<ushort> destination)
    {
        lock (_world.Gate)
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
    public IReadOnlyList<string> MonsterIds => _entityNames.MonsterIds;

    /// <inheritdoc/>
    public string? ResolveMonsterNameKey(ushort archetypeId) => _entityNames.Resolve(EntityKind.Monster, archetypeId, LootCurrency.None, null);

    /// <inheritdoc/>
    public ActionState CurrentAction => _currentAction;

    /// <inheritdoc/>
    public ulong LockedTargetNetworkId => _lockedTargetNetworkId;

    /// <inheritdoc/>
    public float ForgeFeedbackTimer => _forge.FeedbackTimer;

    /// <inheritdoc/>
    public bool LastForgeSucceeded => _forge.LastSucceeded;

    /// <inheritdoc/>
    public EnhancementOutcome LastForgeOutcome => _forge.LastOutcome;

    /// <inheritdoc/>
    public byte LastForgeNewLevel => _forge.LastNewLevel;

    /// <inheritdoc/>
    public uint ForgeResultSerial => _forge.ForgeResultSerial;

    /// <inheritdoc/>
    public EnchantOutcomeView LastEnchantResult
    {
        get
        {
            lock (_world.Gate)
            {
                return _forge.LastEnchantResultLocked;
            }
        }
    }

    /// <inheritdoc/>
    public uint EnchantResultSerial => _forge.EnchantResultSerial;

    /// <inheritdoc/>
    public ItemSlot GetInventorySlot(int slotIndex)
    {
        ItemSlot[] slots = _publishedSlots;
        return (uint)slotIndex < (uint)slots.Length ? slots[slotIndex] : ItemSlot.Empty;
    }

    private void PublishInventorySlotsLocked()
    {
        ItemSlot[] snapshot = new ItemSlot[_inventory.Capacity];
        _inventory.Slots.CopyTo(snapshot);
        _publishedSlots = snapshot;
    }

    private void RefreshWorldReadyLocked()
    {
        _isWorldReady = _world.ChunkWorld is not null &&
                        _world.Simulation is not null &&
                        _world.Simulation.Entities.IsAlive(_localPlayer);
    }

    /// <inheritdoc/>
    public void CopyInventorySlots(Span<ItemSlot> destination)
    {
        lock (_world.Gate)
        {
            ReadOnlySpan<ItemSlot> source = _inventory.Slots;
            int count = Math.Min(destination.Length, source.Length);
            source[..count].CopyTo(destination);
        }
    }

    /// <inheritdoc/>
    public bool IsNearForgeStation(float maxDistance = StationReach.NpcPx)
    {
        if (!this.IsReady || _world.ChunkWorld is null)
        {
            return false;
        }

        Vector2 playerPos = this.LocalPlayerInterpolatedPosition;
        float maxDistSq = maxDistance * maxDistance;
        lock (_world.Gate)
        {
            foreach (KeyValuePair<ulong, RemoteEntityState> kvp in _world.RemoteEntities)
            {
                RemoteEntityState s = kvp.Value;
                if (s.Kind == EntityKind.Npc &&
                    (this.GetNpcCapabilities(s.ArchetypeId) & NpcCapabilities.ForgeArtisan) != 0 &&
                    Vector2.DistanceSquared(playerPos, s.Position) <= maxDistSq)
                {
                    return true;
                }
            }

            return IsAnvilInReach(_world.ChunkWorld.Buildings, playerPos, _tileSize);
        }
    }

    /// <summary>Returns whether an intact forge anvil stands within the server's crafting reach (<see cref="StationReach"/>).</summary>
    internal static bool IsAnvilInReach(IReadOnlyBuildingGrid buildings, Vector2 playerPos, float tileSize) =>
        StationReach.IsNearStructure(buildings, playerPos, tileSize, StructureKind.ForgeAnvil, StructureKind.ForgeAnvil, StationReach.StructureTiles);

    /// <inheritdoc/>
    public int GetRepairStationTier(RepairVenue venue)
    {
        RepairTable table = _items.Rules.Repair;
        if (!this.IsReady || _world.ChunkWorld is null || venue == RepairVenue.None)
        {
            return 0;
        }

        Vector2 playerPos = this.LocalPlayerInterpolatedPosition;
        lock (_world.Gate)
        {
            if (venue == RepairVenue.Blacksmith)
            {
                foreach (KeyValuePair<ulong, RemoteEntityState> kvp in _world.RemoteEntities)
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
                    if (_world.ChunkWorld.Buildings.TryGetStructure(ptx + dx, pty + dy, out StructureTile st) && !st.IsDestroyed)
                    {
                        int tier = st.Type == StructureKind.ForgeAnvil ? table.ForgeAnvilTier
                            : st.Type == StructureKind.Workbench ? table.WorkbenchTier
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
            lock (_world.Gate)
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
                foreach (KeyValuePair<ulong, RemoteEntityState> kvp in _world.RemoteEntities)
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
        lock (_world.Gate)
        {
            this.AdvanceRemoteEntityPresentationLocked(fdt);
        }
    }

    private void AdvanceRemoteEntityPresentationLocked(float fdt)
    {
        _world.MonsterDeaths.Advance(fdt);

        foreach (KeyValuePair<ulong, RemoteEntityState> kvp in _world.RemoteEntities)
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

    /// <inheritdoc/>
    public int CopyDyingMonstersTo(Span<DyingMonsterView> destination)
    {
        lock (_world.Gate)
        {
            return _world.MonsterDeaths.CopyDyingTo(destination);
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
            s.ArmorFx,
            s.VisualEffects,
            s.Power);
    }

    /// <inheritdoc/>
    public bool IsConnected => _connection.IsConnected;

    /// <inheritdoc/>
    public bool IsAuthenticated => _connection.IsAuthenticated;

    /// <inheritdoc/>
    public bool IsUdpActive => _connection.IsUdpActive;

    /// <inheritdoc/>
    public bool IsReady =>
        _isWorldReady ||
        (_world.ChunkWorld is not null && _world.Simulation is not null && _localPlayer.IsValid);

    /// <inheritdoc/>
    public ChunkWorld2D? TryGetChunkWorld()
    {
        lock (_world.Gate)
        {
            return _world.ChunkWorld is not null && _world.Simulation is not null && _world.Simulation.Entities.IsAlive(_localPlayer)
                ? _world.ChunkWorld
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
            ? (_connection.IsTcpReconnectInFlight ? GameText.Get("net.status_reconnecting") : GameText.Get("net.status_offline"))
            : GameText.Get("net.status_online");

    /// <inheritdoc/>
    public SessionLinkState LinkState =>
        Volatile.Read(ref _signedOutFlag) != 0 ? SessionLinkState.SignedOut
        : this.IsConnected ? SessionLinkState.Online
        : _connection.IsTcpReconnectInFlight ? SessionLinkState.Reconnecting
        : SessionLinkState.Offline;

    /// <inheritdoc/>
    public ulong WorldSeed => _world.Seed;

    /// <inheritdoc/>
    public string WorldId => _world.Id;

    /// <inheritdoc/>
    public IReadOnlyList<string> KnownWorldIds => _knownWorldIds;

    /// <inheritdoc/>
    public WorldKind WorldKind => _world.Kind;

    /// <summary>Gets the active terrain generator key (ADR-050).</summary>
    public string GeneratorKind => _world.GeneratorKind;

    /// <inheritdoc/>
    public float? AuthoritativeTimeHour
    {
        get
        {
            if (!this.IsReady || !_connection.IsConnected || _tickRate == 0)
            {
                return null;
            }

            ReplicatedEnvironmentState? env = _environment;
            double serverTime = Volatile.Read(ref _latestServerTime);
            ulong baseTicks = (ulong)Math.Max(0L, (long)Math.Round(serverTime * _tickRate));
            return env is not null
                ? Carbon.Maps.Generators.WorldProgression.ComputeTimeOfDayHours(
                    baseTicks,
                    env.TimeOffsetTicks,
                    env.IsTimeFrozen,
                    env.FrozenHour,
                    _tickRate)
                : Carbon.Maps.Generators.WorldProgression.ComputeTimeOfDayHours(baseTicks, _tickRate);
        }
    }

    /// <inheritdoc/>
    public bool? AuthoritativeIsNight =>
        this.AuthoritativeTimeHour is float hour ? Carbon.Maps.Generators.WorldProgression.IsNightHour(hour) : null;

    /// <inheritdoc/>
    public WeatherKind? AuthoritativeWeather
    {
        get
        {
            if (!this.IsReady || !_connection.IsConnected)
            {
                return null;
            }

            return _environment?.Weather;
        }
    }

    /// <inheritdoc/>
    public float? AuthoritativeRainIntensity
    {
        get
        {
            if (!this.IsReady || !_connection.IsConnected)
            {
                return null;
            }

            return _environment?.RainIntensity;
        }
    }

    /// <inheritdoc/>
    public int? AuthoritativeDayNumber
    {
        get
        {
            if (!this.IsReady || !_connection.IsConnected || _tickRate == 0)
            {
                return null;
            }

            ReplicatedEnvironmentState? env = _environment;
            double serverTime = Volatile.Read(ref _latestServerTime);
            ulong baseTicks = (ulong)Math.Max(0L, (long)Math.Round(serverTime * _tickRate));
            return Carbon.Maps.Generators.WorldProgression.ComputeDayNumber(baseTicks, env?.TimeOffsetTicks ?? 0L, _tickRate);
        }
    }

    /// <inheritdoc/>
    public MoonPhase? AuthoritativeMoonPhase
    {
        get
        {
            if (!this.IsReady || !_connection.IsConnected || _tickRate == 0)
            {
                return null;
            }

            ReplicatedEnvironmentState? env = _environment;
            if (env is not null && Carbon.Contracts.Maps.S2C.WorldEnvironmentSync.TryDecodeMoonPhaseOverride(env.MoonPhaseOverride, out MoonPhase manual))
            {
                return manual;
            }

            double serverTime = Volatile.Read(ref _latestServerTime);
            ulong baseTicks = (ulong)Math.Max(0L, (long)Math.Round(serverTime * _tickRate));
            int lunarDay = Carbon.Maps.Generators.WorldProgression.ComputeLunarDayIndex(baseTicks, env?.TimeOffsetTicks ?? 0L, _tickRate);
            return Carbon.Maps.Generators.WorldProgression.ComputeMoonPhase(lunarDay);
        }
    }

    /// <inheritdoc/>
    public NightEventKind AuthoritativeNightEvent =>
        this.IsReady && _connection.IsConnected && _environment is ReplicatedEnvironmentState env
            ? env.ActiveNightEvent
            : NightEventKind.None;

    /// <inheritdoc/>
    public NightEventPhase AuthoritativeNightEventPhase =>
        this.IsReady && _connection.IsConnected && _environment is ReplicatedEnvironmentState env
            ? env.NightEventPhase
            : NightEventPhase.None;

    /// <inheritdoc/>
    public NpcCapabilities GetNpcCapabilities(ushort archetypeId) => _npcs.Current.GetSpec(archetypeId).Capabilities;

    /// <inheritdoc/>
    public byte GetZoneTier(int tileX, int tileY) => Carbon.Maps.Generators.WorldProgression.GetZoneTier(this.WorldSeed, tileX, tileY);

    /// <summary>
    /// Counts perishable stacks down locally between server updates (ADR-016). The server stays authoritative: it
    /// sends the spoiled replacement, and the local countdown never reaches zero (zero means not perishable).
    /// </summary>
    private void AgePerishableSlotsLocked(float dt)
    {
        bool changed = false;
        for (int i = 0; i < _inventory.Capacity; i++)
        {
            ItemSlot slot = _inventory.GetSlot(i);
            if (slot.IsPerishable)
            {
                _inventory.SetSlot(i, slot with { FreshnessSeconds = MathF.Max(MinLocalFreshnessSeconds, slot.FreshnessSeconds - dt) });
                changed = true;
            }
        }

        if (changed)
        {
            this.PublishInventorySlotsLocked();
        }
    }

    /// <inheritdoc/>
    public void DrainCombatEvents(List<CombatFeedbackEvent> destination) => _feedback.DrainCombat(destination);

    /// <inheritdoc/>
    public void DrainVfxEvents(List<WorldVfxEvent> destination) => _feedback.DrainVfx(destination);

    /// <inheritdoc/>
    public void DrainItemBreakEvents(List<ItemBreakEvent> destination) => _feedback.DrainItemBreaks(destination);

    /// <inheritdoc/>
    public void DrainStrikeImpactEvents(List<StrikeImpactEvent> destination) => _feedback.DrainStrikeImpacts(destination);

    /// <inheritdoc/>
    public void DrainPropImpactEvents(List<PropImpactEvent> destination) => _feedback.DrainPropImpacts(destination);

    /// <inheritdoc/>
    public void DrainHudNotifications(List<HudNotice> destination) => _feedback.DrainNotices(destination);

    private void PostWorldMutation(in WorldInboxEvent evt) => _world.Post(in evt);

    /// <summary>Applies queued network world mutations on the calling (main) thread, under the world lock.</summary>
    private void DrainWorldInbox() => _world.Drain(this);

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

        _forge.TickLocked(fdt);

        if (_currentAction.IsActive)
        {
            float rem = _currentAction.RemainingSeconds - fdt;
            _currentAction = rem > 0f
                ? _currentAction with { RemainingSeconds = rem }
                : ActionState.None;
        }

        _idleKeepAliveTimer += fdt;

        lock (_world.Gate)
        {
            this.AgePerishableSlotsLocked(fdt);
            _local.TickCooldowns(fdt);
            this.AdvanceRemoteEntityPresentationLocked(fdt);

            if (!_world.RemoteEntities.IsEmpty || _cachedRemoteViews.Count > 0)
            {
                _remoteViewsDirty = true;
            }

            if (_lockedTargetNetworkId != 0UL &&
                (!_world.RemoteEntities.TryGetValue(_lockedTargetNetworkId, out RemoteEntityState? lockedState) ||
                 lockedState.CurrentHealth <= 0f))
            {
                _lockedTargetNetworkId = 0UL;
            }

            _visualOffset = VisualErrorSmoother.Decay(_visualOffset, fdt);

            if (_hasServerReconcile && _world.Simulation!.Entities.IsAlive(_localPlayer))
            {
                ReconciliationOutcome result = _reconciler.Reconcile(
                    _pendingServerAckTick,
                    _pendingServerReconcile,
                    _pendingServerVelocity,
                    _world.Simulation,
                    _localPlayer,
                    errorThreshold: 2.0f);

                if (result.WasCorrected)
                {
                    _world.Simulation.Entities.GetTransform(_localPlayer).Position = result.CorrectedPosition;
                    // Long-distance teleports (/tp) snap cleanly rather than visually gliding across chunks.
                    if (result.VisualErrorOffset.LengthSquared() > (_tileSize * _tileSize * 4f))
                    {
                        _visualOffset = Vector2.Zero;
                    }
                    else
                    {
                        _visualOffset += result.VisualErrorOffset;
                    }
                }
                else
                {
                    ref Transform2D tr = ref _world.Simulation.Entities.GetTransform(_localPlayer);
                    float driftSq = Vector2.DistanceSquared(tr.Position, _pendingServerReconcile);
                    if (driftSq > (_tileSize * _tileSize * 4f))
                    {
                        tr.Position = _pendingServerReconcile;
                        _visualOffset = Vector2.Zero;
                        _world.Simulation.EnqueueCommand(SimulationCommand.Teleport(_localPlayer, _pendingServerReconcile));
                    }
                }

                _hasServerReconcile = false;
                if (((_local.Traits & CharacterTraits.CreativeMode) != 0) &&
                    ((_local.Traits & CharacterTraits.CreativeFlying) != 0))
                {
                    this.SyncLocalPlayerCreativePhysicsLocked();
                }
            }

            float statusMoveScale = this.GetLocalStatusMoveScale();
            bool movementLocked = statusMoveScale <= 0f;
            bool isMoving = !movementLocked && moveDir.LengthSquared() > 0.001f;
            float hullSpeed = this.LocalHullSpeed();
            bool aboard = this.IsLocalAboard();
            float mountSpeed = this.LocalMountSpeed();
            bool unsaddled = this.IsLocalUnsaddled();
            bool riding = mountSpeed > 0f && !unsaddled;
            bool canSprint = this.PredictStaminaTick(fdt, sprint && isMoving && !aboard && !riding, isMoving);
            this.ComputePredictedMovementAndMana(out float moveSpeedMultiplier, out float manaRegenPerSecond);
            bool isCreativeFlying = ((_local.Traits & CharacterTraits.CreativeMode) != 0) &&
                                    ((_local.Traits & CharacterTraits.CreativeFlying) != 0);
            float baseMoveSpeed = isCreativeFlying
                ? MovementSystem.SprintSpeed * (canSprint ? CreativeColliders.FlightSprintMultiplier : CreativeColliders.FlightSpeedMultiplier)
                : (canSprint ? MovementSystem.SprintSpeed : MovementSystem.BaseWalkSpeed);
            float speed = movementLocked
                ? 0f
                : baseMoveSpeed
                    * moveSpeedMultiplier
                    * statusMoveScale;
            float rideSpeed = movementLocked ? 0f : MovementSystem.BaseWalkSpeed * moveSpeedMultiplier * statusMoveScale * mountSpeed;
            float commandSpeed = riding ? rideSpeed : speed;

            _local.RegenerateMana(fdt, manaRegenPerSecond);

            int plannedTicks = _world.Simulation!.Clock.PeekStepCount(dt);
            if (plannedTicks > 0)
            {
                bool jumpThisTick = !movementLocked && !aboard && _pendingJumpThisTick;
                _pendingJumpThisTick = false;

                JumpComponent preJump = _world.Simulation.Entities.TryGetComponent(_localPlayer, out JumpComponent existingJump)
                    ? existingJump
                    : default;
                uint preMask = _world.Simulation.Entities.HasCollider(_localPlayer)
                    ? _world.Simulation.Entities.GetCollider(_localPlayer).Mask
                    : uint.MaxValue;

                if (isMoving && !_currentAction.IsActive)
                {
                    _localFacingDir = Vector2.Normalize(moveDir);
                }

                if (isMoving || jumpThisTick)
                {
                    _world.Simulation.EnqueueCommand(SimulationCommand.MoveInput(_localPlayer, moveDir, commandSpeed, _clientTick, jumpThisTick, hullSpeed));
                }

                int ticks = _world.Simulation.Update(dt);
                if (ticks > 0)
                {
                    Vector2 postPos = _world.Simulation.Entities.GetTransform(_localPlayer).Position;
                    Vector2 postVel = _world.Simulation.Entities.HasVelocity(_localPlayer)
                        ? _world.Simulation.Entities.GetVelocity(_localPlayer).Linear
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
                            PreColliderMask: preMask,
                            HullSpeed: hullSpeed,
                            RideSpeed: rideSpeed,
                            Unsaddled: unsaddled));
                    }

                    bool shouldTransmit = isMoving || jumpThisTick || _wasMovingLastTick || _idleKeepAliveTimer >= IdleKeepAliveSeconds;
                    if (shouldTransmit && _connection.IsConnected)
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

                _ = _world.Simulation.Update(dt);
            }

            Vector2 pos = _world.Simulation.Entities.GetTransform(_localPlayer).Position;
            ChunkWorld2D chunkWorld = _world.ChunkWorld!;
            int chunkX = Chunk2D.ToChunkCoord((int)MathF.Floor(pos.X / _tileSize));
            int chunkY = Chunk2D.ToChunkCoord((int)MathF.Floor(pos.Y / _tileSize));
            if (!ReferenceEquals(_lastStreamedChunkWorld, chunkWorld) || _lastStreamedChunkX != chunkX || _lastStreamedChunkY != chunkY)
            {
                this.StreamAndMaterializeAroundLocked(chunkWorld, pos, chunkRadius: 4, evictionRadius: 7);
            }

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
                ushort.MaxValue,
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

            if (def.Stun || def.Root)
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
        await _connection.TearDownUdpAsync().ConfigureAwait(false);
        _connection.ScheduleUdpReconnect(1.5f);
    }

    /// <summary>Tears down both TCP and UDP transports while keeping local world state alive to verify full OFFLINE recovery.</summary>
    internal async Task DropAllTransportsForTestingAsync()
    {
        await _connection.AcquireConnectGateAsync().ConfigureAwait(false);
        try
        {
            await _connection.TearDownTransportsAsync().ConfigureAwait(false);
            _connection.IsSignedIn = false;
            _connection.ScheduleTcpReconnect(0.5f);
        }
        finally
        {
            _connection.ReleaseConnectGate();
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposedFlag, 1) != 0)
        {
            return;
        }

        _connection.DisableAutoReconnect();
        _activeCharacterId = Guid.Empty;
        _connection.ForgetCredentials();
        await _disposeCts.CancelAsync().ConfigureAwait(false);

        await _connection.AcquireConnectGateAsync().ConfigureAwait(false);
        try
        {
            await _connection.TearDownTransportsAsync().ConfigureAwait(false);
            this.ClearWorldState();
            _config.DiscardPendingManifest();
            _modAssets.DiscardPendingManifest();
        }
        finally
        {
            _connection.ReleaseConnectGate();
        }

        await _connection.DisposeAsync().ConfigureAwait(false);
        _chunkSyncGate.Dispose();
        _disposeCts.Dispose();
    }

    private void ClearWorldState()
    {
        _modAssets.ClearSessionAssets();
        _death.Reset();
        _fishing.Reset();
        _farmPlots.Reset();
        _treasure.Reset();
        _worldBoss.Reset();
        this.ResetSeason();
        _tower.Reset();
        this.ResetQuest();
        _rift.Reset();
        _defence.Reset();
        _lightning.Reset();
        lock (_world.Gate)
        {
            _world.DiscardPending();
            _ = _world.AdvanceGeneration();

            _world.ClearEntities();
            _chunkRequests.Reset();
            _feedback.ClearLocked();
            _world.DirtyChunks.Clear();
            _cavePortals = null;
            _lastStreamedChunkWorld = null;
            _inventory.Clear();
            this.PublishInventorySlotsLocked();
            _inventoryLoaded = false;
            _reconciler.Clear();
            _world.ChunkWorld = null;
            _construction.ClearLocked();
            _world.Simulation = null;
            _localPlayer = Entity.Null;
            _isWorldReady = false;
            _localNetworkId = 0UL;
            _world.Seed = 0UL;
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
            _environment = null;
            _forge.ResetLocked();
            _luckyWheel.ResetLocked();
        }

        _chest.Close();
        _playerTrade.Reset();
        _duels.Reset();
        _party.Reset();
        _pets.Reset();
    }
}
