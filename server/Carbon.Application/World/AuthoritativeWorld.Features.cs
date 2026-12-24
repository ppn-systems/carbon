// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Persistence;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.Parties;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;
using Carbon.Combat.Attacks;
using Carbon.Simulation.World;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Actions;
using Carbon.Maps.Building.Placement;
using Carbon.Contracts.Maps.S2C;
using Carbon.Items.Definitions;
using Carbon.Maps.Networking;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Social;
using Carbon.Economy.Rift;
using Carbon.Maps.Generators;
using Carbon.Progression.Achievements;
using System;
using Carbon.Maps.Building;
using Carbon.Economy.Config;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Auction;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Tower;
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
using Carbon.Application.World.Weather;
using Carbon.Maps.Weather;
using Carbon.Simulation.ECS;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Maps;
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
    IPlayerFates, ISystemNotices,
    IRiders, ISaplingPlanting, IReservedGround,
    IAuctionWorld, IMailWorld, IGuildVaultWorld,
    IMonsterBlowReactions, IDuelStrikes, ISpawnedMonsterRules,
    IKillClaims, IKillSharing, IKillSpoils, IOwedTransfers
{
    private readonly FastTravelService _fastTravel;
    private readonly LuckyWheelService _luckyWheel;
    private readonly WeatherService _weather;
    private readonly FishingService _fishing;
    private readonly TreasureService _treasure;
    private readonly ArenaGrounds _arenas;
    private readonly TowerService _tower;
    private readonly RiftService _rift;
    private readonly Persistence.WorldSaveService _saves;
    private readonly Combat.MonsterRewardService _rewards;
    private readonly Construction.MonsterSiegeService _siege;
    private readonly Monsters.MonsterSpawnService _monsterSpawns;
    private readonly Combat.PlayerDamageService _damage;
    private readonly Combat.SkillStatusService _skillStatuses;
    private readonly Combat.ProjectileImpactService _projectileImpacts;
    private readonly Progression.PowerAwardService _power;
    private readonly Actors.NpcReach _npcReach;
    private readonly Construction.TileOccupancy _occupancy;
    private readonly Combat.AbilityCooldowns _cooldowns;
    private readonly Construction.TileReach _reach;
    private readonly Construction.BuildingService _building;
    private readonly Props.PropHarvestCommandService _harvest;
    private readonly Replication.ChunkDeltaServer _chunkDeltas;
    private readonly Inventory.ForgeEnhancementService _enhancement;
    private readonly Inventory.InventoryCommandService _bag;
    private readonly Commerce.PlayerWalletService _wallets;
    private readonly Sockets.SocketService _sockets;
    private readonly Enchanting.EnchantingService _enchanting;

    /// <summary>The queue of hunt writes. The world flushes it with its other saves.</summary>
    private readonly TreasureHuntLedger _treasureLedger;

    /// <summary>The weather rules of this world, or null when its weather never changes. Farming reads them too.</summary>
    private readonly WeatherRules? _weatherRules;

    // What the features ask of the world.

    ulong IWorldClock.CurrentTick => _currentTick;

    bool IWorldClock.IsDrainingCommands => _isTickDraining;

    void ICharacterChanges.MarkDirty(PlayerState state, bool inventoryChanged) => this.MarkCharacterDirtyLocked(state, inventoryChanged);

    void ISlotSender.SendSlots(ulong connectionId, ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots) => _updates.SendSlots(connectionId, slots);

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

    void IPlayerDeeds.RecordDeed(PlayerState state, AchievementDeed deed, uint subject, uint amount) =>
        this.OnAchievementDeedLocked(state, deed, subject, amount);

    void IPlayerDeeds.RecordQuestDeed(PlayerState state, PlayerDeed deed, uint target, int count) => this.OnPlayerDeedLocked(state, deed, target, count);

    void IToolWear.WearHeldItem(PlayerState state, in ItemSlot held, float loss) => _ = this.DegradeActiveSlotDurabilityLocked(state, in held, loss, out _);

    void IPlayerDeeds.ReachCounter(Guid characterId, AchievementCounter counter, uint value) => this.Achievements?.Reach(characterId, counter, value);

    void IMonsterBinding.BindSpawnedMonsters() => _monsterSpawns.BindSpawned();

    bool ISpawnedMonsterRules.IsBattleMonster(Entity monster) => this.IsBattleMonsterLocked(monster);

    bool ISpawnedMonsterRules.IsTreasureGuard(Entity monster) => this.IsTreasureGuardLocked(monster);

    void ISpawnedMonsterRules.AnnounceBossSpawn(Vector2 position, string monsterId) => this.QueueBossSpawnNoticeLocked(position, monsterId);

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

    void IPlayerFates.DropAggro(Entity victim, Vector2 deathPos) => _damage.DropAggro(victim, deathPos);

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

    // Replication: forwards for the partials that still call the world.

    private void CollectNearbyConnectionsLocked(int tileX, int tileY, List<ulong> output) => _area.CollectTileViewers(tileX, tileY, output);

    private void CollectNearbyConnectionsAroundWorldLocked(Vector2 target, List<ulong> output) => _area.CollectViewers(target, output);

    private (int Offset, int Count) AppendTileRecipientsLocked(int tileX, int tileY) => _area.AppendTileRecipients(tileX, tileY);

    private void SnapshotNearbyRecipientsLocked(PlayerState state, ref PostLockBuffer<ulong> buffer) => _area.SnapshotNearby(state, ref buffer);

    private void SnapshotAllConnectionsLocked(ref PostLockBuffer<ulong> buffer) => _area.SnapshotEveryone(ref buffer);

    private bool ApplyMonsterHitLocked(Entity attacker, Entity victim, float damage) => _damage.ApplyMonsterHit(attacker, victim, damage);

    /// <summary>Hurts a player by the world's damage rules. Call under the world lock.</summary>
    /// <returns>The damage dealt after mitigation; 0 when the hit was avoided or the target cannot be damaged.</returns>
    internal float ApplyDamageToPlayerLocked(
        PlayerState? victim,
        ulong attackerNetId,
        Entity targetEntity,
        ulong targetNetId,
        Vector2 defPos,
        float rawDamage,
        DamageKind kind = DamageKind.Physical,
        string? attackProcEffectKey = null,
        float attackProcChance = 1f,
        byte attackProcLevel = 1) =>
        _damage.Apply(victim, attackerNetId, targetEntity, targetNetId, defPos, rawDamage, kind, attackProcEffectKey, attackProcChance, attackProcLevel);

    private void OnMonsterDamagedLocked(PlayerState attacker, ulong monsterNetworkId, float effectiveDamage, bool isKilled) =>
        _rewards.OnDamaged(attacker, monsterNetworkId, effectiveDamage, isKilled);

    private void OnMonsterKilledLocked(PlayerState attacker, ulong monsterNetworkId, Vector2 position) =>
        _rewards.OnKilled(attacker, monsterNetworkId, position);

    void IKillClaims.NoteBlow(PlayerState attacker, ulong monsterNetworkId) => this.NotePetOwnerTargetLocked(attacker, monsterNetworkId);

    bool IKillClaims.TryTakeBlow(PlayerState attacker, ulong monsterNetworkId, float damage) =>
        this.TryRecordWorldBossBlowLocked(attacker, monsterNetworkId, damage);

    bool IKillClaims.IsUnpaid(ulong monsterNetworkId) => this.IsTreasureGuardLocked(monsterNetworkId);

    bool IKillClaims.TryTakeKill(ulong monsterNetworkId) => this.TryTakeKilledGuardLocked(monsterNetworkId);

    bool IKillClaims.TryTakeBossKill(ulong monsterNetworkId) => this.TryTakeKilledWorldBossLocked(monsterNetworkId);

    void IKillClaims.ArenaKill(Vector2 position) => this.OnRiftMonsterKilledLocked(position);

    NpcActorProfile IKillSharing.NoteTameDamage(PlayerState attacker, ulong monsterNetworkId, NpcActorProfile meta, float damage) =>
        this.NoteTameDamageLocked(attacker, monsterNetworkId, meta, damage);

    PartyShare IKillSharing.Collect(PlayerState actor, Vector2 centre) => this.CollectPartyShareLocked(actor, centre);

    void IKillSharing.Grant(PartyShare share, ulong basePoints, ushort monsterLevel) => this.GrantPartyRewardLocked(share, basePoints, monsterLevel);

    void IKillSpoils.DropOnGround(Vector2 position, in ItemSlot item) => this.SpawnGroundLootLocked(position, in item);

    void IKillSpoils.TryDropTreasureMap(PlayerState attacker, int attackerStage, in NpcActorProfile meta, ulong monsterNetworkId, Vector2 position) =>
        this.TryDropTreasureMapLocked(attacker, attackerStage, in meta, monsterNetworkId, position);

    void IKillSpoils.TryDropSeasonToken(PlayerState attacker, int attackerStage, in NpcActorProfile meta, ulong monsterNetworkId, Vector2 position) =>
        this.TryDropSeasonTokenLocked(attacker, attackerStage, in meta, monsterNetworkId, position);

    void IKillSpoils.GrowPet(PlayerState owner, int monsterLevel) => this.GrowPetLocked(owner, monsterLevel);

    private bool ApplyMonsterHitsFromScratchLocked(
        PlayerState attacker,
        Vector2 attackerPos,
        Vector2 aimDir,
        int hitCount,
        float damage,
        bool isCritical,
        float knockbackSpeed,
        bool weaponStrike = false) =>
        _combat.ApplyMonsterHits(attacker, attackerPos, aimDir, _combatHitScratch.AsSpan(0, hitCount), damage, isCritical, knockbackSpeed, weaponStrike);

    private void QueueCombatHitLocked(
        Vector2 worldPos,
        ulong attackerNetId,
        ulong defenderNetId,
        float damage,
        float remainingHealth,
        bool isCritical,
        bool isKilled,
        ushort statusEffectId = 0,
        byte statusEffectLevel = 0) =>
        _combat.QueueCombatHit(worldPos, attackerNetId, defenderNetId, damage, remainingHealth, isCritical, isKilled, statusEffectId, statusEffectLevel);

    private bool DegradeActiveSlotDurabilityLocked(PlayerState state, in ItemSlot activeSlot, float loss, out ItemSlot updatedSlot) =>
        _actions.WearActiveTool(state, in activeSlot, loss, out updatedSlot);

    private void ClearAggroAgainstTargetLocked(Entity victim, Vector2 deathPos) => _damage.DropAggro(victim, deathPos);

    bool IMonsterBlowReactions.Spares(PlayerState victim) => this.IsLeavingTowerLocked(victim);

    void IMonsterBlowReactions.Lands(PlayerState victim)
    {
        if (this.IsAboardLocked(victim))
        {
            this.WearBoatLocked(victim, _chunkWorld.WaterRules.BoatWearPerHit);
        }

        this.UnsaddleOnHitLocked(victim);
        this.InterruptMealOnDamageLocked(victim);
    }

    void IMonsterBlowReactions.NoteAttacker(PlayerState victim, Entity attacker) => this.NotePetOwnerAttackerLocked(victim, attacker);

    void IMonsterBlowReactions.Struck(Entity attacker, float dealt) => this.OnRiftMonsterHit(attacker, dealt);

    bool IDuelStrikes.Strike(
        PlayerState attacker,
        PlayerState defender,
        Vector2 attackerPos,
        Vector2 aimDir,
        float damage,
        bool isCritical,
        float knockbackSpeed,
        bool weaponStrike,
        DamageKind kind) =>
        this.StrikeOpponentLocked(attacker, defender, attackerPos, aimDir, damage, isCritical, knockbackSpeed, weaponStrike, kind);

    private void GrantPowerAndPotentialLocked(PlayerState state, ulong amount) => _power.AwardPower(state, amount);

    private void StageMutationSlotsLocked(ulong connectionId) => _updates.StageSlots(connectionId, _mutationSlotScratch);

    private void EnqueueStatsSyncLocked(PlayerState state, bool leveledUp) => _updates.StageStats(state, leveledUp);

    private void EnqueueEquipmentBroadcastLocked(PlayerState state, Vector2 worldPos) => _updates.StageEquipment(state, worldPos);

    private void SnapshotCooldownsLocked(PlayerState state, ref PostLockBuffer<CooldownEntry> buffer) => _updates.SnapshotCooldowns(state, ref buffer);

    private void QueueStatsSyncLocked(
        PlayerState state,
        ref PlayerStatsSnapshot immediateSync,
        ref PostLockBuffer<CooldownEntry> cooldowns,
        ref bool dispatchImmediate) =>
        _updates.PrepareStats(state, ref immediateSync, ref cooldowns, ref dispatchImmediate);

    private void DispatchImmediateStatsSync(
        ulong connectionId,
        bool dispatchImmediate,
        in PlayerStatsSnapshot immediateSync,
        ReadOnlySpan<CooldownEntry> cooldowns) =>
        _updates.DispatchStats(connectionId, dispatchImmediate, in immediateSync, cooldowns);

    // Enchanting (ADR-052).

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitEnchantItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex) =>
        _commands.SubmitAsync(WorldCommandKind.EnchantItem, connectionId, slotIndex, expectedItemId, (byte)action | (lineIndex << 8), scrollItemId);

    /// <inheritdoc cref="Enchanting.EnchantingService.TryEnchantItem"/>
    public WorldMutationOutcome TryEnchantItem(ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex) =>
        _enchanting.TryEnchantItem(connectionId, slotIndex, expectedItemId, action, scrollItemId, lineIndex);

    // Sockets (ADR-093).

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSocketItemAsync(ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) =>
        _commands.SubmitAsync(WorldCommandKind.SocketItem, connectionId, slotIndex, gemSlotIndex, (byte)action | (socketIndex << 8));

    /// <inheritdoc cref="Sockets.SocketService.TrySocketItem"/>
    public WorldMutationOutcome TrySocketItem(ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) =>
        _sockets.TrySocketItem(connectionId, action, slotIndex, socketIndex, gemSlotIndex);

    // Economy.

    /// <inheritdoc cref="Commerce.PlayerWalletService.TryGetWalletBalances"/>
    public bool TryGetWalletBalances(ulong connectionId, out long gold, out long diamonds) =>
        _wallets.TryGetWalletBalances(connectionId, out gold, out diamonds);

    /// <summary>
    /// Maps a <see cref="Carbon.Progression.Actors.WorldActorCatalog"/> monster archetype to its <c>loot.json</c> table id.
    /// </summary>
    /// <param name="archetypeId">Monster archetype id.</param>
    /// <returns>The loot table id, or <see langword="null"/> for actors without one.</returns>
    public static string? ResolveLootTableId(ushort archetypeId) => Commerce.EconomyService.ResolveLootTableId(archetypeId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRepairItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue) =>
        _commands.SubmitAsync(WorldCommandKind.RepairItem, connectionId, slotIndex, expectedItemId, steps, (ushort)venue);

    /// <inheritdoc cref="Commerce.PlayerWalletService.TryRepairItem"/>
    public WorldMutationOutcome TryRepairItem(ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue) =>
        _wallets.TryRepairItem(connectionId, slotIndex, expectedItemId, steps, venue);

    // Inventory and loot.

    /// <inheritdoc cref="Inventory.InventoryCommandService.TryGetInventorySnapshot"/>
    public bool TryGetInventorySnapshot(ulong connectionId, List<(ushort SlotIndex, ItemSlot Slot)> output) =>
        _bag.TryGetInventorySnapshot(connectionId, output);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSelectHotbarSlotAsync(ulong connectionId, byte slotIndex) =>
        _commands.SubmitAsync(WorldCommandKind.SelectHotbarSlot, connectionId, slotIndex);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCraftRecipeAsync(ulong connectionId, ushort recipeId, ushort quantity) =>
        _commands.SubmitAsync(WorldCommandKind.CraftRecipe, connectionId, recipeId, quantity);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitMoveInventorySlotAsync(ulong connectionId, ushort fromSlot, ushort toSlot, ushort expectedItemId) =>
        _commands.SubmitAsync(WorldCommandKind.MoveInventorySlot, connectionId, fromSlot, toSlot, arg3: expectedItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSplitInventorySlotAsync(ulong connectionId, ushort fromSlot, ushort toSlot, ushort quantity, ushort expectedItemId) =>
        _commands.SubmitAsync(WorldCommandKind.SplitInventorySlot, connectionId, fromSlot, toSlot, quantity, expectedItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSortInventoryAsync(ulong connectionId) =>
        _commands.SubmitAsync(WorldCommandKind.SortInventory, connectionId, arg0: 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitDestroyInventoryItemAsync(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId) =>
        _commands.SubmitAsync(WorldCommandKind.DestroyInventoryItem, connectionId, slotIndex, arg2: quantity, arg3: expectedItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitUpgradeInventoryItemAsync(ulong connectionId, ushort slotIndex, ushort protectionItemId = 0) =>
        _commands.SubmitAsync(WorldCommandKind.UpgradeInventoryItem, connectionId, slotIndex, protectionItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitDropInventoryItemAsync(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId) =>
        _commands.SubmitAsync(WorldCommandKind.DropInventoryItem, connectionId, slotIndex, arg2: quantity, arg3: expectedItemId);

    /// <inheritdoc cref="Inventory.InventoryCommandService.TrySelectHotbarSlot"/>
    public OpStatus TrySelectHotbarSlot(ulong connectionId, byte slotIndex) => _bag.TrySelectHotbarSlot(connectionId, slotIndex);

    /// <inheritdoc cref="Inventory.InventoryCommandService.TryCraftRecipe"/>
    public OpStatus TryCraftRecipe(ulong connectionId, ushort recipeId, ushort quantity) => _bag.TryCraftRecipe(connectionId, recipeId, quantity);

    /// <inheritdoc cref="Inventory.InventoryCommandService.TryMoveInventorySlot"/>
    public OpStatus TryMoveInventorySlot(ulong connectionId, ushort fromSlot, ushort toSlot, ushort expectedItemId = 0) =>
        _bag.TryMoveInventorySlot(connectionId, fromSlot, toSlot, expectedItemId);

    /// <inheritdoc cref="Inventory.InventoryCommandService.TrySplitInventorySlot"/>
    public OpStatus TrySplitInventorySlot(ulong connectionId, ushort fromSlot, ushort toSlot, ushort quantity, ushort expectedItemId = 0) =>
        _bag.TrySplitInventorySlot(connectionId, fromSlot, toSlot, quantity, expectedItemId);

    /// <inheritdoc cref="Inventory.InventoryCommandService.TrySortInventory"/>
    public OpStatus TrySortInventory(ulong connectionId) => _bag.TrySortInventory(connectionId);

    /// <inheritdoc cref="Inventory.InventoryCommandService.TryDestroyInventoryItem"/>
    public OpStatus TryDestroyInventoryItem(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId = 0) =>
        _bag.TryDestroyInventoryItem(connectionId, slotIndex, quantity, expectedItemId);

    /// <inheritdoc cref="Inventory.InventoryCommandService.TryDropInventoryItem"/>
    public OpStatus TryDropInventoryItem(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId = 0) =>
        _bag.TryDropInventoryItem(connectionId, slotIndex, quantity, expectedItemId);

    /// <inheritdoc cref="Inventory.InventoryCommandService.EnqueuePickupLoot"/>
    public OpStatus EnqueuePickupLoot(ulong connectionId, ulong lootNetworkId) => _bag.EnqueuePickupLoot(connectionId, lootNetworkId);

    /// <inheritdoc cref="Inventory.ForgeEnhancementService.TryEnhanceInventoryItem"/>
    public WorldMutationOutcome TryEnhanceInventoryItem(ulong connectionId, ushort slotIndex, ushort protectionItemId, uint deterministicRollSeed = 0U) =>
        _enhancement.TryEnhanceInventoryItem(connectionId, slotIndex, protectionItemId, deterministicRollSeed);

    private void SpawnGroundLootLocked(Vector2 worldPos, in ItemSlot item) => _groundLoot.Spawn(worldPos, in item);

    private void QueueLootVisualRefreshLocked(ulong lootNetId, Vector2 pos) => _replication.QueueVisualRefresh(lootNetId, pos, _area);

    // Building, harvesting and chunk changes.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitHarvestPropAsync(ulong connectionId, int tileX, int tileY) =>
        _commands.SubmitAsync(WorldCommandKind.HarvestProp, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitPlaceStructureAsync(ulong connectionId, int tileX, int tileY, StructureKind structureType, StructureRotation rotation = StructureRotation.North) =>
        _commands.SubmitAsync(WorldCommandKind.PlaceStructure, connectionId, tileX, tileY, structureType, rotation);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitPlaceStructureBatchAsync(ulong connectionId, (int X, int Y)[] tiles, StructureKind structureType, StructureRotation rotation = StructureRotation.North)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        return _commands.SubmitStructureBatchAsync(WorldCommandKind.PlaceStructureBatch, connectionId, structureType, rotation, tiles);
    }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitDemolishStructureAsync(ulong connectionId, int tileX, int tileY) =>
        _commands.SubmitAsync(WorldCommandKind.DemolishStructure, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRepairStructureAsync(ulong connectionId, int tileX, int tileY) =>
        _commands.SubmitAsync(WorldCommandKind.RepairStructure, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitUninstallStructureAsync(ulong connectionId, int tileX, int tileY) =>
        _commands.SubmitAsync(WorldCommandKind.UninstallStructure, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitToggleDoorAsync(ulong connectionId, int tileX, int tileY) =>
        _commands.SubmitAsync(WorldCommandKind.ToggleDoor, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitToggleNoRoofAsync(ulong connectionId, int tileX, int tileY, bool noRoof) =>
        _commands.SubmitTileFlagAsync(WorldCommandKind.ToggleNoRoof, connectionId, tileX, tileY, noRoof);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitBuildPermissionUpdateAsync(ulong connectionId, string targetCharacterName, bool allow)
    {
        ArgumentNullException.ThrowIfNull(targetCharacterName);
        return _commands.SubmitPayloadFlagAsync(WorldCommandKind.UpdateBuildPermission, connectionId, targetCharacterName, allow);
    }

    /// <inheritdoc cref="Props.PropHarvestCommandService.TryHarvestProp"/>
    public WorldMutationOutcome TryHarvestProp(ulong connectionId, int tileX, int tileY) => _harvest.TryHarvestProp(connectionId, tileX, tileY);

    /// <inheritdoc cref="Construction.BuildingService.TryPlaceStructure"/>
    public WorldMutationOutcome TryPlaceStructure(
        ulong connectionId,
        int tileX,
        int tileY,
        StructureKind structureType,
        StructureRotation rotation = StructureRotation.North,
        bool requireBuildTool = false) =>
        _building.TryPlaceStructure(connectionId, tileX, tileY, structureType, rotation, requireBuildTool);

    /// <inheritdoc cref="Construction.BuildingService.TryPlaceStructureBatch"/>
    public WorldMutationOutcome TryPlaceStructureBatch(
        ulong connectionId,
        (int X, int Y)[] tiles,
        StructureKind structureType,
        StructureRotation rotation = StructureRotation.North,
        bool requireBuildTool = false) =>
        _building.TryPlaceStructureBatch(connectionId, tiles, structureType, rotation, requireBuildTool);

    /// <inheritdoc cref="Construction.BuildingService.TryDemolishStructure"/>
    public WorldMutationOutcome TryDemolishStructure(ulong connectionId, int tileX, int tileY) =>
        _building.TryDemolishStructure(connectionId, tileX, tileY);

    /// <inheritdoc cref="Construction.BuildingService.TryRepairStructure"/>
    public WorldMutationOutcome TryRepairStructure(ulong connectionId, int tileX, int tileY) =>
        _building.TryRepairStructure(connectionId, tileX, tileY);

    /// <inheritdoc cref="Construction.BuildingService.TryUninstallStructure"/>
    public WorldMutationOutcome TryUninstallStructure(ulong connectionId, int tileX, int tileY) =>
        _building.TryUninstallStructure(connectionId, tileX, tileY);

    /// <inheritdoc cref="Construction.BuildingService.TryToggleDoor"/>
    public WorldMutationOutcome TryToggleDoor(ulong connectionId, int tileX, int tileY) => _building.TryToggleDoor(connectionId, tileX, tileY);

    /// <inheritdoc cref="Construction.BuildingService.TryToggleNoRoof"/>
    public WorldMutationOutcome TryToggleNoRoof(ulong connectionId, int tileX, int tileY, bool noRoof) =>
        _building.TryToggleNoRoof(connectionId, tileX, tileY, noRoof);

    /// <inheritdoc cref="Construction.BuildingService.TryUpdateBuildPermission"/>
    public OpStatus TryUpdateBuildPermission(ulong connectionId, string targetCharacterName, bool allow) =>
        _building.TryUpdateBuildPermission(connectionId, targetCharacterName, allow);

    /// <inheritdoc cref="Replication.ChunkDeltaServer.TryCreateChunkDeltaPacket"/>
    public bool TryCreateChunkDeltaPacket(ulong connectionId, int chunkX, int chunkY, uint knownRevision, out MapChunkDelta? packet) =>
        _chunkDeltas.TryCreateChunkDeltaPacket(connectionId, chunkX, chunkY, knownRevision, out packet);

    /// <inheritdoc cref="Replication.ChunkDeltaServer.TryPopulateChunkDeltaPacket"/>
    public bool TryPopulateChunkDeltaPacket(ulong connectionId, int chunkX, int chunkY, uint knownRevision, MapChunkDelta target, bool isEndOfStream = true, ChunkDeltaColumns? columns = null) =>
        _chunkDeltas.TryPopulateChunkDeltaPacket(connectionId, chunkX, chunkY, knownRevision, target, isEndOfStream, columns);

    internal bool TryReadChunkDelta(int chunkX, int chunkY, uint knownRevision, out MapChunkDelta? packet) =>
        _chunkDeltas.TryReadChunkDelta(chunkX, chunkY, knownRevision, out packet);

    /// <summary>Gets the structure definitions used by the server.</summary>
    public StructureCatalog StructureCatalog => _construction.Catalog;

    /// <inheritdoc cref="Construction.BuildingService.LoadBuildPermissions"/>
    public void LoadBuildPermissions(IReadOnlyList<(ulong OwnerId, ulong GuestId)> grants) => _building.LoadBuildPermissions(grants);

    internal BuildOutcomeCode DamageStructureFromMonster(int tileX, int tileY, float damage) =>
        _building.DamageStructureFromMonster(tileX, tileY, damage);

    private void ReplicateFurnaceLitLocked(int tileX, int tileY, StructureTile updated) => _building.ReplicateFurnaceLit(tileX, tileY, updated);

    private bool IsWithinInteractRangeLocked(Entity entity, int tileX, int tileY) => _reach.IsWithinRange(entity, tileX, tileY);

    private void ProcessPlaceablePrimaryActionLocked(PlayerState state, Vector2 attackerPos, ItemSlot activeSlot, ItemArchetype archetype) =>
        _building.PlaceFromHand(state, attackerPos, activeSlot, archetype);

    private bool IsCooldownReadyLocked(Entity entity, uint abilityId) => _cooldowns.IsReady(entity, abilityId);

    private void StartCooldownLocked(Entity entity, uint abilityId, uint durationTicks) => _cooldowns.Start(entity, abilityId, durationTicks);

    bool IRiders.IsRiding(PlayerState state) => this.IsRidingLocked(state);

    OpStatus ISaplingPlanting.PlantSapling(PlayerState state, int tileX, int tileY) => this.PlantSaplingLocked(state, tileX, tileY);

    bool IReservedGround.IsReserved(int tileX, int tileY, StructureKind type, StructureRotation rotation) =>
        this.IsWorldBossGroundLocked(tileX, tileY, type, rotation);

    // The auction house (ADR-086): the rules live in AuctionWorldService.

    /// <summary>Gets the auction house terms of the active economy.</summary>
    public AuctionConfig AuctionTerms => _economy?.Config.Auction ?? new AuctionConfig();

    /// <inheritdoc/>
    public ValueTask PrepareAuctionAsync(AuctionTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        ticket.Origin = this;
        return _auction.PrepareAsync(ticket);
    }

    /// <inheritdoc/>
    public ValueTask CompleteAuctionAsync(AuctionTicket ticket, bool committed) => _auction.CompleteAsync(ticket, committed);

    private bool IsPerishableFoodLocked(uint itemId) =>
        _needs.TryGetFoodCode(itemId, out string code) && _needs.Food.TryGetIndex(code, out int index) && _needs.Food.Get(index).IsPerishable;

    // Mail (ADR-110): the rules live in MailWorldService.

    /// <summary>Gets the mail terms of the active economy.</summary>
    public MailConfig MailTerms => _economy?.Config.Mail ?? new MailConfig();

    /// <inheritdoc/>
    public ValueTask PrepareMailAsync(MailTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        ticket.Origin = this;
        return _mail.PrepareAsync(ticket);
    }

    /// <inheritdoc/>
    public ValueTask CompleteMailAsync(MailTicket ticket, bool committed) => _mail.CompleteAsync(ticket, committed);

    private bool IsNearMailboxLocked(Vector2 position) => StationReach.IsNearStructure(
        _chunkWorld.Buildings, position, _chunkWorld.TileSize, StructureKind.Mailbox, StructureKind.Mailbox, StationReach.MailboxTiles);

    // The guild vault (ADR-085): the rules live in GuildVaultWorldService.

    /// <inheritdoc/>
    public ValueTask PrepareVaultAsync(GuildVaultTicket ticket)
    {
        System.ArgumentNullException.ThrowIfNull(ticket);
        ticket.Origin = this;
        return _guildVault.PrepareAsync(ticket);
    }

    /// <inheritdoc/>
    public ValueTask CompleteVaultAsync(GuildVaultTicket ticket, bool committed) => _guildVault.CompleteAsync(ticket, committed);

    // Saving.

    /// <inheritdoc/>
    public Task FlushDirtyPersistenceAsync(CancellationToken ct = default) => _saves.FlushAsync(ct);

    private Task<List<Exception>?> SaveRowsGatedAsync(CancellationToken ct) => _saves.SaveRowsGatedAsync(ct);

    void IOwedTransfers.DiscardStaleLocked()
    {
        // A record left by a save that failed after its character moved on is older than the owed one.
        foreach (Guid id in _owedTransfers.Keys)
        {
            if (this.FindPlayerByCharacterLocked(id) is null)
            {
                _persistence.DiscardPending(id);
            }
        }
    }

    void IOwedTransfers.PlotsInFlight(bool inFlight) => _plotsSaving = inFlight;

    List<CharacterRecord> IOwedTransfers.AddOwedLocked(
        WorldPersistenceFlusher.FlushBatch batch, TreasureHuntLedger.Batch hunts, bool huntsFailed, bool traded) =>
        this.AddOwedLocked(batch, hunts, huntsFailed, traded);

    void IOwedTransfers.SettleOwedLocked(WorldPersistenceFlusher.FlushBatch batch) => this.SettleOwedLocked(batch);

    // Dispatch: what the tick staged goes out, outside the world lock.

    private void DispatchPendingTickOutputs()
    {
        _outbound.Dispatch(_outboundSink);
        _playerTrade.MirrorRequestsInChat(this.Notices);
        this.MirrorDuelInvitesInChat();
        this.DispatchGuildWar();
        this.DispatchWorldBoss();
        _power.DispatchLevelChanges(this.Presence);
        this.DispatchHomeRecalls();
        this.DispatchTowerOutputs();
        _lifecycleEvents.DrainAndDispatch(this.LifecycleObserver);
    }

    // The engine's seams into the world, invoked inside the locked simulation tick.

    /// <summary>
    /// Server <see cref="IAttackEffects"/>: hits use the authoritative player damage path (mitigation, death,
    /// <c>CombatHit</c>), projectiles are replicated server projectiles. Invoked inside the locked simulation tick.
    /// </summary>
    private sealed class ServerAttackEffects(AuthoritativeWorld owner) : IAttackEffects
    {
        public bool ApplyHit(WorldSimulation world, Entity attacker, Entity victim, float damage) =>
            owner.ApplyMonsterHitLocked(attacker, victim, damage);

        public Entity LaunchProjectile(WorldSimulation world, in ProjectileLaunchRequest request) =>
            owner._damage.LaunchMonsterProjectile(in request);
    }

    private sealed class ProjectileHits(AuthoritativeWorld owner) : IProjectileHitHandler
    {
        public void OnMonsterHit(in ProjectileState projectile, Entity monster, Vector2 segmentStart, Vector2 shotDirection) =>
            owner._projectileImpacts.OnMonsterHit(in projectile, monster, segmentStart, shotDirection);

        public bool TryHitOpponent(in ProjectileState projectile, Vector2 segmentStart, Vector2 segmentEnd, out bool duelist) =>
            owner._projectileImpacts.TryHitOpponent(in projectile, segmentStart, segmentEnd, out duelist);

        public bool TryHitPlayer(in ProjectileState projectile, Vector2 segmentStart, Vector2 segmentEnd) =>
            owner._projectileImpacts.TryHitPlayer(in projectile, segmentStart, segmentEnd);
    }

    /// <summary><see cref="IPlayerActionContext"/> for <see cref="PlayerActionService"/>. Invoked inside the locked simulation tick.</summary>
    private sealed class PlayerActionHost(AuthoritativeWorld owner) : IPlayerActionContext
    {
        public void MarkCharacterDirty(PlayerState state, bool inventoryChanged) => owner.MarkCharacterDirtyLocked(state, inventoryChanged);

        public void Wake(PlayerState state) => owner.WakeLocked(state);

        public bool IsAboard(PlayerState state) => owner.IsAboardLocked(state);

        public bool IsRiding(PlayerState state) => owner.IsRidingLocked(state);

        public float FireworkCooldownSeconds => owner._economy?.Festivals?.FireworkCooldownSeconds ?? 3f;

        public bool TryBeginEating(PlayerState state, in ItemSlot activeSlot) => owner.TryBeginEatingActiveSlotLocked(state, in activeSlot);

        public void UsePlaceable(PlayerState state, Vector2 attackerPos, ItemSlot activeSlot, ItemArchetype archetype) =>
            owner.ProcessPlaceablePrimaryActionLocked(state, attackerPos, activeSlot, archetype);

        public void RecomputeDerivedStats(PlayerState state) => owner.RecomputeDerivedStatsLocked(state);

        public void BroadcastEquipment(PlayerState state)
        {
            if (owner._simulation.Entities.HasTransform(state.Entity))
            {
                owner.EnqueueEquipmentBroadcastLocked(state, owner._simulation.Entities.GetTransform(state.Entity).Position);
            }
        }

        public bool TryRequestHomeRecall(PlayerState state) => owner.QueueHomeRecallLocked(state);

        public bool TryStartDefence(PlayerState state) => owner.TryStartDefenceLocked(state);

        public bool TryResetAttributesFromConsumable(PlayerState state)
        {
            if (owner._progressionService.TryResetAttributes(state, out _) != Carbon.Contracts.Common.OpStatus.Ok)
            {
                return false;
            }

            if (owner._simulation.Entities.HasTransform(state.Entity))
            {
                Vector2 pos = owner._simulation.Entities.GetTransform(state.Entity).Position;
                owner.EnqueueEquipmentBroadcastLocked(state, pos);
                owner._combat.QueueSkillCast(pos, Vector2.UnitX, state.Session.PlayerNetworkId, (byte)SkillCatalog.VitalSurgeId);
            }

            return true;
        }

        public bool TryUseTamingTreat(PlayerState state, uint itemId) => owner.TryUseTamingTreatLocked(state, itemId);

        public bool TryUseTreasureMap(PlayerState state, uint itemId) => owner.TryUseTreasureMapLocked(state, itemId);

        public void RecordItemDiscovered(PlayerState state, uint itemId) => owner._codex.RecordItemDiscoveredLocked(state, itemId);

        public bool StrikeOpponent(PlayerState state, PlayerState opponent, Vector2 origin, Vector2 aimDir, float damage, bool isCritical, float knockbackSpeed, bool weaponStrike, DamageKind kind) =>
            owner.StrikeOpponentLocked(state, opponent, origin, aimDir, damage, isCritical, knockbackSpeed, weaponStrike, kind);

        public void ApplySkillSelfStatus(PlayerState state, SkillDefinition skill, in SkillSpec spec) =>
            owner._skillStatuses.ApplySelf(state, skill, in spec);

        public void ApplySkillProcToMonsters(PlayerState state, SkillDefinition skill, in SkillSpec spec, ReadOnlySpan<Entity> targets) =>
            owner._skillStatuses.ApplyToMonsters(state, skill, in spec, targets);
    }
}
