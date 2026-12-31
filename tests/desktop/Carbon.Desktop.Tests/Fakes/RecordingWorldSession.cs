// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Configuration.Catalog;
using Carbon.Configuration.Modding.Assets;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Entities.Growth;
using Carbon.Contracts.Entities.Skills;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Connection;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// In-memory <see cref="IWorldSession"/> for client input tests: serves a settable inventory and records every
/// inventory command it receives, in order. Members input code has no business touching throw, so a test fails
/// loudly if a controller starts reaching into networking, rendering state or the simulation.
/// </summary>
internal sealed class RecordingWorldSession : IWorldSession, IBagRequests, Carbon.Desktop.Abstractions.World.Ports.IBuildingRequests, IFarmingSession, Carbon.Desktop.Abstractions.World.Ports.IDeathSession
{
    private readonly ItemSlot[] _slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private global::Carbon.Desktop.Abstractions.World.Ports.IHeroGrowth? _growth;
    private global::Carbon.Desktop.Abstractions.World.Ports.IHeroPose? _pose;
    private global::Carbon.Desktop.Abstractions.World.Ports.ICombatEventFeed? _feed;
    private global::Carbon.Desktop.Abstractions.World.Ports.IChunkChanges? _chunkChanges;

    /// <summary>Gets the inventory commands sent so far, formatted as <c>Name(args)</c>.</summary>
    public List<string> Commands { get; } = [];

    /// <summary>Gets or sets the value every inventory command returns (the server-side prediction verdict).</summary>
    public bool CommandResult { get; set; } = true;

    public SyncedItemCatalog Items { get; } = new();

    public SyncedFoodCatalog Foods { get; } = new();

    public SyncedProgressionConfig Progression { get; } = new();

    public SyncedSkillCatalog Skills { get; } = new();

    public SyncedServerModAssets ServerModAssets { get; set; } = SyncedServerModAssets.Empty;

    public event Action<SyncedServerModAssets>? ServerModAssetsChanged;

    /// <summary>Raises <see cref="ServerModAssetsChanged"/>, as a config sync does.</summary>
    public void RaiseServerModAssets(SyncedServerModAssets assets) => this.ServerModAssetsChanged?.Invoke(assets);

    public ItemSlot this[int slot]
    {
        get => _slots[slot];
        set => _slots[slot] = value;
    }

    public bool IsInventoryLoaded { get; set; } = true;

    public global::Carbon.Desktop.Abstractions.World.Economy.IChestSession? Chests { get; set; }

    public void CopyInventorySlots(Span<ItemSlot> destination) => _slots.AsSpan(0, Math.Min(_slots.Length, destination.Length)).CopyTo(destination);

    public IBagRequests Bag => this;

    public Carbon.Desktop.Abstractions.World.Ports.IBuildingRequests Building => this;

    public bool TryMoveInventorySlot(ushort fromSlot, ushort toSlot) => this.Record($"Move({fromSlot},{toSlot})");

    public bool TryQuickMoveInventorySlot(ushort slotIndex) => this.Record($"QuickMove({slotIndex})");

    public bool TryDropInventoryItem(ushort slotIndex, int quantity) => this.Record($"Drop({slotIndex},{quantity})");

    public bool TrySplitInventorySlot(ushort fromSlot, int quantity) => this.Record($"Split({fromSlot},{quantity})");

    public bool TrySortInventory() => this.Record("Sort()");

    public bool TryDestroyInventoryItem(ushort slotIndex, int quantity) => this.Record($"Destroy({slotIndex},{quantity})");

    /// <summary>Gets or sets the death the death screen reads (ADR-031); <see langword="null"/> while alive.</summary>
    public DeathView? LocalDeath { get; set; }

    DeathView? Carbon.Desktop.Abstractions.World.Ports.IDeathSession.View => this.LocalDeath;

    bool Carbon.Desktop.Abstractions.World.Ports.IDeathSession.IsRespawnPending => false;

    bool Carbon.Desktop.Abstractions.World.Ports.IDeathSession.IsLookingOn => false;

    bool Carbon.Desktop.Abstractions.World.Ports.IDeathSession.LookOn() => false;

    int Carbon.Desktop.Abstractions.World.Ports.IDeathSession.EndedOnDay => 0;

    public Carbon.Desktop.Abstractions.World.Ports.IDeathSession Death => this;

    /// <summary>Gets or sets what <see cref="TryRequestRespawn"/> does; by default it records <c>Respawn(mode)</c>.</summary>
    public Func<RespawnMode, bool>? RespawnHandler { get; set; }

    public bool TryRequestRespawn(RespawnMode mode = RespawnMode.Sanctuary)
    {
        string cmd = mode == RespawnMode.InPlaceWithDiamond ? "Respawn(InPlaceWithDiamond)" : "Respawn()";
        return this.RespawnHandler is { } handler ? this.Record(cmd) && handler(mode) : this.Record(cmd);
    }

    // ---- Interact key (InteractionController tests): opt-in world state. Left unset, these members stay unsupported. ----

    /// <summary>Gets or sets the world the interact key scans for doors and anvils (null: unsupported).</summary>
    public ChunkWorld2D? World { get; set; }

    /// <summary>Gets how many strikes the world was asked for (opt-in with <see cref="World"/>).</summary>
    public int Strikes { get; private set; }

    /// <summary>Gets or sets the local player's position in world pixels.</summary>
    public Vector2 PlayerPosition { get; set; }

    /// <summary>Gets the replicated entities around the player.</summary>
    public List<RemoteEntityView> Remotes { get; } = [];

    /// <summary>Gets what each NPC archetype offers.</summary>
    public Dictionary<ushort, NpcCapabilities> NpcRoles { get; } = [];

    public ChunkWorld2D ChunkWorld => this.World ?? Unused<ChunkWorld2D>();

    public Vector2 LocalPlayerInterpolatedPosition => this.World is null ? Unused<Vector2>() : this.PlayerPosition;

    public IReadOnlyList<RemoteEntityView> RemoteEntities => this.World is null ? Unused<IReadOnlyList<RemoteEntityView>>() : this.Remotes;

    public bool IsReady => this.World is not null || Unused<bool>();

    public ITraderSession Trading => this.World is null ? Unused<ITraderSession>() : new RecordingTrader(this);

    public NpcCapabilities GetNpcCapabilities(ushort archetypeId) => this.NpcRoles.GetValueOrDefault(archetypeId);

    public bool TryToggleDoor(int tileX, int tileY) => this.Record($"Door({tileX},{tileY})");

    public bool TryRepairStructure(int tileX, int tileY) => this.Record($"Repair({tileX},{tileY})");

    public bool TryUninstallStructure(int tileX, int tileY) => this.Record($"Uninstall({tileX},{tileY})");

    public bool TryToggleNoRoof(int tileX, int tileY, bool noRoof) => this.Record($"NoRoof({tileX},{tileY},{noRoof})");

    public bool TryUpdateBuildPermission(string targetCharacterName, bool allow) => this.Record($"Perm({targetCharacterName},{allow})");

    /// <summary>Gets or sets the farm plots (null: no farming).</summary>
    public FarmPlotStore? FarmPlots { get; set; }

    FarmPlotStore? IFarmingSession.Plots => this.FarmPlots;

    public IFarmingSession Farming => this;

    public Carbon.Desktop.Abstractions.World.Activities.IFishingSession Fishing => QuietFeatures.Instance;

    public Carbon.Desktop.Abstractions.World.Activities.ITreasureSession Treasure => QuietFeatures.Instance;

    public Carbon.Desktop.Abstractions.World.Combat.IDefenceSession Defence => QuietFeatures.Instance;

    public Carbon.Desktop.Abstractions.World.Exploration.ILightningSession Lightning => QuietFeatures.Instance;

    public Carbon.Desktop.Abstractions.World.Activities.Runs.IWorldBossSession WorldBoss => QuietFeatures.Instance;

    public bool TryPlant(int tileX, int tileY) => this.Record($"Plant({tileX},{tileY})");
    public bool TryWater(int tileX, int tileY) => this.Record($"Water({tileX},{tileY})");
    public bool TryHarvest(int tileX, int tileY) => this.Record($"Harvest({tileX},{tileY})");
    public bool TryClearPlot(int tileX, int tileY) => this.Record($"ClearPlot({tileX},{tileY})");

    public Carbon.Desktop.Abstractions.World.Ports.ISkyView Sky => new RecordingSky(this);

    public int? DayNumber { get; set; }

    public int? BountyClockDay { get; set; }

    public BountyBoardView BountyBoard { get; set; } = BountyBoardView.Empty;

    public bool TryPickupLoot(ulong lootNetworkId) => this.Record($"PickUp({lootNetworkId})");

    private bool Record(string command)
    {
        this.Commands.Add(command);
        return this.CommandResult;
    }

    private static T Unused<T>() => throw NotUsed();

    private static NotSupportedException NotUsed() => new("inventory input must not use this session member");

    // ---- Everything below is outside inventory input and deliberately unsupported. ----
    public bool IsConnected => Unused<bool>();
    public Carbon.Desktop.Abstractions.World.Exploration.ShrineView Shrines { get; set; }

    public global::Carbon.Desktop.Abstractions.World.Exploration.ITravelSession Travel => new RecordingTravel(this);

    /// <summary>Gets or sets what the server last said about sleeping.</summary>
    public global::Carbon.Desktop.Abstractions.World.Views.NightSleepView Night { get; set; }

    /// <summary>Gets how often a sleep was asked for.</summary>
    public int SleepAsks { get; private set; }

    public float BuildReachTiles => this.World is null ? Unused<float>() : 4f;
    public StructureCatalog? StructureDefinitions => this.FarmPlots is null && this.World is null ? Unused<StructureCatalog?>() : StructureCatalog.LoadEmbedded();
    public SessionLinkState LinkState => Unused<SessionLinkState>();

    public PingReading Ping => default;

    public void MeasurePing()
    {
    }
    public string ActiveCharacterName => Unused<string>();
    public Guid ActiveCharacterId => Unused<Guid>();
    public CharacterLook LocalPlayerLook => Unused<CharacterLook>();
    public SyncedRaceCatalog Races => Unused<SyncedRaceCatalog>();
    public WorldSimulation Simulation => Unused<WorldSimulation>();
    public Entity LocalPlayer => Unused<Entity>();
    public float LocalPlayerHealth => Unused<float>();
    public float LocalPlayerMaxHealth => Unused<float>();
    public ulong LocalPlayerPower => Unused<ulong>();
    public ulong LocalPlayerPotential => Unused<ulong>();
    public float LocalPlayerMana => Unused<float>();
    public float LocalPlayerMaxMana => Unused<float>();
    public float LocalPlayerStamina => Unused<float>();
    public float LocalPlayerMaxStamina => Unused<float>();

    public bool LocalPlayerStaminaExhausted => Unused<bool>();

    public float LocalPlayerStaminaFlash => Unused<float>();
    public long LocalPlayerGold { get; set; }
    public long LocalPlayerDiamonds { get; set; }
    public CharacterTraits LocalCharacterTraits => Unused<CharacterTraits>();
    public byte SelectedHotbarSlot => 0;
    public InventoryContainer Inventory => Unused<InventoryContainer>();
    public ulong WorldSeed => Unused<ulong>();
    public ulong LockedTargetNetworkId => Unused<ulong>();
    public bool LastForgeSucceeded => Unused<bool>();
    public ConfigCatalog? GameConfig => Unused<ConfigCatalog?>();

    public Carbon.Desktop.Abstractions.World.Ports.INeedsView Needs => Unused<Carbon.Desktop.Abstractions.World.Ports.INeedsView>();

    public Carbon.Desktop.Abstractions.World.Ports.ISkillWaitsView Waits => new UnusedWaits();
    public global::Carbon.Desktop.Abstractions.World.Economy.IForgeSession Forge => new RecordingForge(this);

    public global::Carbon.Desktop.Abstractions.World.Economy.ILuckyWheelSession LuckyWheel => QuietFeatures.Instance;

    public global::Carbon.Desktop.Abstractions.World.Activities.Runs.IRiftSession Rift => QuietFeatures.Instance;

    public global::Carbon.Desktop.Abstractions.World.Activities.Runs.ITowerSession Tower => QuietFeatures.Instance;

    public int GetRepairStationTier(global::Carbon.Contracts.Items.Forge.RepairVenue venue) => 0;

    public System.Threading.Tasks.Task RequestPortalInteractAsync(string targetWorldId, int portalTileX, int portalTileY) =>
        System.Threading.Tasks.Task.CompletedTask;

    public bool TryDemolishStructure(Vector2 aimWorldPosition) => false;

    public string GetGuildTag(string playerName) => string.Empty;

    public global::Carbon.Configuration.Modding.Assets.ModAssetSyncProgress ModAssetSyncProgress => global::Carbon.Configuration.Modding.Assets.ModAssetSyncProgress.Idle;

    public bool IsNearForgeStation(float maxDistance = InteractionReach.TalkPx) => false;
    public void CopyConstructionMarkers(List<ConstructionMarker> destination)
    {
        if (this.World is null)
        {
            _ = Unused<bool>();
        }

        destination.Clear();
    }
    public BuildOutcomeCode PreviewPlacement(int tileX, int tileY, StructureKind type, StructureRotation rotation, out int width, out int height) => throw NotUsed();
    public Task<ProfileStatusOutcome> CheckProfileStatusAsync(string host, ushort tcpPort, string profileName, CancellationToken ct = default) => Unused<Task<ProfileStatusOutcome>>();
    public Task<AuthenticationOutcome> LoginAsync(string host, ushort tcpPort, string username, string password, CancellationToken ct = default) => Unused<Task<AuthenticationOutcome>>();
    public Task<AuthenticationOutcome> RegisterAsync(string host, ushort tcpPort, string username, string password, CancellationToken ct = default) => Unused<Task<AuthenticationOutcome>>();
    public Task<AuthenticationOutcome> LoginWithTokenAsync(string host, ushort tcpPort, Nalix.Abstractions.Primitives.Bytes32 token, CancellationToken ct = default) => Unused<Task<AuthenticationOutcome>>();
    public Task<RememberTokenGrant?> RequestRememberTokenAsync(CancellationToken ct = default) => Unused<Task<RememberTokenGrant?>>();
    public Task<PasswordChangeOutcome> ChangePasswordAsync(string currentPassword, string newPassword, string? rememberedUsername, CancellationToken ct = default) => Unused<Task<PasswordChangeOutcome>>();
    public Task RevokeRememberTokenAsync(string host, ushort tcpPort, Nalix.Abstractions.Primitives.Bytes32 token, CancellationToken ct = default) => Unused<Task>();
    public Task LogoutAsync(CancellationToken ct = default) => Unused<Task>();
    public Task InitializeAsync(CancellationToken ct = default) => Unused<Task>();
    public Task<IReadOnlyList<CharacterRosterEntry>> ListCharactersAsync(CancellationToken ct = default) => Unused<Task<IReadOnlyList<CharacterRosterEntry>>>();
    public Task<CharacterCreationOutcome> CreateCharacterAsync(string characterName, CharacterLook look, CancellationToken ct = default) => Unused<Task<CharacterCreationOutcome>>();
    public Task<(bool Succeeded, string Message)> EnterWorldAsync(Guid characterId, CharacterLook? look = null, CancellationToken ct = default) => Unused<Task<(bool, string)>>();

    public void Update(double dt, Vector2 moveDir, bool sprint, bool jump = false) => Unused<bool>();
    public void SelectHotbarSlot(byte slotIndex) => Unused<bool>();
    public bool TryTriggerPrimaryAction(Vector2 aimWorldPosition)
    {
        if (this.World is null)
        {
            throw NotUsed();
        }

        // Counted, not recorded: a command string would be an allocation of the double's own.
        this.Strikes++;
        return true;
    }
    public bool TryCraftRecipe(ushort recipeId, ushort quantity = 1) => Unused<bool>();
    public IRepairSession Repair => Unused<IRepairSession>();

    // A recorded session has no clocks to stop.
    public void HoldWorld(bool held)
    {
    }

    public global::Carbon.Desktop.Abstractions.World.Economy.IFurnaceSession Smelting => Unused<global::Carbon.Desktop.Abstractions.World.Economy.IFurnaceSession>();
    public global::Carbon.Desktop.Abstractions.Auction.IAuctionSession Auction => Unused<global::Carbon.Desktop.Abstractions.Auction.IAuctionSession>();
    public global::Carbon.Desktop.Abstractions.Mail.IMailSession Mail => Unused<global::Carbon.Desktop.Abstractions.Mail.IMailSession>();
    public global::Carbon.Desktop.Abstractions.World.Economy.IChestSession Storage => this.Chests ?? s_unusedChests;
    public Carbon.Desktop.Abstractions.World.Activities.ISeasonSession Season => QuietFeatures.Instance;

    public Carbon.Desktop.Abstractions.World.Activities.Runs.IQuestSession Quests => QuietFeatures.Instance;

    public Carbon.Desktop.Abstractions.World.Activities.IPetSession Pets => QuietFeatures.Instance;

    public Carbon.Desktop.Abstractions.World.Activities.ICodexSession Codex => QuietFeatures.Instance;

    public Carbon.Desktop.Abstractions.World.Activities.IAchievementSession Achievements => QuietFeatures.Instance;

    public global::Carbon.Desktop.Abstractions.World.Activities.Runs.IBountySession Bounties => new RecordingBounties(this);
    public global::Carbon.Desktop.Abstractions.World.Social.IDuelSession Duels => Unused<global::Carbon.Desktop.Abstractions.World.Social.IDuelSession>();

    public global::Carbon.Desktop.Abstractions.World.Social.IGuildWarSession GuildWars => Unused<global::Carbon.Desktop.Abstractions.World.Social.IGuildWarSession>();

    public global::Carbon.Desktop.Abstractions.World.Social.IPartySession Parties => Unused<global::Carbon.Desktop.Abstractions.World.Social.IPartySession>();

    public global::Carbon.Desktop.Abstractions.World.Economy.IPlayerTradeSession PlayerTrade => this.Trade ?? Unused<global::Carbon.Desktop.Abstractions.World.Economy.IPlayerTradeSession>();

    /// <summary>Gets or sets the trade session, for tests of the trade.</summary>
    public global::Carbon.Desktop.Abstractions.World.Economy.IPlayerTradeSession? Trade { get; set; }
    public global::Carbon.Desktop.Abstractions.Chat.IChatSession Chat => Unused<global::Carbon.Desktop.Abstractions.Chat.IChatSession>();
    public global::Carbon.Desktop.Abstractions.Social.ISocialSession Social => Unused<global::Carbon.Desktop.Abstractions.Social.ISocialSession>();
    public bool TryHarvestNearbyProp() => throw NotUsed();
    public bool TryPlaceStructure(int tileX, int tileY, Carbon.Contracts.Maps.Building.StructureKind structureType, Carbon.Contracts.Maps.Building.StructureRotation rotation = Carbon.Contracts.Maps.Building.StructureRotation.North) => throw NotUsed();
    public bool TryPlaceStructureBatch(ReadOnlySpan<(int X, int Y)> tiles, Carbon.Contracts.Maps.Building.StructureKind structureType, Carbon.Contracts.Maps.Building.StructureRotation rotation = Carbon.Contracts.Maps.Building.StructureRotation.North) => throw NotUsed();
    public bool TryCastSkill(ushort skillId, Vector2 aimWorldPosition) => Unused<bool>();
    public void SetLockedTarget(ulong networkId) => Unused<bool>();
    public bool CycleNearestHostileTarget(float maxRange = 340f) => Unused<bool>();
    public bool IsLocalPlayerCreative => false;
    public bool IsLocalPlayerFlying => false;
    public bool TryCreativeAdd(ushort itemId, ushort quantity) => this.Record("Creative(AddToBag)");
    public bool TryCreativeSetSlot(ushort itemId, ushort quantity, ushort targetSlot) => this.Record("Creative(SetSlot)");
    public bool TryCreativeClear() => this.Record("Creative(ClearBackpack)");
    public bool TrySetCreativeFlight(bool isFlying) => Unused<bool>();
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public global::Carbon.Desktop.Abstractions.World.Ports.IHeroGrowth Growth => _growth ??= new RecordingGrowth();

    public global::Carbon.Desktop.Abstractions.World.Ports.IHeroPose Pose => _pose ??= new RecordingPose(this);

    public global::Carbon.Desktop.Abstractions.World.Ports.ICombatEventFeed Events => _feed ??= new RecordingFeed();

    public global::Carbon.Desktop.Abstractions.World.Ports.IChunkChanges ChunkChanges => _chunkChanges ??= new RecordingChunkChanges();

    private sealed class RecordingGrowth : global::Carbon.Desktop.Abstractions.World.Ports.IHeroGrowth
    {
        public HeroArchetypeClass HeroClass => Unused<HeroArchetypeClass>();

        public ushort RaceId => 1;

        public CharacterSkillMask UnlockedSkillMask => Unused<CharacterSkillMask>();

        public ushort TrainingSkillId => 0;

        public byte TrainingTargetRank => 0;

        public long TrainingFinishUtcMs => 0L;

        public uint GetAttributePoints(PrimaryAttributeId attribute) => Unused<uint>();

        public byte GetSkillRank(ushort skillId) => Unused<byte>();

        public void CopyEquippedSkillSlots(Span<ushort> destination) => destination.Clear();

        public bool TryAllocateCharacterPoint(PointAllocationKind kind, ushort targetId, ushort amount = 1) => Unused<bool>();

        public bool TryRespecAttributes() => Unused<bool>();

        public bool TryStartSkillTraining(ulong npcNetworkId, ushort skillId) => false;

        public bool TrySkipSkillTraining(ulong npcNetworkId) => false;

        public bool TryCancelSkillTraining(ulong npcNetworkId) => false;

        public bool TryEquipSkillSlot(byte slotIndex, ushort skillId) => false;

        public bool TryToggleRest() => Unused<bool>();
    }

    private sealed class RecordingPose(RecordingWorldSession owner) : global::Carbon.Desktop.Abstractions.World.Ports.IHeroPose
    {
        public global::Carbon.Desktop.Abstractions.World.Ports.IHeroSleep Sleep { get; } = new RecordingSleep(owner);

        public Vector2 Facing => Unused<Vector2>();

        public Vector2 AimDirection => Unused<Vector2>();

        public ActionState Action => owner.World is null ? Unused<ActionState>() : default;

        public float SwingTimer => Unused<float>();

        public float HitFlashTimer => Unused<float>();
    }

    private sealed class RecordingFeed : global::Carbon.Desktop.Abstractions.World.Ports.ICombatEventFeed
    {
        public void DrainCombatEvents(List<CombatFeedbackEvent> destination) => Unused<bool>();

        public void DrainPropImpactEvents(List<PropImpactEvent> destination) => Unused<bool>();

        public void DrainHudNotifications(List<HudNotice> destination) => Unused<bool>();
    }

    private sealed class RecordingChunkChanges : global::Carbon.Desktop.Abstractions.World.Ports.IChunkChanges
    {
        public void DrainDirtyChunks(List<(int ChunkX, int ChunkY)> destination) => Unused<bool>();
    }

    private sealed class RecordingSky(RecordingWorldSession owner) : global::Carbon.Desktop.Abstractions.World.Ports.ISkyView
    {
        public double? ServerSeconds => null;

        public float? TimeHour => null;

        public bool? IsNight => null;

        public global::Carbon.Contracts.Maps.Environment.WeatherKind? Weather => null;

        public float? RainIntensity => null;

        public int? DayNumber => owner.DayNumber;

        public global::Carbon.Contracts.Maps.Environment.MoonPhase? MoonPhase => null;

        public global::Carbon.Contracts.Maps.Environment.NightEventKind NightEvent => default;

        public global::Carbon.Contracts.Maps.Environment.NightEventPhase NightEventPhase => default;
    }

    private sealed class UnusedWaits : global::Carbon.Desktop.Abstractions.World.Ports.ISkillWaitsView
    {
        public float LockRemaining => 0f;

        public float LockDuration => 0f;

        public float Cooldown(ushort skillId) => Unused<float>();
    }

    private sealed class RecordingBounties(RecordingWorldSession owner) : IBountySession
    {
        public bool TryQuery() => owner.Record("Query()");

        public bool TryAccept(byte slotIndex, int tileX = 0, int tileY = 0) => owner.Record($"Accept({slotIndex})");

        public bool TryClaim(byte slotIndex, int tileX = 0, int tileY = 0) => owner.Record($"Claim({slotIndex})");

        public bool TryAbandon(byte slotIndex, int tileX = 0, int tileY = 0) => owner.Record($"Abandon({slotIndex})");

        public BountyBoardView Board => owner.BountyBoard;

        public int? ClockDay => owner.BountyClockDay;

        public float? ClockHour => null;

        public void AskAbandon(byte? slotIndex) => owner.BountyBoard = owner.BountyBoard with { PendingAbandonSlot = slotIndex };
    }

    private sealed class RecordingTrader(RecordingWorldSession owner) : ITraderSession
    {
        public TraderView? ActiveTrader => null;

        public bool TryOpen(ulong traderNetworkId) => owner.Record($"Trade({traderNetworkId})");

        public bool TrySellBatch(ulong traderNetworkId, ReadOnlySpan<TradeBasketLine> lines, long expectedGold) => throw NotUsed();

        public bool TryBuyBatch(ulong traderNetworkId, long epoch, ReadOnlySpan<TradeBasketLine> lines, long expectedGold) => throw NotUsed();

        public bool TryTakeBatchReply(out TradeBatchReply reply) => throw NotUsed();

        public bool TryRepair(ushort slotIndex) => throw NotUsed();

        public void Close() => throw NotUsed();
    }

    private sealed class RecordingSleep(RecordingWorldSession owner) : global::Carbon.Desktop.Abstractions.World.Ports.IHeroSleep
    {
        public global::Carbon.Desktop.Abstractions.World.Views.NightSleepView Night => owner.Night;

        public bool TrySleep()
        {
            if (owner.Night.State != global::Carbon.Contracts.Maps.Days.NightSleepState.Offered)
            {
                return false;
            }

            owner.SleepAsks++;
            return true;
        }
    }

    private sealed class RecordingTravel(RecordingWorldSession owner) : global::Carbon.Desktop.Abstractions.World.Exploration.ITravelSession
    {
        public global::Carbon.Desktop.Abstractions.World.Exploration.WaystoneView Waystones => default;

        public global::Carbon.Desktop.Abstractions.World.Exploration.JourneyView Journey => default;

        public global::Carbon.Desktop.Abstractions.World.Exploration.ShrineView Shrines => owner.Shrines;

        public bool TryListWaystones(int tileX, int tileY) => false;

        public bool TryRenameWaystone(int tileX, int tileY, string name) => false;

        public bool TryPray(int tileX, int tileY) => false;
    }

    private sealed class RecordingForge(RecordingWorldSession owner) : global::Carbon.Desktop.Abstractions.World.Economy.IForgeSession
    {
        public float FeedbackTimer => Unused<float>();

        public global::Carbon.Contracts.Items.Forge.EnhancementOutcome LastOutcome => global::Carbon.Contracts.Items.Forge.EnhancementOutcome.None;

        public byte LastNewLevel => 0;

        public uint ForgeResultSerial => 0U;

        public global::Carbon.Desktop.Abstractions.World.Views.EnchantOutcomeView LastEnchantResult => default;

        public uint EnchantResultSerial => 0U;

        public global::Carbon.Desktop.Abstractions.World.Views.ForgeSeriesView LastSeries => global::Carbon.Desktop.Abstractions.World.Views.ForgeSeriesView.None;

        public bool TryUpgrade(ushort slotIndex, ushort protectionItemId = 0, byte attempts = 1) => owner.Record($"Upgrade({slotIndex},{protectionItemId},{attempts})");

        public global::Carbon.Desktop.Abstractions.World.Views.DrillSeriesView LastDrill => global::Carbon.Desktop.Abstractions.World.Views.DrillSeriesView.None;

        public uint DrillResultSerial => 0U;

        public bool TryDrill(ushort slotIndex, byte attempts) => owner.Record($"Drill({slotIndex},{attempts})");

        public bool TryEnchant(ushort slotIndex, ushort scrollItemId) => false;

        public bool TryCleanse(ushort slotIndex, ushort scrollItemId, byte lineIndex) => false;

        public bool TryReroll(ushort slotIndex, ushort scrollItemId, byte lineIndex) => false;

        public bool TrySetGem(ushort slotIndex, byte socketIndex, ushort gemSlotIndex) => false;

        public bool TryRemoveGem(ushort slotIndex, byte socketIndex) => false;

        public bool TryCutGem(ushort slotIndex) => false;

        public bool TryCombineGems(ushort slotIndex) => false;
    }

    // Handing the port over is no use of it: a window is given it with its input. Every call on it still fails the test.
    private static readonly UnusedChests s_unusedChests = new();

    private sealed class UnusedChests : global::Carbon.Desktop.Abstractions.World.Economy.IChestSession
    {
        public global::Carbon.Desktop.Abstractions.World.Economy.ChestView? Active => throw NotUsed();

        public bool TryOpen(int tileX, int tileY) => throw NotUsed();

        public bool TryPut(byte chestSlot, ushort bagSlot, ushort quantity, ushort expectedItemId) => throw NotUsed();

        public bool TryTake(byte chestSlot, ushort bagSlot, ushort quantity, ushort expectedItemId) => throw NotUsed();

        public void Close() => throw NotUsed();

        public bool TryTakeAccessLost() => throw NotUsed();

        public void WatchStorage(global::Carbon.Contracts.Items.Storage.StorageWatchPurpose purpose) => throw NotUsed();

        public bool TryQuickStack(ulong excludedSlots) => throw NotUsed();

        public int? TryTakeQuickStack() => throw NotUsed();
    }
}
