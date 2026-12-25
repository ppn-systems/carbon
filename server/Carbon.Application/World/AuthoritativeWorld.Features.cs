// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using System.Threading;
using System;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World.Admin;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World;
using Carbon.AI.Navigation;
using Carbon.Application.Achievements;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Admin;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Boats;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Bouts;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Creative;
using Carbon.Application.World.Death;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Defence;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Farming;
using Carbon.Application.World.FastTravel;
using Carbon.Application.World.Fishing;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Application.World.LuckyWheel;
using Carbon.Application.World.Mounts;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Props;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Rift;
using Carbon.Application.World.StatusEffects;
using Carbon.Application.World.Tower;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.War;
using Carbon.Application.World.Weather;
using Carbon.Application.World.WorldBoss;
using Carbon.Application.World.WorldChat;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Social;
using Carbon.Economy.Config;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Building;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Navigation;
using Carbon.Maps.Networking;
using Carbon.Maps.Weather;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Shapes;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World;

/// <summary>
/// The features that are classes of their own (ADR-111). The world creates them, calls them at its points of the tick,
/// forwards its ports to them and serves the narrow interfaces they ask for. They hold their own state.
/// </summary>
public sealed partial class AuthoritativeWorld :
    IWaystoneWorldEndpoint,
    INearbyPlayerQuery, IDiamondFeeCollector, IGoldFeeCollector,
    IAuctionWorld, IMailWorld, IGuildVaultWorld,
    ILingerHost
{
    private readonly FastTravelService _fastTravel;
    private readonly TravelRules _travel;

    private readonly LuckyWheelService _luckyWheel;

    private readonly WeatherService _weather;

    private readonly FishingLines _fishingLines;
    private readonly FishingCast _cast;
    private readonly FishingReel _reel;

    private readonly TreasureGuards _treasureGuards;
    private readonly RunningHunts _hunts;
    private readonly HuntFlush _huntFlush;
    private readonly HuntLoads _huntLoads;
    private readonly MapStudy _mapStudy;
    private readonly MapUse _mapUse;
    private readonly TreasureRequests _treasureRequests;
    private readonly HuntStep _huntStep;
    private readonly PrizeDrop _prizeDrop;
    private readonly MapSources _mapSources;

    private readonly ArenaGrounds _arenas;

    private readonly TowerService _tower;

    private readonly RiftService _rift;

    private readonly Persistence.WorldSaveService _saves;

    private readonly Combat.MonsterRewardService _rewards;
    private readonly Combat.MonsterDeathService _deaths;

    private readonly Construction.MonsterSiegeService _siege;

    private readonly Monsters.MonsterSpawnService _monsterSpawns;

    private readonly Combat.PlayerDamageService _damage;
    private readonly Players.PlayerProtection _protection;
    private readonly Players.LingerService _linger;

    private readonly Combat.SkillStatusService _skillStatuses;

    private readonly Combat.ProjectileImpactService _projectileImpacts;

    private readonly Progression.PowerAwardService _power;
    private readonly EquipmentWearService _wear;
    private readonly Persistence.CharacterChanges _changes;

    private readonly Actors.NpcReach _npcReach;

    private readonly Construction.TileOccupancy _occupancy;

    private readonly Combat.AbilityCooldowns _cooldowns;
    private readonly Combat.CooldownLedger _cooldownLedger;

    private readonly Construction.TileReach _reach;

    private readonly Construction.BuildingService _building;

    private readonly Props.PropHarvestCommandService _harvest;

    private readonly Replication.ChunkDeltaServer _chunkDeltas;

    private readonly Inventory.ForgeEnhancementService _enhancement;

    private readonly Inventory.InventoryCommandService _bag;

    private readonly Commerce.PlayerWalletService _wallets;

    private readonly Sockets.SocketService _sockets;

    private readonly Enchanting.EnchantingService _enchanting;

    private readonly PetStep _petStep;
    private readonly PetSpawner _petSpawner;
    private readonly PetStable _petStable;
    private readonly TameClaims _tameClaims;
    private readonly PetAttention _petAttention;
    private readonly PetGrowth _petGrowth;
    private readonly PetTaming _petTaming;
    private readonly PetIdentities _petIdentities;

    private readonly PropRegrowthService _propRegrowth;

    private readonly WarfieldService _warfield;
    private readonly WarReadiness _warReadiness;

    private readonly WorldBossService _worldBoss;
    private readonly Hosting.ArrivalGround? _arrivalGround;
    private readonly Rift.RiftPayouts _riftPayouts;

    private readonly FarmFields? _fields;
    private readonly Persistence.OwedCharacters _owed;

    private readonly BaseDefenceService _baseDefence;

    /// <summary>What breaks and comes back. Construction, farming and replication read it too.</summary>
    private readonly DefenceGrounds _defence;

    private readonly AchievementRecorder _achievementRecorder;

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

    // The classes that do the work, for tests that drive one directly.

    internal Combat.PlayerDamageService Damage => _damage;

    internal Combat.CombatService Combat => _combat;

    internal Combat.MonsterRewardService Rewards => _rewards;

    internal Combat.MonsterDeathService Deaths => _deaths;

    internal WorldBossService WorldBoss => _worldBoss;

    internal LuckyWheelService LuckyWheel => _luckyWheel;

    internal Commerce.PlayerWalletService Wallets => _wallets;

    internal Replication.ChunkDeltaServer ChunkDeltas => _chunkDeltas;

    internal Construction.BuildingService Building => _building;

    internal RunningHunts Hunts => _hunts;

    internal MapSources MapSources => _mapSources;

    /// <summary>Tests: waits for the hunt loads and site searches that are still running.</summary>
    internal async Task WaitForTreasureWorkAsync()
    {
        Task[] work;
        lock (_gate)
        {
            work = [.. _hunts.PendingLoads, .. _mapStudy.PendingSearches];
        }

        await Task.WhenAll(work).ConfigureAwait(false);
    }

    internal GroundLootService GroundLoot => _groundLoot;

    internal DefenceGrounds Defence => _defence;

    internal CreativeModeService Creative => _creative;

    internal WorldBountyCoordinator BountyCoordinator => _worldBounties;

    // Tower and the arenas it shares with the rifts.

    /// <summary>Gets whether this world is the challenge tower.</summary>
    public bool IsTowerWorld => _traits.IsTower;

    internal void SetTowerReturnCallback(Func<ulong, Task> callback) => _arenas.SetReturnCallback(callback);

    internal TowerService Towers => _tower;

    internal TowerBests TowerBests => _towerBests;

    internal bool HasTowerRun(Guid characterId) => _tower.HasTowerRun(characterId);

    private void DispatchTowerOutputs()
    {
        if (_arenas.Dispatch())
        {
            _ = _towerBests.SaveAsync(CancellationToken.None);
            _rift.SaveRiftProgress();
        }
    }

    // Rifts.

    /// <summary>Gets whether this world holds the party rifts.</summary>
    public bool IsRiftWorld => _traits.IsRift;

    internal RiftService Rifts => _rift;

    internal RiftLedger? RiftLedger => _rift.RiftLedger;

    /// <summary>Gets or sets how many rooms of a run empty themselves (<c>CARBON_DEBUG_RIFT_CLEAR</c>, screenshot tool).</summary>
    internal byte DebugRiftClearRooms
    {
        get => _rift.DebugRiftClearRooms;
        set => _rift.DebugRiftClearRooms = value;
    }

    internal void BeginRift(int zone, long partyId, IReadOnlyList<Guid> arrived) => _rift.BeginRift(zone, partyId, arrived);

    internal bool HasRiftMember(Guid characterId) => _rift.HasRiftMember(characterId);

    private void StepRiftLocked()
    {
        _rift.StepRiftLocked();

        // An arena or a battlefield does not keep a wallet, as for the event boss's shares.
        if (!_traits.IsArena && !_traits.IsWar)
        {
            _riftPayouts.PayLocked(_players, _bagLocks, _changes, _chat, _outbound, _clock.CurrentTick);
        }
    }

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

    // Treasure maps.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTreasureActionAsync(ulong connectionId, TreasureAction action) =>
        _commands.SubmitAsync(WorldCommandKind.TreasureDig, connectionId, arg0: (ushort)action);

    /// <inheritdoc cref="TreasureRequests.TryTreasureAction"/>
    public OpStatus TryTreasureAction(ulong connectionId, TreasureAction action) => _treasureRequests.TryTreasureAction(connectionId, action);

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

    /// <summary>The crypt chest seeder, so a test can fill a chest without building a cavern.</summary>
    internal Caverns.CavernCryptCoordinator Crypts => _crypts;

    // Fishing.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFishingCastAsync(ulong connectionId, int tileX, int tileY) =>
        _commands.SubmitAsync(WorldCommandKind.FishingCast, connectionId, tileX: tileX, tileY: tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFishingReelAsync(ulong connectionId) =>
        _commands.SubmitAsync(WorldCommandKind.FishingReel, connectionId, tileX: 0, tileY: 0);

    /// <inheritdoc cref="FishingCast.TryFishingCast"/>
    public OpStatus TryFishingCast(ulong connectionId, int tileX, int tileY) => _cast.TryFishingCast(connectionId, tileX, tileY);

    /// <inheritdoc cref="FishingReel.TryFishingReel"/>
    public OpStatus TryFishingReel(ulong connectionId) => _reel.TryFishingReel(connectionId);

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

    internal float DetectionScaleAt(Vector2 position) => _weather.DetectionScaleAt(position);

    // Lucky wheel.

    /// <inheritdoc/>
    public ValueTask<LuckyWheelSpinReceipt> SubmitLuckyWheelSpinAsync(ulong connectionId, ulong npcNetworkId, byte spinCount) =>
        _luckyWheel.SubmitLuckyWheelSpinAsync(connectionId, npcNetworkId, spinCount);

    // Fast travel.

    /// <inheritdoc/>
    string IWaystoneWorldEndpoint.Id => this.WorldId;

    /// <summary>Gets the world spawn tile coordinate.</summary>
    public (int TileX, int TileY) SpawnTile => (
        (int)MathF.Floor(_chunkWorld.SpawnWorldPosition.X / this.TileSize),
        (int)MathF.Floor(_chunkWorld.SpawnWorldPosition.Y / this.TileSize));

    internal void SetHomeRecallCallback(Func<ulong, Task<WorldTransferOutcome>> callback) => _fastTravel.SetHomeRecallCallback(callback);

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
        out ulong ownerId) =>
        _fastTravel.TryValidateStructureAccess(connectionId, tileX, tileY, expectedKind, out ownerId);

    /// <inheritdoc/>
    public string WaystoneNameAt(int tileX, int tileY) => _fastTravel.WaystoneNameAt(tileX, tileY);

    /// <inheritdoc/>
    public byte BiomeAt(int tileX, int tileY) => _fastTravel.BiomeAt(tileX, tileY);

    /// <summary>Queues the rename of a waystone for the next tick.</summary>
    internal ValueTask<WorldMutationOutcome> SubmitWaystoneRenameAsync(ulong connectionId, int tileX, int tileY, string name) =>
        _commands.SubmitTargetedAsync(
            WorldCommandKind.WaystoneRename, connectionId, (uint)tileX | ((ulong)(uint)tileY << 32), name);

    /// <inheritdoc/>
    public OpStatus TryRenameWaystone(ulong connectionId, int tileX, int tileY, string name)
    {
        lock (_gate)
        {
            return _fastTravel.RenameLocked(connectionId, tileX, tileY, name);
        }
    }

    /// <summary>Asks <see cref="FastTravel.TravelRules"/> for the connection's player.</summary>
    internal OpStatus CheckTravel(ulong connectionId, WorldTransferPurpose purpose)
    {
        lock (_gate)
        {
            return _players.TryGetByConnection(connectionId, out PlayerState? state)
                ? _travel.Check(state, purpose)
                : OpStatus.NotFound;
        }
    }

    // Shrines (ADR-126).

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitShrinePrayAsync(ulong connectionId, int tileX, int tileY) =>
        _commands.SubmitAsync(WorldCommandKind.ShrinePray, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public OpStatus TryPray(ulong connectionId, int tileX, int tileY)
    {
        lock (_gate)
        {
            return _shrines.TryPrayLocked(connectionId, tileX, tileY);
        }
    }

    // Replication: forwards for the partials that still call the world.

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

    // A reward the bag had no room for stays its owner's while it lies there.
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
    public OpStatus TryUpdateBuildPermission(ulong connectionId, string targetCharacterName, bool allow)
    {
        OpStatus status = _building.TryUpdateBuildPermission(connectionId, targetCharacterName, allow);
        this.RefreshSprinklers(status);
        return status;
    }

    internal OpStatus TryShareWithCharacter(ulong connectionId, Guid guestCharacterId, bool allow)
    {
        OpStatus status = _building.TryShareWithCharacter(connectionId, guestCharacterId, allow);
        this.RefreshSprinklers(status);
        return status;
    }

    /// <summary>Lets the sprinklers follow a change of who trusts whom (ADR-125 D2). Takes the world lock.</summary>
    internal void RefreshSprinklers(OpStatus status)
    {
        if (status != OpStatus.Ok)
        {
            return;
        }

        lock (_gate)
        {
            _fields?.Shelter.RefreshSprinklers();
        }
    }

    internal bool TryFindCharacter(string name, out Guid characterId) => _building.TryFindCharacter(name, out characterId);

    /// <inheritdoc cref="Replication.ChunkDeltaServer.TryPopulateChunkDeltaPacket"/>
    public bool TryPopulateChunkDeltaPacket(ulong connectionId, int chunkX, int chunkY, uint knownRevision, MapChunkDelta target, bool isEndOfStream = true, ChunkDeltaColumns? columns = null) =>
        _chunkDeltas.TryPopulateChunkDeltaPacket(connectionId, chunkX, chunkY, knownRevision, target, isEndOfStream, columns);

    /// <summary>Gets the structure definitions used by the server.</summary>
    internal StructureCatalog StructureCatalog => _construction.Catalog;

    /// <inheritdoc cref="Construction.BuildingService.LoadBuildPermissions"/>
    public void LoadBuildPermissions(IReadOnlyList<(ulong OwnerId, ulong GuestId)> grants) => _building.LoadBuildPermissions(grants);

    // Codex (its boss achievements with it) and the contracts that name the event boss's kind (ADR-102).
    private void CountBossKindLocked(PlayerState state, ushort archetype)
    {
        _codex.RecordMonsterKillLocked(state, archetype);
        _worldBounties.OnMonsterKilledLocked(state, archetype);
    }

    // The auction house (ADR-086): the rules live in AuctionWorldService.

    /// <summary>Gets the auction house terms of the active economy.</summary>
    public AuctionConfig AuctionTerms => _tables.Economy?.Config.Auction ?? new AuctionConfig();

    /// <inheritdoc/>
    public ValueTask PrepareAuctionAsync(AuctionTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        ticket.Origin = this;
        return _auction.PrepareAsync(ticket);
    }

    /// <inheritdoc/>
    public ValueTask CompleteAuctionAsync(AuctionTicket ticket, bool committed) => _auction.Commits.CompleteAsync(ticket, committed);

    private bool IsPerishableFoodLocked(uint itemId) =>
        _needs.TryGetFoodCode(itemId, out string code) && _needs.Food.TryGetIndex(code, out int index) && _needs.Food.Get(index).IsPerishable;

    // Mail (ADR-110): the rules live in MailWorldService.

    /// <summary>Gets the mail terms of the active economy.</summary>
    public MailConfig MailTerms => _tables.Economy?.Config.Mail ?? new MailConfig();

    /// <inheritdoc/>
    public ValueTask PrepareMailAsync(MailTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        ticket.Origin = this;
        return _mail.PrepareAsync(ticket);
    }

    /// <inheritdoc/>
    public ValueTask CompleteMailAsync(MailTicket ticket, bool committed) => _mail.Commits.CompleteAsync(ticket, committed);

    private bool IsNearMailboxLocked(Vector2 position) => StationReach.IsNearStructure(
        _chunkWorld.Buildings, position, _chunkWorld.TileSize, StructureKind.Mailbox, StructureKind.Mailbox, InteractionReach.Of(StructureKind.Mailbox).WholeTiles);

    // The guild vault (ADR-085): the rules live in GuildVaultWorldService.

    /// <inheritdoc/>
    public ValueTask PrepareVaultAsync(GuildVaultTicket ticket)
    {
        System.ArgumentNullException.ThrowIfNull(ticket);
        ticket.Origin = this;
        return _guildVault.PrepareAsync(ticket);
    }

    /// <inheritdoc/>
    public ValueTask CompleteVaultAsync(GuildVaultTicket ticket, bool committed) => _guildVault.Commits.CompleteAsync(ticket, committed);

    // Saving.

    /// <inheritdoc/>
    public Task FlushDirtyPersistenceAsync(CancellationToken ct = default) => _saves.FlushAsync(ct);

    /// <inheritdoc/>
    public UnsavedWorldRows CountUnsaved()
    {
        HashSet<Guid> characters = [];
        int chunks = this.AddUnsaved(characters);
        return new UnsavedWorldRows(characters.Count, chunks);
    }

    /// <summary>Adds this world's unsaved characters and returns how many of its chunks are unsaved.</summary>
    internal int AddUnsaved(HashSet<Guid> characters)
    {
        lock (_gate)
        {
            _persistence.AddUnsaved(_players.Values, characters);
            characters.UnionWith(_owed.Ids);
            return _flusher.CountUnsavedChunksLocked();
        }
    }

    // Dispatch: what the tick staged goes out, outside the world lock.

    private void DispatchPendingTickOutputs()
    {
        _outbound.Dispatch(_outboundSink);
        _invitations.Send(this.Notices);
        _warfield.DispatchGuildWar();
        _worldBoss.Dispatch();
        _power.DispatchLevelChanges(this.Presence);
        _fastTravel.Dispatch();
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
        public bool ApplyHit(WorldSimulation world, Entity attacker, Entity victim, Vector2 origin, float damage) =>
            this.Reaches(world, attacker, victim, origin) && owner._damage.ApplyMonsterHit(attacker, victim, damage);

        public Entity LaunchProjectile(WorldSimulation world, in ProjectileLaunchRequest request) =>
            owner._damage.LaunchMonsterProjectile(in request);

        // Walls stop a blow as they stop a player's: nothing is hit through a closed house.
        private bool Reaches(WorldSimulation world, Entity attacker, Entity victim, Vector2 origin)
        {
            EntityRegistry entities = world.Entities;
            if (!entities.HasTransform(victim))
            {
                return false;
            }

            uint mask = entities.HasCollider(attacker) ? entities.GetCollider(attacker).Mask : uint.MaxValue;
            ITileWalkabilityGrid? land = TerrainMask.IsWaterBound(mask) ? owner._chunkWorld.NavGrid : null;
            ITileWalkabilityGrid? water = land?.ForTerrainMask(mask);

            // An aim point the attacker cannot see, or one led into a wall, would hide everybody on the attacker's side
            // of it: the blow then comes from the attacker.
            if (entities.HasTransform(attacker))
            {
                Vector2 from = entities.GetTransform(attacker).Position;
                if (origin != from && (!this.Sees(water, land, from, origin) || (water is null && IsInsideSolid(world, origin))))
                {
                    origin = from;
                }
            }

            return this.Sees(water, land, origin, entities.GetTransform(victim).Position);
        }

        // Deep water is solid to the terrain raycast, so a water creature reads the grids, as it does for its sight.
        private bool Sees(ITileWalkabilityGrid? water, ITileWalkabilityGrid? land, Vector2 from, Vector2 to) =>
            water is not null
                ? WaterSight.IsClear(water, land!, from, to, owner.TileSize)
                : owner._combat.HasLineOfSight(from, to);

        // The sight rule stops short of its end, so a point just inside a wall still looks seen.
        private static bool IsInsideSolid(WorldSimulation world, Vector2 point)
        {
            Ray2D probe = new(point, Vector2.UnitX, 0.01f);
            return world.Raycast(in probe, out _);
        }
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

    // Handed to a service that is built before the one that answers.
    private void QueueLootSpawnRefreshLocked(ulong lootNetId) => _replication.QueueSpawnRefresh(lootNetId);

    private long ShareGoldLocked(PlayerState picker, Vector2 position, long amount) => _partyRewards.ShareGoldLocked(picker, position, amount);

    private void ReplicateFurnaceLitLocked(int tileX, int tileY) => _building.ReplicateFurnaceLit(tileX, tileY);

    private uint RollCryptTreasureMapLocked(int tileX, int tileY, long filledAtUnixMs) =>
        _mapSources.RollCryptChestMapLocked(tileX, tileY, filledAtUnixMs);

    private void OnDuelStartedLocked(PlayerState state) => _bouts.OnDuelStartedLocked(state);

    /// <summary><see cref="IPlayerActionContext"/> for <see cref="PlayerActionService"/>. Invoked inside the locked simulation tick.</summary>
    private sealed class PlayerActionHost(AuthoritativeWorld owner) : IPlayerActionContext
    {
        public void MarkDirty(PlayerState state, bool inventoryChanged) => owner._changes.MarkDirty(state, inventoryChanged);

        public void MarkExchanged(PlayerState state) => owner._persistence.MarkExchanged(state.SourceCharacter.Id);

        public void Wake(PlayerState state) => owner._survival.WakeLocked(state);

        public void EndProtection(PlayerState state) => owner._protection.EndLocked(state);

        public bool IsAboard(PlayerState state) => owner._boats.IsAboardLocked(state);

        public bool IsRiding(PlayerState state) => owner._mounts.IsRidingLocked(state);

        public float FireworkCooldownSeconds => owner._tables.Economy?.Festivals?.FireworkCooldownSeconds ?? 3f;

        public bool TryBeginEating(PlayerState state, in ItemSlot activeSlot) => owner._survival.TryBeginEatingActiveSlotLocked(state, in activeSlot);

        public bool UsePlaceable(PlayerState state, Vector2 attackerPos, ItemSlot activeSlot, ItemArchetype archetype) =>
            owner._building.PlaceFromHand(state, attackerPos, activeSlot, archetype);

        public bool TryRequestHomeRecall(PlayerState state) => owner._fastTravel.QueueHomeRecallLocked(state);

        public bool TryStartDefence(PlayerState state) => owner._baseDefence.TryStartDefenceLocked(state);

        public bool TryResetAttributesFromConsumable(PlayerState state)
        {
            if (owner._progressionService.TryResetAttributes(state, out _) != Carbon.Contracts.Common.OpStatus.Ok)
            {
                return false;
            }

            if (owner._simulation.Entities.HasTransform(state.Entity))
            {
                Vector2 pos = owner._simulation.Entities.GetTransform(state.Entity).Position;
                owner._updates.StageEquipment(state, pos);
                owner._combat.QueueSkillCast(pos, Vector2.UnitX, state.Session.PlayerNetworkId, (byte)SkillCatalog.VitalSurgeId);
            }

            return true;
        }

        public bool TryUseTamingTreat(PlayerState state, uint itemId) => owner._petTaming.TryUseTreatLocked(state, itemId);

        public bool TryUseTreasureMap(PlayerState state, uint itemId) => owner._mapUse.TryUseLocked(state, itemId);

        public bool IsTreasureMapOutOfPlace(uint itemId) => owner._mapUse.IsOutOfPlace(itemId);

        public void RecordItemDiscovered(PlayerState state, uint itemId) => owner._codex.RecordItemDiscoveredLocked(state, itemId);

        public bool StrikeOpponent(PlayerState state, PlayerState opponent, Vector2 origin, Vector2 aimDir, float damage, bool isCritical, float knockbackSpeed, bool weaponStrike, DamageKind kind) =>
            owner._bouts.StrikeOpponentLocked(state, opponent, origin, aimDir, damage, isCritical, knockbackSpeed, weaponStrike, kind);

        public void ApplySkillSelfStatus(PlayerState state, SkillDefinition skill, in SkillSpec spec) =>
            owner._skillStatuses.ApplySelf(state, skill, in spec);

        public void ApplySkillProcToMonsters(PlayerState state, SkillDefinition skill, in SkillSpec spec, ReadOnlySpan<Entity> targets) =>
            owner._skillStatuses.ApplyToMonsters(state, skill, in spec, targets);
    }

    // Pets.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitPetCommandAsync(ulong connectionId, PetAction action, byte slot, byte bagSlot) =>
        _commands.SubmitAsync(WorldCommandKind.PetCommand, connectionId, (ushort)action, slot, bagSlot);

    /// <inheritdoc cref="PetStable.TryCommand"/>
    public OpStatus TryPetCommand(ulong connectionId, PetAction action, byte slot, byte bagSlot) =>
        _petStable.TryCommand(connectionId, action, slot, bagSlot);

    // Prop regrowth.

    /// <inheritdoc cref="Props.SaplingPlanting.TryPlantSapling"/>
    internal OpStatus TryPlantSapling(ulong connectionId, int tileX, int tileY) => _saplings.TryPlantSapling(connectionId, tileX, tileY);

    // Guild war.

    /// <summary>Gets whether this world is the guild war battlefield.</summary>
    public bool IsWarWorld => _traits.IsWar;

    internal GuildWarService? War => _warfield.War;

    /// <inheritdoc cref="WarfieldService.AttachGuildWarAsync"/>
    internal Task AttachGuildWarAsync(IGuildWarRoster roster, IGuildWarStore store, WarRecruits recruits, GuildWarMover mover) =>
        _warfield.AttachGuildWarAsync(roster, store, recruits, mover);

    /// <inheritdoc cref="WarfieldService.ExpectWarFighter"/>
    internal void ExpectWarFighter(CharacterRecord home, uint matchId) => _warfield.ExpectWarFighter(home, matchId);

    internal WarfieldService Warfield => _warfield;

    internal WarReadiness WarReadiness => _warReadiness;

    /// <inheritdoc cref="War.WarReadiness.IsFreeForWar"/>
    internal bool IsFreeForWar(ulong connectionId) => _warReadiness.IsFreeForWar(connectionId);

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
            _deaths.NoteHurt(state, boss.NetworkId);
            _rewards.OnDamaged(state, boss.NetworkId, hp.Current - left, left <= 0f);
            if (left <= 0f)
            {
                _deaths.Die(target);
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
    internal bool OwesCharacterSaves
    {
        get
        {
            lock (_gate)
            {
                return _owed.Any;
            }
        }
    }

    /// <summary>Gets the save started by the latest harvest.</summary>
    internal Task HarvestSave => _fields?.Pace?.HarvestSave ?? Task.CompletedTask;

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFarmActionAsync(ulong connectionId, FarmActionKind action, int tileX, int tileY)
    {
        Commands.WorldCommandKind kind = FarmHand.CommandOf(action);
        return kind == default
            ? ValueTask.FromResult(new WorldMutationOutcome(OpStatus.Invalid, 0))
            : _commands.SubmitAsync(kind, connectionId, tileX: tileX, tileY: tileY);
    }

    /// <summary>
    /// Plants, waters, harvests or clears the plot with the held item. Synchronous form used by the tick and tests;
    /// handlers use <see cref="SubmitFarmActionAsync"/>. A refused request changes nothing.
    /// </summary>
    public OpStatus TryFarmAction(ulong connectionId, FarmActionKind action, int tileX, int tileY) =>
        _fields?.Hand.Act(connectionId, action, tileX, tileY) ?? OpStatus.Forbidden;

    /// <inheritdoc/>
    public bool TryPopulateFarmPlotSync(ulong connectionId, int chunkX, int chunkY, int start, FarmPlotSync packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        return _fields?.Chunks.TryPopulate(connectionId, chunkX, chunkY, start, packet) ?? false;
    }

    // Base defence.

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

                    _deaths.NoteHurt(player, identity.NetworkId);
                    _deaths.Die(monster);
                }
            }
        }
    }

    /// <summary>Gets or sets the post that carries what a rift could not put in a bag (ADR-120).</summary>
    public Rift.ISystemMail? SystemMail
    {
        get => _rift.Mail;
        set => _rift.Mail = value;
    }

    // Achievements.

    /// <summary>Gets or sets the achievement ledger shared by every world; <see langword="null"/> turns it off.</summary>
    public AchievementLedger? Achievements
    {
        get => _achievementRecorder.Ledger;
        set => _achievementRecorder.Ledger = value;
    }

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

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestSkipAsync(ulong connectionId) =>
        _commands.SubmitAsync(WorldCommandKind.QuestSkip, connectionId, arg0: 0);

    /// <inheritdoc cref="QuestService.TrySkipQuest"/>
    public OpStatus TrySkipQuest(ulong connectionId) => _questService.TrySkipQuest(connectionId);

    /// <summary>Gets the last read of a stored tower or rift best that a quest started (tests wait on it).</summary>
    internal Task QuestBestRead => _questService.BestRead;

    /// <summary>Gets the bests this world holds itself.</summary>
    internal IStoredBests OwnBests => _storedBests;

    /// <summary>Sets where quests read the best floor and tier; a world alone asks itself.</summary>
    internal IStoredBests StoredBests
    {
        set => _questService.Bests = value;
    }

    /// <inheritdoc cref="WorldBountyCoordinator.TryActLocked"/>
    public OpStatus TryBountyAction(ulong connectionId, BountyActionKind action, byte slotIndex, int tileX, int tileY, int dayNumber)
    {
        lock (_gate)
        {
            return _worldBounties.TryActLocked(connectionId, action, slotIndex, tileX, tileY, dayNumber);
        }
    }

    /// <inheritdoc cref="QuestService.TryAcceptQuest"/>
    public OpStatus TryAcceptQuest(ulong connectionId) => _questService.TryAcceptQuest(connectionId);

    /// <inheritdoc cref="QuestService.TryTurnInQuest"/>
    public OpStatus TryTurnInQuest(ulong connectionId, ulong npcNetworkId) => _questService.TryTurnInQuest(connectionId, npcNetworkId);

    /// <inheritdoc cref="QuestService.TryTrackQuest"/>
    public OpStatus TryTrackQuest(ulong connectionId, bool tracked) => _questService.TryTrackQuest(connectionId, tracked);

    // Construction reports no builder: the finished structure's owner is the player who did it.
    private void OnStructureCompletedLocked(int tileX, int tileY, StructureKind kind)
    {
        _chests.OnStructureCompletedLocked(tileX, tileY, kind);
        if (_building.CurrentBuilder is { } builder)
        {
            _achievementRecorder.OnAchievementDeedLocked(builder, AchievementDeed.StructureBuilt, (uint)kind);
        }

        foreach (KeyValuePair<ulong, PlayerState> player in _players)
        {
            if (_construction.IsOwnedBy(tileX, tileY, StructureOwners.OwnerIdOf(player.Value.SourceCharacter.Id)))
            {
                _questService.OnPlayerDeedLocked(player.Value, PlayerDeed.Build, (uint)kind);
                return;
            }
        }
    }

    // Chat.

    /// <summary>Gets the gold it costs to found a guild (<c>economy.json → guild.createGold</c>, ADR-060).</summary>
    public long GuildCreateGold => _tables.Economy?.Config.Guild.CreateGold ?? new Carbon.Economy.Config.GuildConfig().CreateGold;

    /// <summary>Gets the guild tunables (<c>economy.json → guild</c>).</summary>
    public Carbon.Economy.Config.GuildConfig GuildConfig => _tables.Economy?.Config.Guild ?? new Carbon.Economy.Config.GuildConfig();

    /// <inheritdoc/>
    public ValueTask<bool> CollectNearbyPlayersAsync(ulong connectionId, float radius, List<ulong> output) =>
        _chat.CollectNearbyPlayersAsync(connectionId, radius, output);

    /// <inheritdoc/>
    public ValueTask<bool> TryChargeDiamondsAsync(ulong connectionId, long diamonds) => _chat.TryChargeDiamondsAsync(connectionId, diamonds);

    /// <inheritdoc/>
    public ValueTask<bool> TryChargeGoldAsync(ulong connectionId, long gold) => _chat.TryChargeGoldAsync(connectionId, gold);

    // Parties.

    internal IPartyRoster? Parties
    {
        get => _partyShare.Roster;
        set => _partyShare.Roster = value;
    }

    /// <inheritdoc cref="PartyRewards.TryReadPartyVitals"/>
    internal bool TryReadPartyVitals(ulong connectionId, out PartyVitalsSnapshot vitals) => _partyRewards.TryReadPartyVitals(connectionId, out vitals);

    // Survival.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSetRestingAsync(ulong connectionId, bool rest) =>
        _commands.SubmitAsync(WorldCommandKind.SetResting, connectionId, rest ? (ushort)1 : (ushort)0);

    /// <inheritdoc cref="SurvivalService.TrySetResting"/>
    public OpStatus TrySetResting(ulong connectionId, bool rest) => _survival.TrySetResting(connectionId, rest);

    // Death and respawn.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRespawnAsync(ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary) =>
        _commands.SubmitAsync(WorldCommandKind.Respawn, connectionId, (ushort)mode);

    /// <inheritdoc cref="PlayerDeathService.TryRespawn"/>
    public OpStatus TryRespawn(ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary) => _death.TryRespawn(connectionId, mode);

    /// <inheritdoc cref="PlayerDeathService.IsPlayerDead"/>
    public bool IsPlayerDead(ulong connectionId) => _death.IsPlayerDead(connectionId);

    // Duels and bouts.

    /// <inheritdoc/>
    public IWorldDuelService Duels => _duels;

    internal DuelService DuelRules => _duels;

    /// <inheritdoc/>
    public bool IsDueling(ulong connectionId) => _players.TryGetByConnection(connectionId, out PlayerState? state) && state.Bout is not null;

    // Water (ADR-032 D10–D12): the read side for tests and tools. The rules live in OxygenService.

    /// <summary>Gets the water movement and oxygen rules the world runs on (<c>water.json</c>).</summary>
    internal WaterRules WaterRules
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
    internal bool TryGetOxygen(ulong connectionId, out float oxygenSeconds, out SwimState swimState)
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

    internal bool IsInCreativeOrGodMode(ulong connectionId)
    {
        lock (_gate)
        {
            return _players.TryGetByConnection(connectionId, out PlayerState? state) && (state.IsCreative || state.IsGodMode);
        }
    }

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
}
