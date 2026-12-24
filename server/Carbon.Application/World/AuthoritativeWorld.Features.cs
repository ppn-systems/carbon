// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS.Components;
using Carbon.Application.World.Admin;
using Carbon.Abstractions.World.Admin;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.World.Creative;
using Carbon.Abstractions.Permissions;
using Carbon.Application.World.Duels;
using Carbon.Progression.Characters;
using Carbon.Application.World.StatusEffects;
using Carbon.Application.World.Bouts;
using Carbon.Combat.Statuses;
using Carbon.Application.World.Death;
using Carbon.Contracts.Entities;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Mounts;
using Carbon.Application.World.Boats;
using Carbon.Application.World.Parties;
using Carbon.Abstractions.Social;
using Carbon.Application.World.WorldChat;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Achievements;
using Carbon.Application.World.Deeds;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Social;
using Carbon.Economy.Rift;
using Carbon.Maps.Generators;
using Carbon.Progression.Achievements;
using System;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Tower;
using Carbon.Application.World.War;
using Carbon.Application.World.Defence;
using Carbon.Application.World.Arenas;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commands;
using Carbon.Application.World.FastTravel;
using Carbon.Application.World.Fishing;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Application.World.LuckyWheel;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Props;
using Carbon.Application.World.Weather;
using Carbon.Maps.Weather;
using Carbon.Simulation.ECS;
using Carbon.Application.World.Players;
using Carbon.Maps.Building.Placement;
using Carbon.Application.World.Farming;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Application.World.WorldBoss;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Treasure;
using Carbon.Contracts.Common;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Items;
using Carbon.Items.Containers;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World;

/// <summary>
/// The features that are classes of their own (ADR-111). The world creates them, calls them at its points of the tick,
/// forwards its ports to them and serves the narrow interfaces they ask for. They hold their own state.
/// </summary>
public sealed partial class AuthoritativeWorld :
    IWaystoneWorldEndpoint, IWorldClock, ICharacterChanges, IBagLocks, ISlotSender,
    INearbyViewers, IPlayerHitReactions, IEventBoss, IPlayerDeeds, IToolWear, IMonsterBinding,
    IPlayerFates, ISystemNotices, IPlayerVehicles, IPowerRewards, IGatedSaves,
    IPlayerGrowth, INearbyPlayerQuery, IDiamondFeeCollector, IGoldFeeCollector, IHeldItemWear, ICombatHits, IBoutDefeats, ICasts, ISurvivalStates, IWarFallen, IArenaFallen, IBoutPulses, IMonsterPulses, IMealInterrupts, IRiders, IWornGear, IBoutExits, IWorldPopulation
{
    private readonly FastTravelService _fastTravel;
    private readonly LuckyWheelService _luckyWheel;
    private readonly WeatherService _weather;
    private readonly FishingService _fishing;
    private readonly TreasureService _treasure;
    private readonly ArenaGrounds _arenas;
    private readonly TowerService _tower;
    private readonly RiftService _rift;
    private readonly PetService _pets;
    private readonly PropRegrowthService _propRegrowth;
    private readonly WarfieldService _warfield;
    private readonly WorldBossService _worldBoss;
    private readonly FarmingService _farming;
    private readonly BaseDefenceService _baseDefence;

    /// <summary>What breaks and comes back. Construction, farming and replication read it too.</summary>
    private readonly DefenceGrounds _defence;

    private readonly AchievementRecorder _achievementRecorder;

    // Set around a build job step, so the completion callback knows whose work finished.
    private PlayerState? _buildingPlayer;

    private readonly QuestService _questService;

    private readonly WorldChatService _chat;

    private readonly PartyShare _partyShare = new();
    private readonly PartyRewards _partyRewards;

    private readonly BoatService _boats;

    private readonly MountService _mounts;

    private const float SpoilageStepSeconds = 1f;

    private readonly SurvivalService _survival;

    private readonly PlayerDeathService _death;

    private readonly StatusPulseService _statusPulses;

    private readonly BoutService _bouts;

    private readonly CreativeModeService _creative;

    private readonly WorldAdminService _admin;
    private string[]? _worldIds;

    /// <summary>The queue of hunt writes. The world flushes it with its other saves.</summary>
    private readonly TreasureHuntLedger _treasureLedger;

    /// <summary>The weather rules of this world, or null when its weather never changes. Farming reads them too.</summary>
    private readonly WeatherRules? _weatherRules;

    // What the features ask of the world.

    ulong IWorldClock.CurrentTick => _currentTick;

    bool IWorldClock.IsDrainingCommands => _isTickDraining;

    void ICharacterChanges.MarkDirty(PlayerState state, bool inventoryChanged) => this.MarkCharacterDirtyLocked(state, inventoryChanged);

    void ISlotSender.SendSlots(ulong connectionId, ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots) =>
        SendSlotsOutbound(_outboundSink, connectionId, slots);

    void INearbyViewers.CollectViewers(Vector2 target, List<ulong> output) => this.CollectNearbyConnectionsAroundWorldLocked(target, output);

    void IPlayerHitReactions.OnHit(PlayerState state)
    {
        if (this.IsAboardLocked(state))
        {
            this.WearBoatLocked(state, _chunkWorld.WaterRules.BoatWearPerHit);
        }

        this.UnsaddleOnHitLocked(state);
        this.WakeLocked(state);
        this.InterruptMealOnDamageLocked(state);
    }

    bool IEventBoss.IsEventBoss(Entity monster) => this.IsEventBoss(monster);

    void IPowerRewards.Grant(PlayerState state, ulong amount) => this.GrantPowerAndPotentialLocked(state, amount);

    bool IPlayerVehicles.IsAboard(PlayerState state) => this.IsAboardLocked(state);

    bool IPlayerVehicles.IsRiding(PlayerState state) => this.IsRidingLocked(state);

    private bool IsEventBoss(Entity monster) => _worldBoss.IsEventBoss(monster);

    Task<List<Exception>?> IGatedSaves.SaveRowsGatedAsync(CancellationToken ct) => this.SaveRowsGatedAsync(ct);

    void IPlayerDeeds.RecordDeed(PlayerState state, AchievementDeed deed, uint subject, uint amount) =>
        this.OnAchievementDeedLocked(state, deed, subject, amount);

    void IPlayerDeeds.RecordQuestDeed(PlayerState state, PlayerDeed deed, uint target, int count) => this.OnPlayerDeedLocked(state, deed, target, count);

    void IToolWear.WearHeldItem(PlayerState state, in ItemSlot held, float loss) => _ = this.DegradeActiveSlotDurabilityLocked(state, in held, loss, out _);

    void IPlayerDeeds.ReachCounter(Guid characterId, AchievementCounter counter, uint value) => this.Achievements?.Reach(characterId, counter, value);

    void IMonsterBinding.BindSpawnedMonsters() => this.BindSpawnedMonstersLocked();

    // Tower and the arenas it shares with the rifts.

    /// <summary>Gets whether this world is the challenge tower.</summary>
    public bool IsTowerWorld => string.Equals(this.GeneratorKind, WorldGeneratorFactory.TowerKind, StringComparison.OrdinalIgnoreCase);

    /// <summary>ADR-095: arenas are bare; nothing is built, planted or harvested there.</summary>
    private bool IsBuildingForbidden => this.IsSafeZoneWorld || this.IsArenaWorld;

    internal void SetTowerReturnCallback(Func<ulong, Task> callback) => _arenas.SetReturnCallback(callback);

    internal bool HasTowerRun(Guid characterId) => _tower.HasTowerRun(characterId);

    internal bool IsTowerEntryLocked(ulong connectionId) => _tower.IsTowerEntryLocked(connectionId);

    internal TowerError TryReserveTowerArena(Guid characterId, int floor, out Vector2 entry) => _tower.TryReserveTowerArena(characterId, floor, out entry);

    internal bool StartTowerRun(Guid characterId, ulong connectionId) => _tower.StartTowerRun(characterId, connectionId);

    internal void ReleaseTowerRun(Guid characterId) => _tower.ReleaseTowerRun(characterId);

    internal bool TryLeaveTower(ulong connectionId) => _tower.TryLeaveTower(connectionId);

    internal Task<TowerProgressRecord> LoadTowerProgressAsync(Guid characterId, int unsavedBest) => _tower.LoadTowerProgressAsync(characterId, unsavedBest);

    internal int GetUnsavedTowerBest(Guid characterId) => _tower.GetUnsavedTowerBest(characterId);

    internal TowerError ValidateTowerKeeper(ulong connectionId, ulong npcNetworkId, out Guid characterId) =>
        _tower.ValidateTowerKeeper(connectionId, npcNetworkId, out characterId);

    internal Task<TowerStatusSnapshot> QueryTowerAsync(Guid characterId, int unsavedBest) => _tower.QueryTowerAsync(characterId, unsavedBest);

    internal Task<TowerStatusSnapshot> ClaimTowerRewardAsync(ulong connectionId, ulong npcNetworkId, byte floor, int unsavedBest) =>
        _tower.ClaimTowerRewardAsync(connectionId, npcNetworkId, floor, unsavedBest);

    private void AbandonTowerRunLocked(Guid characterId) => _tower.AbandonTowerRunLocked(characterId);

    private void DieInTowerLocked(PlayerState victim) => _tower.DieInTowerLocked(victim);

    private bool IsLeavingTowerLocked(PlayerState victim) => _tower.IsLeavingTowerLocked(victim);

    private void StepTowerLocked() => _tower.StepTowerLocked();

    private void FailPendingTowerPayments() => _tower.FailPendingTowerPayments();

    private Task SaveTowerBestAsync(CancellationToken ct) => _tower.SaveTowerBestAsync(ct);

    private void DispatchTowerOutputs()
    {
        if (_arenas.Dispatch())
        {
            _ = this.SaveTowerBestAsync(CancellationToken.None);
            this.SaveRiftProgress();
        }
    }

    void IPlayerFates.Kill(PlayerState victim, ulong killerNetworkId, Vector2 deathPos, DeathCause cause) =>
        this.KillPlayerLocked(victim, killerNetworkId, deathPos, cause);

    void IPlayerFates.Respawn(PlayerState state, bool teleportToSanctuary) => this.RespawnLocked(state, teleportToSanctuary);

    void IPlayerFates.DropAggro(Entity victim, Vector2 deathPos) => this.ClearAggroAgainstTargetLocked(victim, deathPos);

    void ISystemNotices.Queue(ulong connectionId, SystemNoticeKind kind, string[] args) => this.QueueSystemNoticeLocked(connectionId, kind, args);

    // Rifts.

    /// <summary>Gets whether this world holds the party rifts.</summary>
    public bool IsRiftWorld => string.Equals(this.GeneratorKind, WorldGeneratorFactory.RiftKind, StringComparison.OrdinalIgnoreCase);

    /// <summary>A world of closed arenas: nothing there pays, drops or is built (ADR-095, ADR-106).</summary>
    private bool IsArenaWorld => this.IsTowerWorld || this.IsRiftWorld;

    internal RiftLedger? RiftLedger => _rift.RiftLedger;

    internal RiftTable? RiftTable => _rift.RiftTable;

    internal DateTimeOffset RiftNow => _rift.RiftNow;

    /// <summary>Gets or sets how many rooms of a run empty themselves (<c>CARBON_DEBUG_RIFT_CLEAR</c>, screenshot tool).</summary>
    internal byte DebugRiftClearRooms
    {
        get => _rift.DebugRiftClearRooms;
        set => _rift.DebugRiftClearRooms = value;
    }

    internal (RiftModifier First, RiftModifier Second) RollRiftModifiers() => _rift.RollRiftModifiers();

    internal RiftError ValidateRiftKeeper(ulong connectionId, ulong npcNetworkId) => _rift.ValidateRiftKeeper(connectionId, npcNetworkId);

    internal bool TryReadRiftPlayer(ulong connectionId, out Guid characterId, out string name, out bool ready) =>
        _rift.TryReadRiftPlayer(connectionId, out characterId, out name, out ready);

    internal int TryReserveRift(long partyId, int tier, RiftModifier first, RiftModifier second, IReadOnlyList<(Guid Id, string Name)> members) =>
        _rift.TryReserveRift(partyId, tier, first, second, members);

    internal void BeginRift(int zone, long partyId, IReadOnlyList<Guid> arrived) => _rift.BeginRift(zone, partyId, arrived);

    internal bool HasRiftMember(Guid characterId) => _rift.HasRiftMember(characterId);

    internal bool TryLeaveRift(ulong connectionId) => _rift.TryLeaveRift(connectionId);

    internal void LogRiftStoreFailure(Exception ex) => _rift.LogRiftStoreFailure(ex);

    private void AbandonRiftLocked(Guid characterId) => _rift.AbandonRiftLocked(characterId);

    private void DieInRiftLocked(PlayerState victim) => _rift.DieInRiftLocked(victim);

    private void StepRiftLocked() => _rift.StepRiftLocked();

    private void OnRiftMonsterKilledLocked(Vector2 position) => _rift.OnRiftMonsterKilledLocked(position);

    private void OnRiftMonsterHit(Entity attacker, float dealt) => _rift.OnRiftMonsterHit(attacker, dealt);

    private void SaveRiftProgress() => _rift.SaveRiftProgress();

    private Task SaveRiftProgressAsync(CancellationToken ct) => _rift.SaveRiftProgressAsync(ct);

    // Seasons.

    internal Seasons.SeasonService Seasons => _seasons;

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSeasonExchangeAsync(ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity) =>
        _commands.SubmitEntityCommandAsync(WorldCommandKind.SeasonExchange, connectionId, keeperNetworkId, itemId, quantity);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSeasonSwitchAsync(ulong connectionId, SeasonKind? season) =>
        _commands.SubmitAsync(
            WorldCommandKind.SeasonSwitch, connectionId, arg0: season is { } forced ? (ushort)forced : Application.World.Seasons.SeasonService.FollowsCalendar);

    /// <inheritdoc cref="Application.World.Seasons.SeasonService.TrySwitch"/>
    public OpStatus TrySeasonSwitch(ushort season) => _seasons.TrySwitch(season);

    /// <inheritdoc cref="Application.World.Seasons.SeasonService.TryExchange"/>
    public OpStatus TrySeasonExchange(ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity) =>
        _seasons.TryExchange(connectionId, keeperNetworkId, itemId, quantity);

    internal void TryDropSeasonTokenLocked(PlayerState attacker, int attackerStage, in NpcActorProfile meta, ulong monsterNetworkId, Vector2 position) =>
        _seasons.TryDropTokenLocked(attacker, attackerStage, in meta, monsterNetworkId, position);

    private bool IsHoldingFireworkLocked(PlayerState state, byte hotbarSlot) => _seasons.IsHoldingFireworkLocked(state, hotbarSlot);

    // Treasure maps.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTreasureActionAsync(ulong connectionId, TreasureAction action) =>
        _commands.SubmitAsync(WorldCommandKind.TreasureDig, connectionId, arg0: (ushort)action);

    /// <inheritdoc cref="TreasureService.TryTreasureAction"/>
    public OpStatus TryTreasureAction(ulong connectionId, TreasureAction action) => _treasure.TryTreasureAction(connectionId, action);

    /// <summary>Tests: waits for pending hunt loads and site searches.</summary>
    internal Task WaitForTreasureWorkAsync() => _treasure.WaitForTreasureWorkAsync();

    /// <summary>Tests: stacks lying on the ground.</summary>
    internal int GroundLootCount => _groundLoot.Count;

    /// <summary>Tests: the item of every stack on the ground.</summary>
    internal IEnumerable<uint> GroundLootItemIds
    {
        get
        {
            foreach (GroundLootEntry entry in _groundLoot.Entries)
            {
                yield return entry.Item.ItemId;
            }
        }
    }

    /// <summary>Tests: the holds and trade marks that decide what a flush saves.</summary>
    internal Persistence.CharacterPersistenceService Persistence => _persistence;

    /// <summary>Tests: the secret hunt of a character.</summary>
    internal TreasureHunt? FindHunt(Guid characterId) => _treasure.FindHunt(characterId);

    /// <summary>The crypt chest seeder, so a test can fill a chest without building a cavern.</summary>
    internal Caverns.CavernCryptCoordinator Crypts => _crypts;

    private bool TryUseTreasureMapLocked(PlayerState state, uint itemId) => _treasure.TryUseTreasureMapLocked(state, itemId);

    private void StartTreasureLoad(ulong connectionId, PlayerState state) => _treasure.StartTreasureLoad(connectionId, state);

    private void LeaveTreasureLocked(Guid characterId) => _treasure.LeaveTreasureLocked(characterId);

    private void StepTreasureLocked() => _treasure.StepTreasureLocked();

    private bool IsTreasureGuardLocked(ulong monsterNetworkId) => _treasure.IsTreasureGuardLocked(monsterNetworkId);

    private bool IsTreasureGuardLocked(Entity entity) => _treasure.IsTreasureGuardLocked(entity);

    private bool TryTakeKilledGuardLocked(ulong monsterNetworkId) => _treasure.TryTakeKilledGuardLocked(monsterNetworkId);

    private void TryDropTreasureMapLocked(PlayerState attacker, int attackerStage, in NpcActorProfile meta, ulong monsterNetworkId, Vector2 position) =>
        _treasure.TryDropTreasureMapLocked(attacker, attackerStage, in meta, monsterNetworkId, position);

    private uint RollCryptTreasureMapLocked(int tileX, int tileY) => _treasure.RollCryptTreasureMapLocked(tileX, tileY);

    private PlayerState? FindPlayerByCharacterLocked(Guid characterId) => _players.FindByCharacter(characterId);

    private Task FlushTreasureAsync(CancellationToken ct) => _treasure.FlushTreasureAsync(ct);

    // Fishing.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFishingCastAsync(ulong connectionId, int tileX, int tileY) =>
        _commands.SubmitAsync(WorldCommandKind.FishingCast, connectionId, tileX: tileX, tileY: tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFishingReelAsync(ulong connectionId) =>
        _commands.SubmitAsync(WorldCommandKind.FishingReel, connectionId, tileX: 0, tileY: 0);

    /// <inheritdoc cref="FishingService.TryFishingCast"/>
    public OpStatus TryFishingCast(ulong connectionId, int tileX, int tileY) => _fishing.TryFishingCast(connectionId, tileX, tileY);

    /// <inheritdoc cref="FishingService.TryFishingReel"/>
    public OpStatus TryFishingReel(ulong connectionId) => _fishing.TryFishingReel(connectionId);

    private void StepFishingLocked() => _fishing.StepLocked();

    private void EndFishingLocked(PlayerState state, FishingPhase result) => _fishing.EndLocked(state, result);

    private WaterDepthTier FishingTierLocked(int tileX, int tileY) => _fishing.TierAt(tileX, tileY);

    // Weather.

    /// <summary>Test seam: the weather right now.</summary>
    internal WeatherKind CurrentWeather
    {
        get
        {
            lock (_gate)
            {
                return _environment.Weather;
            }
        }
    }

    /// <summary>Test seam: the status effects, to set an actor burning.</summary>
    internal StatusEffects.StatusEffectService StatusService => _statusEffects;

    internal float DetectionScaleAt(Vector2 position) => _weather.DetectionScaleAt(position);

    private void StepWeatherLocked() => _weather.StepWeatherLocked();

    private void ExtinguishInRainLocked() => _weather.ExtinguishInRainLocked();

    private void StepLightningLocked() => _weather.StepLightningLocked();

    // Lucky wheel.

    /// <inheritdoc/>
    public ValueTask<LuckyWheelSpinReceipt> SubmitLuckyWheelSpinAsync(ulong connectionId, ulong npcNetworkId, byte spinCount) =>
        _luckyWheel.SubmitLuckyWheelSpinAsync(connectionId, npcNetworkId, spinCount);

    /// <inheritdoc cref="LuckyWheelService.TrySpinLuckyWheel"/>
    public LuckyWheelSpinReceipt TrySpinLuckyWheel(ulong connectionId, ulong npcNetworkId, byte spinCount) =>
        _luckyWheel.TrySpinLuckyWheel(connectionId, npcNetworkId, spinCount);

    private void DrainLuckyWheelSpinsLocked() => _luckyWheel.DrainSpinsLocked();

    private void FailPendingLuckyWheelSpins() => _luckyWheel.FailPendingSpins();

    // Fast travel.

    /// <inheritdoc/>
    string IWaystoneWorldEndpoint.Id => this.WorldId;

    /// <inheritdoc/>
    WorldKind IWaystoneWorldEndpoint.Kind => this.WorldKind;

    /// <summary>Gets the world spawn tile coordinate.</summary>
    public (int TileX, int TileY) SpawnTile => (
        (int)MathF.Floor(_chunkWorld.SpawnWorldPosition.X / this.TileSize),
        (int)MathF.Floor(_chunkWorld.SpawnWorldPosition.Y / this.TileSize));

    internal void SetHomeRecallCallback(Func<ulong, Task> callback) => _fastTravel.SetHomeRecallCallback(callback);

    /// <inheritdoc/>
    public bool TryFindOwnedBed(ulong ownerId, out int tileX, out int tileY) => _fastTravel.TryFindOwnedBed(ownerId, out tileX, out tileY);

    /// <inheritdoc/>
    public void CollectWaystones(ulong ownerId, List<(int TileX, int TileY)> results) => _fastTravel.CollectWaystones(ownerId, results);

    /// <summary>Gets the structure owner id for the player bound to <paramref name="connectionId"/>.</summary>
    public bool TryGetOwnerId(ulong connectionId, out ulong ownerId) => _fastTravel.TryGetOwnerId(connectionId, out ownerId);

    /// <inheritdoc cref="FastTravelService.TryValidateStructureAccess"/>
    public bool TryValidateStructureAccess(
        ulong connectionId,
        int tileX,
        int tileY,
        StructureKind expectedKind,
        out ulong ownerId,
        float maxRadiusTiles = 4.5f) =>
        _fastTravel.TryValidateStructureAccess(connectionId, tileX, tileY, expectedKind, out ownerId, maxRadiusTiles);

    private bool QueueHomeRecallLocked(PlayerState state) => _fastTravel.QueueHomeRecallLocked(state);

    private void DispatchHomeRecalls() => _fastTravel.Dispatch();
    // Pets.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitPetCommandAsync(ulong connectionId, PetAction action, byte slot, byte bagSlot) =>
        _commands.SubmitAsync(WorldCommandKind.PetCommand, connectionId, (ushort)action, slot, bagSlot);

    /// <inheritdoc cref="PetService.TryPetCommand"/>
    public OpStatus TryPetCommand(ulong connectionId, PetAction action, byte slot, byte bagSlot) =>
        _pets.TryPetCommand(connectionId, action, slot, bagSlot);

    // What one blow records for taming, without the blow (tests).
    internal void NoteTameDamage(PlayerState attacker, ulong monsterNetworkId, float damage) => _pets.NoteTameDamage(attacker, monsterNetworkId, damage);

    private bool TryUseTamingTreatLocked(PlayerState state, uint itemId) => _pets.TryUseTamingTreatLocked(state, itemId);

    private NpcActorProfile NoteTameDamageLocked(PlayerState attacker, ulong monsterNetworkId, NpcActorProfile meta, float damage) =>
        _pets.NoteTameDamageLocked(attacker, monsterNetworkId, meta, damage);

    private void NotePetOwnerTargetLocked(PlayerState owner, ulong monsterNetworkId) => _pets.NotePetOwnerTargetLocked(owner, monsterNetworkId);

    private void NotePetOwnerAttackerLocked(PlayerState owner, Entity attacker) => _pets.NotePetOwnerAttackerLocked(owner, attacker);

    private void GrowPetLocked(PlayerState owner, int monsterLevel) => _pets.GrowPetLocked(owner, monsterLevel);

    private void StepPetsLocked(float dt) => _pets.StepPetsLocked(dt);

    private void RemovePetLocked(PlayerState state) => _pets.RemovePetLocked(state);

    private bool TryResolvePetIdentity(ulong networkId, out SpawnIdentity identity) => _pets.TryResolvePetIdentity(networkId, out identity);

    // Prop regrowth.

    /// <summary>
    /// Plants the sapling in the player's active hotbar slot on a tile within build reach (ADR-040 D1). Synchronous form
    /// for tests; players plant with the primary action while holding a sapling.
    /// </summary>
    /// <inheritdoc cref="PropRegrowthService.TryPlantSapling"/>
    public OpStatus TryPlantSapling(ulong connectionId, int tileX, int tileY) =>
        this.IsBuildingForbidden ? OpStatus.Forbidden : _propRegrowth.TryPlantSapling(connectionId, tileX, tileY);

    private OpStatus PlantSaplingLocked(PlayerState state, int tileX, int tileY) => _propRegrowth.PlantSaplingLocked(state, tileX, tileY);

    private void StepPropRegrowthLocked() => _propRegrowth.StepLocked();

    private int StageTreesAroundLocked(int spawnX, int spawnY) => _propRegrowth.StageTreesAroundLocked(spawnX, spawnY);

    private int PlantGroveLocked(int spawnX, int spawnY) => _propRegrowth.PlantGroveLocked(spawnX, spawnY);

    // Guild war.

    /// <summary>Gets whether this world is the guild war battlefield.</summary>
    public bool IsWarWorld => string.Equals(this.GeneratorKind, WorldGeneratorFactory.WarfieldKind, StringComparison.OrdinalIgnoreCase);

    internal GuildWarService? War => _warfield.War;

    /// <inheritdoc cref="WarfieldService.AttachGuildWarAsync"/>
    internal Task AttachGuildWarAsync(IGuildWarRoster roster, IGuildWarStore? store, Action<GuildWarMove> onMove) =>
        _warfield.AttachGuildWarAsync(roster, store, onMove);

    /// <inheritdoc cref="WarfieldService.ExpectWarFighter"/>
    internal void ExpectWarFighter(CharacterRecord home, uint matchId) => _warfield.ExpectWarFighter(home, matchId);

    /// <inheritdoc cref="WarfieldService.WarArrivalFailed"/>
    internal void WarArrivalFailed(uint matchId, Guid characterId, ulong connectionId) =>
        _warfield.WarArrivalFailed(matchId, characterId, connectionId);

    /// <inheritdoc cref="WarfieldService.IsFreeForWar"/>
    internal bool IsFreeForWar(ulong connectionId) => _warfield.IsFreeForWar(connectionId);

    private void AttachWarFighterLocked(PlayerState state) => _warfield.AttachWarFighterLocked(state);

    private void DispatchGuildWar() => _warfield.DispatchGuildWar();

    // World boss.

    internal BossClaimBoard BossClaims
    {
        get => _worldBoss.BossClaims;
        set => _worldBoss.BossClaims = value;
    }

    /// <summary>Sends a line to every player of every world; without it only this world hears.</summary>
    internal Action<SystemNoticeKind, string[]>? WorldBossNotices
    {
        set => _worldBoss.Broadcast = value;
    }

    /// <summary>Test seams.</summary>
    internal WorldBossPhase WorldBossPhase => _worldBoss.WorldBossPhase;

    internal bool WorldBossSearching => _worldBoss.WorldBossSearching;

    internal Entity WorldBossEntity => _worldBoss.WorldBossEntity;

    internal BossContribution WorldBossShareOf(Guid characterId) => _worldBoss.WorldBossShareOf(characterId);

    internal Vector2 WorldBossSpot => _worldBoss.WorldBossSpot;

    internal ushort WorldBossArchetype => _worldBoss.WorldBossArchetype;

    internal int WorldBossLevel => _worldBoss.WorldBossLevel;

    internal float WorldBossLairHealth => _worldBoss.WorldBossLairHealth;

    internal void AfflictWorldBoss(ulong connectionId, string effectKey) => _worldBoss.AfflictWorldBoss(connectionId, effectKey);

    internal void MeasureWorldBossTick() => _worldBoss.MeasureWorldBossTick();

    /// <summary>Test seam: a blow on the boss through the same hooks a real hit calls.</summary>
    internal void LandBlowOnWorldBoss(ulong connectionId, float damage)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || !_worldBoss.WorldBossEntity.IsValid ||
                !_simulation.TryGetNetworkIdentity(_worldBoss.WorldBossEntity, out NetworkIdentity boss))
            {
                return;
            }

            Entity target = _worldBoss.WorldBossEntity;
            if (_statusEffects.TryGetBuffer(target, out Carbon.Combat.Statuses.StatusEffectBuffer struck))
            {
                struck.LastBlow = damage;
            }

            HealthComponent hp = _simulation.Entities.GetHealth(target);
            float left = MathF.Max(0f, hp.Current - damage);
            _simulation.Entities.SetHealth(target, new HealthComponent(left, hp.Max));
            this.OnMonsterDamagedLocked(state, boss.NetworkId, hp.Current - left, left <= 0f);
            if (left <= 0f)
            {
                Vector2 at = _simulation.Entities.GetTransform(target).Position;
                this.OnMonsterKilledLocked(state, boss.NetworkId, at);
                _simulation.DespawnEntity(target);
            }
        }
    }

    /// <summary>Test seam: a hit through the combat path every swing, shot and skill takes.</summary>
    internal void StrikeWorldBoss(ulong connectionId, float damage)
    {
        lock (_gate)
        {
            if (_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                _combatHitScratch[0] = _worldBoss.WorldBossEntity;
                _ = this.ApplyMonsterHitsFromScratchLocked(
                    state, _simulation.Entities.GetTransform(_worldBoss.WorldBossEntity).Position, Vector2.UnitX, 1, damage, false, 0f);
            }
        }
    }

    internal void CollectConnections(List<ulong> into)
    {
        lock (_gate)
        {
            foreach (KeyValuePair<ulong, PlayerState> pair in _players)
            {
                into.Add(pair.Key);
            }
        }
    }

    // Farming.

    /// <summary>Gets whether a character that left this world still has to be saved here with the plots.</summary>
    internal bool OwesCharacterSaves => _farming.OwesCharacterSaves;

    /// <summary>Gets the save started by the latest harvest.</summary>
    internal Task HarvestSave => _farming.HarvestSave;

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFarmActionAsync(ulong connectionId, FarmActionKind action, int tileX, int tileY) =>
        _farming.SubmitFarmActionAsync(connectionId, action, tileX, tileY);

    /// <summary>
    /// Plants, waters, harvests or clears the plot with the held item. Synchronous form used by the tick and tests;
    /// handlers use <see cref="SubmitFarmActionAsync"/>. A refused request changes nothing.
    /// </summary>
    public OpStatus TryFarmAction(ulong connectionId, FarmActionKind action, int tileX, int tileY) =>
        _farming.TryFarmAction(connectionId, action, tileX, tileY);

    /// <inheritdoc/>
    public bool TryPopulateFarmPlotSync(ulong connectionId, int chunkX, int chunkY, int start, FarmPlotSync packet) =>
        _farming.TryPopulateFarmPlotSync(connectionId, chunkX, chunkY, start, packet);

    // Base defence.

    /// <summary>Gets the running battles (test seam).</summary>
    internal IReadOnlyList<DefenceBattle> DefenceBattles => _defence.Battles;

    /// <summary>Gets the combat power of the player of a connection (test seam).</summary>
    internal ulong PowerOf(ulong connectionId) => _players.TryGetByConnection(connectionId, out PlayerState? player) ? player.Power : 0UL;

    /// <summary>Gets the equivalent monster stage of a combat power (test seam).</summary>
    internal int EquivalentStage(ulong power) => _progressionService.Config.GetEquivalentStage(power);

    /// <summary>Holds or releases the saves of a character, as a guild vault commit does (test seam).</summary>
    internal void HoldSaves(Guid characterId, bool hold)
    {
        lock (_gate)
        {
            if (hold)
            {
                _persistence.Hold(characterId);
            }
            else
            {
                _persistence.Unhold(characterId);
            }
        }
    }

    /// <summary>Places a finished structure owned by a character, without materials (test seam).</summary>
    internal BuildOutcomeCode PlaceOwnedStructure(Guid characterId, int tileX, int tileY, StructureKind type, StructureRotation rotation)
    {
        lock (_gate)
        {
            BuildActor actor = new(StructureOwners.OwnerIdOf(characterId), tileX, tileY, byte.MaxValue);
            return _construction.PlaceCreativeInstant(in actor, tileX, tileY, type, rotation).Code;
        }
    }

    /// <summary>Kills every battle monster through the kill path, as the player of a connection would (test seam).</summary>
    internal void SlayBattleMonsters(ulong connectionId)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? player))
            {
                return;
            }

            foreach (DefenceBattle battle in _defence.Battles)
            {
                foreach (Entity monster in battle.Monsters)
                {
                    if (!_simulation.Entities.IsAlive(monster) || !_simulation.TryGetNetworkIdentity(monster, out NetworkIdentity identity))
                    {
                        continue;
                    }

                    this.OnMonsterKilledLocked(player, identity.NetworkId, _simulation.Entities.GetTransform(monster).Position);
                    _simulation.DespawnEntity(monster);
                }
            }
        }
    }

    // Achievements.

    /// <summary>Gets or sets the achievement ledger shared by every world; <see langword="null"/> turns it off.</summary>
    public AchievementLedger? Achievements
    {
        get => _achievementRecorder.Ledger;
        set => _achievementRecorder.Ledger = value;
    }

    private void OnAchievementDeedLocked(PlayerState state, AchievementDeed deed, uint subject = 0U, uint amount = 1U) =>
        _achievementRecorder.OnAchievementDeedLocked(state, deed, subject, amount);

    void IPlayerGrowth.GrantPowerAndPotential(PlayerState state, ulong amount) => this.GrantPowerAndPotentialLocked(state, amount);

    void IPlayerGrowth.SyncStats(PlayerState state, bool leveledUp) => this.EnqueueStatsSyncLocked(state, leveledUp);

    void IPlayerGrowth.StageLevelChange(PlayerState state) => this.StageLevelChangeLocked(state);

    // Quests.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestAcceptAsync(ulong connectionId) =>
        _commands.SubmitAsync(WorldCommandKind.QuestAccept, connectionId, arg0: 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestTurnInAsync(ulong connectionId, ulong npcNetworkId) =>
        _commands.SubmitEntityCommandAsync(WorldCommandKind.QuestTurnIn, connectionId, npcNetworkId, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestTrackAsync(ulong connectionId, bool tracked) =>
        _commands.SubmitAsync(WorldCommandKind.QuestTrack, connectionId, arg0: tracked ? (ushort)1 : (ushort)0);

    /// <inheritdoc cref="QuestService.TryAcceptQuest"/>
    public OpStatus TryAcceptQuest(ulong connectionId) => _questService.TryAcceptQuest(connectionId);

    /// <inheritdoc cref="QuestService.TryTurnInQuest"/>
    public OpStatus TryTurnInQuest(ulong connectionId, ulong npcNetworkId) => _questService.TryTurnInQuest(connectionId, npcNetworkId);

    /// <inheritdoc cref="QuestService.TryTrackQuest"/>
    public OpStatus TryTrackQuest(ulong connectionId, bool tracked) => _questService.TryTrackQuest(connectionId, tracked);

    private void EnterQuestLocked(PlayerState state) => _questService.EnterQuestLocked(state);

    private void OnPlayerDeedLocked(PlayerState state, PlayerDeed deed, uint target, int count = 1) =>
        _questService.OnPlayerDeedLocked(state, deed, target, count);

    private void RefreshQuestLocked(PlayerState state) => _questService.RefreshQuestLocked(state);

    // Construction reports no builder: the finished structure's owner is the player who did it.
    private void OnStructureCompletedLocked(int tileX, int tileY, StructureKind kind)
    {
        _chests.OnStructureCompletedLocked(tileX, tileY, kind);
        if (_buildingPlayer is { } builder)
        {
            this.OnAchievementDeedLocked(builder, AchievementDeed.StructureBuilt, (uint)kind);
        }

        foreach (KeyValuePair<ulong, PlayerState> player in _players)
        {
            if (_construction.IsOwnedBy(tileX, tileY, StructureOwners.OwnerIdOf(player.Value.SourceCharacter.Id)))
            {
                this.OnPlayerDeedLocked(player.Value, PlayerDeed.Build, (uint)kind);
                return;
            }
        }
    }

    // Chat.

    /// <summary>Radius (world units) around a spawned boss whose players get a <see cref="SystemNoticeKind.BossSpawned"/> line.</summary>
    public const float BossNoticeRadius = WorldChatService.BossNoticeRadius;

    /// <summary>Gets the gold it costs to found a guild (<c>economy.json → guild.createGold</c>, ADR-060).</summary>
    public long GuildCreateGold => _economy?.Config.Guild.CreateGold ?? new Carbon.Economy.Config.GuildConfig().CreateGold;

    /// <summary>Gets the guild tunables (<c>economy.json → guild</c>).</summary>
    public Carbon.Economy.Config.GuildConfig GuildConfig => _economy?.Config.Guild ?? new Carbon.Economy.Config.GuildConfig();

    /// <inheritdoc/>
    public ValueTask<bool> CollectNearbyPlayersAsync(ulong connectionId, float radius, List<ulong> output) =>
        _chat.CollectNearbyPlayersAsync(connectionId, radius, output);

    /// <inheritdoc/>
    public ValueTask<bool> TryChargeDiamondsAsync(ulong connectionId, long diamonds) => _chat.TryChargeDiamondsAsync(connectionId, diamonds);

    /// <inheritdoc/>
    public ValueTask<bool> TryChargeGoldAsync(ulong connectionId, long gold) => _chat.TryChargeGoldAsync(connectionId, gold);

    private void DrainFeeChargesLocked() => _chat.DrainFeeChargesLocked();

    private void DrainNearbyLookupsLocked() => _chat.DrainNearbyLookupsLocked();

    private void FailNearbyLookups() => _chat.FailNearbyLookups();

    private void QueueLevelUpNoticeLocked(PlayerState state) => _chat.QueueLevelUpNoticeLocked(state);

    private void QueueBossSpawnNoticeLocked(Vector2 position, string monsterId) => _chat.QueueBossSpawnNoticeLocked(position, monsterId);

    private void QueueSystemNoticeLocked(ulong connectionId, SystemNoticeKind kind, string[] args) =>
        _chat.QueueSystemNoticeLocked(connectionId, kind, args);

    // Parties.

    internal IPartyRoster? Parties
    {
        get => _partyShare.Roster;
        set => _partyShare.Roster = value;
    }

    /// <inheritdoc cref="PartyRewards.TryReadPartyVitals"/>
    internal bool TryReadPartyVitals(ulong connectionId, out PartyVitalsSnapshot vitals) => _partyRewards.TryReadPartyVitals(connectionId, out vitals);

    private PartyShare CollectPartyShareLocked(PlayerState actor, Vector2 centre) => _partyRewards.CollectPartyShareLocked(actor, centre);

    private void GrantPartyRewardLocked(PartyShare share, ulong basePoints, ushort monsterLevel) =>
        _partyRewards.GrantPartyRewardLocked(share, basePoints, monsterLevel);

    private long ShareGoldLocked(PlayerState picker, Vector2 position, long amount) => _partyRewards.ShareGoldLocked(picker, position, amount);

    bool IHeldItemWear.TryWearHeldItem(PlayerState state, in ItemSlot held, float loss, out ItemSlot updated) =>
        this.DegradeActiveSlotDurabilityLocked(state, in held, loss, out updated);

    // Boats.

    private float HullSpeedLocked(PlayerState state) => _boats.HullSpeedLocked(state);

    private bool IsAboardLocked(PlayerState state) => _boats.IsAboardLocked(state);

    private void StepBoatWearLocked(PlayerState state, float dt) => _boats.StepBoatWearLocked(state, dt);

    private void WearBoatLocked(PlayerState state, float loss) => _boats.WearBoatLocked(state, loss);

    // Mounts.

    private float MountSpeedLocked(PlayerState state) => _mounts.MountSpeedLocked(state);

    private bool IsRidingLocked(PlayerState state) => _mounts.IsRidingLocked(state);

    private void StepMountWearLocked(PlayerState state, float dt) => _mounts.StepMountWearLocked(state, dt);

    private void UnsaddleForDuelLocked(PlayerState state) => _mounts.UnsaddleForDuelLocked(state);

    private void UnsaddleOnHitLocked(PlayerState victim) => _mounts.UnsaddleOnHitLocked(victim);

    void ICombatHits.QueueHit(
        Vector2 worldPos,
        ulong attackerNetworkId,
        ulong defenderNetworkId,
        float damage,
        float remainingHealth,
        bool isCritical,
        bool isKilled,
        ushort statusEffectId,
        byte statusEffectLevel) =>
        this.QueueCombatHitLocked(
            worldPos, attackerNetworkId, defenderNetworkId, damage, remainingHealth, isCritical, isKilled, statusEffectId, statusEffectLevel);

    void IBoutDefeats.Defeat(PlayerState state, bool byEnemy) => this.DefeatFighterLocked(state, byEnemy);

    void ICasts.CancelCast(PlayerState state) => this.EndFishingLocked(state, FishingPhase.Cancelled);

    // Survival.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSetRestingAsync(ulong connectionId, bool rest) =>
        _commands.SubmitAsync(WorldCommandKind.SetResting, connectionId, rest ? (ushort)1 : (ushort)0);

    /// <inheritdoc cref="SurvivalService.TrySetResting"/>
    public OpStatus TrySetResting(ulong connectionId, bool rest) => _survival.TrySetResting(connectionId, rest);

    private bool IsPlayerMovingLocked(PlayerState state) => _survival.IsPlayerMovingLocked(state);

    private void PrepareNeedsForTickLocked(PlayerState state, bool isSprinting) => _survival.PrepareNeedsForTickLocked(state, isSprinting);

    private bool TryBeginEatingActiveSlotLocked(PlayerState state, in ItemSlot activeSlot) =>
        _survival.TryBeginEatingActiveSlotLocked(state, in activeSlot);

    private void AdvanceFoodSpoilageLocked(float elapsedSeconds) => _survival.AdvanceFoodSpoilageLocked(elapsedSeconds);

    private void ProcessSurvivalEventsLocked() => _survival.ProcessSurvivalEventsLocked();

    private void InterruptMealOnDamageLocked(PlayerState victim) => _survival.InterruptMealOnDamageLocked(victim);

    private void WakeLocked(PlayerState state) => _survival.WakeLocked(state);

    private void ResetNeedsAfterDeathLocked(PlayerState state) => _survival.ResetNeedsAfterDeathLocked(state);

    void ISurvivalStates.Wake(PlayerState state) => this.WakeLocked(state);

    void ISurvivalStates.ResetAfterDeath(PlayerState state) => this.ResetNeedsAfterDeathLocked(state);

    void IWarFallen.Down(PlayerState state, bool byEnemy) => this.War?.DownLocked(state, byEnemy);

    void IArenaFallen.DieInTower(PlayerState victim) => this.DieInTowerLocked(victim);

    void IArenaFallen.DieInRift(PlayerState victim) => this.DieInRiftLocked(victim);

    // Death and respawn.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRespawnAsync(ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary) =>
        _commands.SubmitAsync(WorldCommandKind.Respawn, connectionId, (ushort)mode);

    /// <inheritdoc cref="PlayerDeathService.TryRespawn"/>
    public OpStatus TryRespawn(ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary) => _death.TryRespawn(connectionId, mode);

    /// <inheritdoc cref="PlayerDeathService.IsPlayerDead"/>
    public bool IsPlayerDead(ulong connectionId) => _death.IsPlayerDead(connectionId);

    private void KillPlayerLocked(PlayerState victim, ulong killerNetworkId, Vector2 deathPos, DeathCause cause) =>
        _death.KillPlayerLocked(victim, killerNetworkId, deathPos, cause);

    private void RespawnLocked(PlayerState state, bool teleportToSanctuary) => _death.RespawnLocked(state, teleportToSanctuary);

    void IBoutPulses.Settle(PlayerState state, BoutFighter fighter, in StatusPulseEvent pulse) =>
        this.SettleBoutPulseLocked(state, fighter, in pulse);

    void IMonsterPulses.Hurt(PlayerState caster, ulong monsterNetworkId, float damage, bool killed)
    {
        // The event boss counts its damage apart (ADR-102).
        if (!_worldBoss.TryRecordPulseLocked(caster, monsterNetworkId, damage))
        {
            this.OnMonsterDamagedLocked(caster, monsterNetworkId, damage, killed);
        }
    }

    void IMonsterPulses.Killed(PlayerState caster, ulong monsterNetworkId, Vector2 position) =>
        this.OnMonsterKilledLocked(caster, monsterNetworkId, position);

    // Status effects.

    private void ProcessStatusPulsesLocked() => _statusPulses.ProcessStatusPulsesLocked();

    private void QueueStatusEffectSyncLocked(PlayerState state) => _statusPulses.QueueStatusEffectSyncLocked(state);

    void IMealInterrupts.InterruptOnDamage(PlayerState victim) => this.InterruptMealOnDamageLocked(victim);

    void IRiders.UnsaddleForDuel(PlayerState state) => this.UnsaddleForDuelLocked(state);

    // Duels and bouts.

    /// <inheritdoc/>
    public IWorldDuelService Duels => _duels;

    internal DuelService DuelRules => _duels;

    /// <inheritdoc/>
    public bool IsDueling(ulong connectionId) => _players.TryGetByConnection(connectionId, out PlayerState? state) && state.Bout is not null;

    private bool StrikeOpponentLocked(
        PlayerState attacker,
        PlayerState defender,
        Vector2 attackerPos,
        Vector2 aimDir,
        float damage,
        bool isCritical,
        float knockbackSpeed,
        bool weaponStrike,
        DamageKind kind) =>
        _bouts.StrikeOpponentLocked(attacker, defender, attackerPos, aimDir, damage, isCritical, knockbackSpeed, weaponStrike, kind);

    private void SettleBoutPulseLocked(PlayerState state, BoutFighter fighter, in StatusPulseEvent pulse) =>
        _bouts.SettleBoutPulseLocked(state, fighter, in pulse);

    private void DefeatFighterLocked(PlayerState state, bool byEnemy) => _bouts.DefeatFighterLocked(state, byEnemy);

    private void OnDuelStartedLocked(PlayerState state) => _bouts.OnDuelStartedLocked(state);

    private void MirrorDuelInvitesInChat() => _bouts.MirrorDuelInvitesInChat();

    // Water (ADR-032 D10–D12): the read side for tests and tools. The rules live in OxygenService.

    /// <summary>Gets the water movement and oxygen rules the world runs on (<c>water.json</c>).</summary>
    public WaterRules WaterRules
    {
        get
        {
            lock (_gate)
            {
                return _chunkWorld.WaterRules;
            }
        }
    }

    /// <summary>Gets a player's oxygen and swim state, for tests and tools.</summary>
    /// <param name="connectionId">The player's connection.</param>
    /// <param name="oxygenSeconds">Oxygen left in seconds.</param>
    /// <param name="swimState">The swim state as of the last tick.</param>
    /// <returns><c>false</c> when no such player is in the world.</returns>
    public bool TryGetOxygen(ulong connectionId, out float oxygenSeconds, out SwimState swimState)
    {
        lock (_gate)
        {
            if (_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                oxygenSeconds = _oxygen.OxygenOf(state);
                swimState = state.SwimState;
                return true;
            }

            oxygenSeconds = 0f;
            swimState = SwimState.Walking;
            return false;
        }
    }

    void IWornGear.RecomputeDerivedStats(PlayerState state) => this.RecomputeDerivedStatsLocked(state);

    void IWornGear.BroadcastEquipment(PlayerState state)
    {
        if (_simulation.Entities.HasTransform(state.Entity))
        {
            this.EnqueueEquipmentBroadcastLocked(state, _simulation.Entities.GetTransform(state.Entity).Position);
        }
    }

    // Creative mode.

    /// <inheritdoc cref="CreativeModeService.ConfigureAccessPolicy"/>
    public void ConfigureAccessPolicy(
        bool singleplayerMode,
        GameMode singleplayerDefaultGameMode,
        ISingleplayerCheatsOverride? cheatsOverride,
        IConnectionRoleTracker? roleTracker) =>
        _creative.ConfigureAccessPolicy(singleplayerMode, singleplayerDefaultGameMode, cheatsOverride, roleTracker);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCreativeSpawnItemAsync(
        ulong connectionId,
        ushort itemId,
        ushort quantity,
        ushort targetSlot,
        CreativeInventoryOp operation) =>
        _commands.SubmitAsync(
            WorldCommandKind.CreativeSpawnItem,
            connectionId,
            arg0: itemId,
            arg1: targetSlot,
            arg2: quantity,
            arg3: (ushort)operation);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCreativeFlightAsync(ulong connectionId, bool isFlying) =>
        _commands.SubmitAsync(
            WorldCommandKind.CreativeFlight,
            connectionId,
            arg0: isFlying ? (ushort)1 : (ushort)0,
            arg1: 0,
            arg2: 0,
            arg3: 0);

    /// <inheritdoc/>
    public OpStatus EnforceSingleplayerGameModePolicy(bool allowCheats, GameMode defaultMode, GameMode? requestedMode = null) =>
        _creative.EnforceSingleplayerGameModePolicy(allowCheats, defaultMode, requestedMode);

    /// <inheritdoc cref="CreativeModeService.TryCreativeSpawnItem"/>
    public OpStatus TryCreativeSpawnItem(
        ulong connectionId,
        ushort itemId,
        ushort quantity,
        ushort targetSlot,
        CreativeInventoryOp operation) =>
        _creative.TryCreativeSpawnItem(connectionId, itemId, quantity, targetSlot, operation);

    /// <inheritdoc cref="CreativeModeService.TrySetCreativeFlight"/>
    public OpStatus TrySetCreativeFlight(ulong connectionId, bool isFlying) => _creative.TrySetCreativeFlight(connectionId, isFlying);

    internal void SetPlayerCreativeModeLocked(PlayerState state, bool creative) => _creative.SetPlayerCreativeModeLocked(state, creative);

    private void EnforceEntryGameModeLocked(ulong connectionId, PlayerState state) => _creative.EnforceEntryGameModeLocked(connectionId, state);

    void IBoutExits.LeaveBout(PlayerState state)
    {
        _duels.CancelLocked(state);

        // ADR-097: an admin act on a fighter sends them home first.
        if (state.Bout is War.WarFighter fighter)
        {
            this.War!.LeaveLocked(fighter);
        }
    }

    void IWorldPopulation.PopulateAround(Vector2 worldPos) => this.PopulateWorldContentAroundLocked(worldPos);

    // Admin commands.

    /// <summary>Gets the world outbound sink so <see cref="WorldDirectory"/> can dispatch admin transfer packets outside locks.</summary>
    internal IWorldOutboundSink OutboundSink => _outboundSink;

    /// <inheritdoc/>
    public IReadOnlyList<string> WorldIds => _worldIds ??= [this.WorldId];

    /// <inheritdoc/>
    public ulong GetWorldSeed(ulong connectionId = 0UL) => this.WorldSeed;

    /// <inheritdoc/>
    public WorldEnvironmentSnapshot GetEnvironmentSnapshot(string? worldId = null) => _admin.GetEnvironmentSnapshot();

    /// <inheritdoc/>
    public bool TryGetPlayerContext(ulong connectionId, out string worldId, out int playerLevel) =>
        _admin.TryGetPlayerContext(connectionId, out worldId, out playerLevel);

    /// <inheritdoc/>
    public ValueTask<WorldAdminOutcome> SubmitAdminActionAsync(
        WorldAdminRequest request,
        string? worldId = null,
        CancellationToken ct = default) =>
        _admin.SubmitAdminActionAsync(request, worldId, ct);

    private void FailPendingAdminActions() => _admin.FailPending();
}
