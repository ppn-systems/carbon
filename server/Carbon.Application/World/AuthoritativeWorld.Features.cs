// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using System.Threading;
using System;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World.Admin;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Creative;
using Carbon.Application.World.Death;
using Carbon.Application.World.Defence;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Farming;
using Carbon.Application.World.FastTravel;
using Carbon.Application.World.Fishing;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Tower;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.War;
using Carbon.Application.World.WorldBoss;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Maps;
using Carbon.Economy.Config;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Networking;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS;
using Carbon.Economy.Loot;

namespace Carbon.Application.World;

/// <summary>
/// The features that are classes of their own (ADR-111). The world creates them, calls them at its points of the tick,
/// forwards its ports to them and serves the narrow interfaces they ask for. They hold their own state.
/// </summary>
public sealed partial class AuthoritativeWorld :
    IWaystoneWorldEndpoint,
    INearbyPlayerQuery, IDiamondFeeCollector, IGoldFeeCollector,
    IAuctionWorld, IMailWorld, IGuildVaultWorld
{
    private string[]? _worldIds;

    // The classes that do the work, for tests that drive one directly.

    internal Combat.PlayerDamageService Damage => _parts.Damage;

    internal Combat.CombatService Combat => _parts.Combat;

    internal Combat.MonsterRewardService Rewards => _parts.Rewards;

    internal Combat.MonsterDeathService Deaths => _parts.Deaths;

    internal WorldBossService WorldBoss => _parts.WorldBoss;

    internal Commerce.PlayerWalletService Wallets => _parts.Wallets;

    internal Replication.ChunkDeltaServer ChunkDeltas => _parts.ChunkDeltas;

    internal Construction.BuildingService Building => _parts.Building;

    internal RunningHunts Hunts => _parts.RunningHunts;

    internal MapSources MapSources => _parts.MapSources;

    /// <summary>Tests: waits for the hunt loads, the site searches and the flush of a won hunt that are still running.</summary>
    internal async Task WaitForTreasureWorkAsync()
    {
        Task[] work;
        lock (_gate)
        {
            work = [.. _parts.RunningHunts.PendingLoads, .. _parts.MapStudy.PendingSearches, _parts.HuntFlush.Started];
        }

        await Task.WhenAll(work).ConfigureAwait(false);
    }

    internal GroundLootService GroundLoot => _parts.GroundLoot;

    /// <summary>Gets what lies on the ground.</summary>
    internal GroundLootBook LyingLoot => _parts.LyingLoot;

    internal DefenceGrounds Defence => _parts.Defence;

    internal CreativeModes CreativeModes => _parts.CreativeModes;

    internal WorldBountyCoordinator BountyCoordinator => _parts.WorldBounties;

    // Tower and the arenas it shares with the rifts.

    /// <summary>Gets whether this world is the challenge tower.</summary>
    public bool IsTowerWorld => _parts.Traits.IsTower;

    internal void SetTowerReturnCallback(Func<ulong, Task> callback) => _parts.Arenas.SetReturnCallback(callback);

    internal TowerService Towers => _parts.Tower;

    internal TowerBests TowerBests => _parts.TowerBests;

    internal bool HasTowerRun(Guid characterId) => _parts.Tower.HasTowerRun(characterId);

    // Rifts.

    /// <summary>Gets whether this world holds the party rifts.</summary>
    public bool IsRiftWorld => _parts.Traits.IsRift;

    internal RiftService Rifts => _parts.Rift;

    internal RiftLedger? RiftLedger => _parts.Rift.RiftLedger;

    /// <summary>Gets or sets how many rooms of a run empty themselves (<c>CARBON_DEBUG_RIFT_CLEAR</c>, screenshot tool).</summary>
    internal byte DebugRiftClearRooms
    {
        get => _parts.Rift.DebugRiftClearRooms;
        set => _parts.Rift.DebugRiftClearRooms = value;
    }

    internal void BeginRift(int zone, long partyId, IReadOnlyList<Guid> arrived) => _parts.Rift.BeginRift(zone, partyId, arrived);

    internal bool HasRiftMember(Guid characterId) => _parts.Rift.HasRiftMember(characterId);

    // Seasons.

    internal Seasons.SeasonService Seasons => _parts.Seasons;

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSeasonExchangeAsync(ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity) =>
        _parts.Commands.SubmitEntityCommandAsync(WorldCommandKind.SeasonExchange, connectionId, keeperNetworkId, itemId, quantity);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSeasonSwitchAsync(ulong connectionId, SeasonKind? season) =>
        _parts.Commands.SubmitAsync(
            WorldCommandKind.SeasonSwitch, connectionId, arg0: season is { } forced ? (ushort)forced : Application.World.Seasons.SeasonService.FollowsCalendar);

    /// <inheritdoc cref="Application.World.Seasons.SeasonService.TrySwitch"/>
    public OpStatus TrySeasonSwitch(ushort season) => _parts.Seasons.TrySwitch(season);

    /// <inheritdoc cref="Application.World.Seasons.SeasonService.TryExchange"/>
    public OpStatus TrySeasonExchange(ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity) =>
        _parts.Seasons.TryExchange(connectionId, keeperNetworkId, itemId, quantity);

    // Treasure maps.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTreasureActionAsync(ulong connectionId, TreasureAction action) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.TreasureDig, connectionId, arg0: (ushort)action);

    /// <inheritdoc cref="TreasureRequests.TryTreasureAction"/>
    public OpStatus TryTreasureAction(ulong connectionId, TreasureAction action) => _parts.TreasureRequests.TryTreasureAction(connectionId, action);

    /// <summary>Tests: the item of every stack on the ground.</summary>
    internal IEnumerable<uint> GroundLootItemIds
    {
        get
        {
            foreach (GroundDrop entry in _parts.LyingLoot.Entries)
            {
                yield return entry.Item.ItemId;
            }
        }
    }

    /// <summary>Tests: the holds and trade marks that decide what a flush saves.</summary>
    internal Persistence.CharacterPersistenceService Persistence => _parts.Persistence;

    /// <summary>The crypt chest seeder, so a test can fill a chest without building a cavern.</summary>
    internal Caverns.CavernCryptCoordinator Crypts => _parts.Crypts;

    // Fishing.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFishingCastAsync(ulong connectionId, int tileX, int tileY) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.FishingCast, connectionId, tileX: tileX, tileY: tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFishingReelAsync(ulong connectionId) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.FishingReel, connectionId, tileX: 0, tileY: 0);

    /// <inheritdoc cref="FishingCast.TryFishingCast"/>
    public OpStatus TryFishingCast(ulong connectionId, int tileX, int tileY) => _parts.Cast.TryFishingCast(connectionId, tileX, tileY);

    /// <inheritdoc cref="FishingReel.TryFishingReel"/>
    public OpStatus TryFishingReel(ulong connectionId) => _parts.Reel.TryFishingReel(connectionId);

    // Weather.

    /// <summary>Test seam: the weather right now.</summary>
    internal WeatherKind CurrentWeather
    {
        get
        {
            lock (_gate)
            {
                return _parts.Environment.Weather;
            }
        }
    }

    internal float DetectionScaleAt(Vector2 position) => _parts.Weather.DetectionScaleAt(position);

    // Lucky wheel.

    /// <inheritdoc/>
    public ValueTask<LuckyWheelSpinReceipt> SubmitLuckyWheelSpinAsync(ulong connectionId, ulong npcNetworkId, byte spinCount) =>
        _parts.LuckyWheel.SubmitAsync(connectionId, npcNetworkId, spinCount);

    // Fast travel.

    /// <inheritdoc/>
    string IWaystoneWorldEndpoint.Id => this.WorldId;

    /// <summary>Gets the world spawn tile coordinate.</summary>
    public (int TileX, int TileY) SpawnTile => (
        (int)MathF.Floor(_parts.ChunkWorld.SpawnWorldPosition.X / this.TileSize),
        (int)MathF.Floor(_parts.ChunkWorld.SpawnWorldPosition.Y / this.TileSize));

    internal void SetHomeRecallCallback(Func<ulong, Task<WorldTransferOutcome>> callback) => _parts.FastTravel.SetHomeRecallCallback(callback);

    /// <inheritdoc/>
    public bool TryFindOwnedBed(ulong ownerId, out int tileX, out int tileY) => _parts.FastTravel.TryFindOwnedBed(ownerId, out tileX, out tileY);

    /// <inheritdoc/>
    public bool IsHomeBed(ulong ownerId, int tileX, int tileY) => _parts.FastTravel.IsHomeBed(ownerId, tileX, tileY);

    /// <inheritdoc cref="FastTravelService.TryFindArrivalBeside"/>
    internal bool TryFindArrivalBeside(int tileX, int tileY, out Vector2 position) =>
        _parts.FastTravel.TryFindArrivalBeside(tileX, tileY, out position);

    /// <inheritdoc/>
    public void CollectWaystones(ulong ownerId, List<(int TileX, int TileY)> results) => _parts.FastTravel.CollectWaystones(ownerId, results);

    /// <summary>Gets the structure owner id for the player bound to <paramref name="connectionId"/>.</summary>
    public bool TryGetOwnerId(ulong connectionId, out ulong ownerId) =>
        _parts.FastTravel.TryGetOwnerId(connectionId, out ownerId);

    /// <inheritdoc cref="FastTravelService.HomeOf"/>
    public CharacterHome HomeOf(ulong connectionId) => _parts.FastTravel.HomeOf(connectionId);

    /// <inheritdoc cref="FastTravelService.TryValidateStructureAccess"/>
    public bool TryValidateStructureAccess(
        ulong connectionId,
        int tileX,
        int tileY,
        StructureKind expectedKind,
        out ulong ownerId) =>
        _parts.FastTravel.TryValidateStructureAccess(connectionId, tileX, tileY, expectedKind, out ownerId);

    /// <inheritdoc/>
    public string WaystoneNameAt(int tileX, int tileY) => _parts.FastTravel.WaystoneNameAt(tileX, tileY);

    /// <inheritdoc/>
    public byte BiomeAt(int tileX, int tileY) => _parts.FastTravel.BiomeAt(tileX, tileY);

    /// <summary>Queues the rename of a waystone for the next tick.</summary>
    internal ValueTask<WorldMutationOutcome> SubmitWaystoneRenameAsync(ulong connectionId, int tileX, int tileY, string name) =>
        _parts.Commands.SubmitTargetedAsync(
            WorldCommandKind.WaystoneRename, connectionId, (uint)tileX | ((ulong)(uint)tileY << 32), name);

    /// <inheritdoc/>
    public OpStatus TryRenameWaystone(ulong connectionId, int tileX, int tileY, string name)
    {
        lock (_gate)
        {
            return _parts.FastTravel.RenameLocked(connectionId, tileX, tileY, name);
        }
    }

    /// <summary>Asks <see cref="FastTravel.TravelRules"/> for the connection's player.</summary>
    internal OpStatus CheckTravel(ulong connectionId, WorldTransferPurpose purpose)
    {
        lock (_gate)
        {
            return _parts.Players.TryGetByConnection(connectionId, out PlayerState? state)
                ? _parts.Travel.Check(state, purpose)
                : OpStatus.NotFound;
        }
    }

    // Shrines (ADR-126).

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitShrinePrayAsync(ulong connectionId, int tileX, int tileY) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.ShrinePray, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public OpStatus TryPray(ulong connectionId, int tileX, int tileY)
    {
        lock (_gate)
        {
            return _parts.Shrines.TryPrayLocked(connectionId, tileX, tileY);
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
        _parts.Combat.ApplyMonsterHits(attacker, attackerPos, aimDir, _parts.CombatHitScratch.AsSpan(0, hitCount), damage, isCritical, knockbackSpeed, weaponStrike);

    // Enchanting (ADR-052).

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitEnchantItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.EnchantItem, connectionId, slotIndex, expectedItemId, (byte)action | (lineIndex << 8), scrollItemId);

    /// <inheritdoc cref="Enchanting.EnchantingService.TryEnchantItem"/>
    public WorldMutationOutcome TryEnchantItem(ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex) =>
        _parts.Enchanting.TryEnchantItem(connectionId, slotIndex, expectedItemId, action, scrollItemId, lineIndex);

    // Sockets (ADR-093).

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSocketItemAsync(ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.SocketItem, connectionId, slotIndex, gemSlotIndex, (byte)action | (socketIndex << 8));

    /// <inheritdoc cref="Sockets.SocketService.TrySocketItem"/>
    public WorldMutationOutcome TrySocketItem(ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) =>
        _parts.Sockets.TrySocketItem(connectionId, action, slotIndex, socketIndex, gemSlotIndex);

    // Economy.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRepairItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.RepairItem, connectionId, slotIndex, expectedItemId, steps, (ushort)venue);

    /// <inheritdoc cref="Commerce.PlayerWalletService.TryRepairItem"/>
    public WorldMutationOutcome TryRepairItem(ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue) =>
        _parts.Wallets.TryRepairItem(connectionId, slotIndex, expectedItemId, steps, venue);

    // Inventory and loot.

    /// <inheritdoc cref="Inventory.InventoryCommandService.TryGetInventorySnapshot"/>
    public bool TryGetInventorySnapshot(ulong connectionId, List<(ushort SlotIndex, ItemSlot Slot)> output) =>
        _parts.Bag.TryGetInventorySnapshot(connectionId, output);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSelectHotbarSlotAsync(ulong connectionId, byte slotIndex) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.SelectHotbarSlot, connectionId, slotIndex);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCraftRecipeAsync(ulong connectionId, ushort recipeId, ushort quantity) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.CraftRecipe, connectionId, recipeId, quantity);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitMoveInventorySlotAsync(ulong connectionId, ushort fromSlot, ushort toSlot, ushort expectedItemId) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.MoveInventorySlot, connectionId, fromSlot, toSlot, arg3: expectedItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSplitInventorySlotAsync(ulong connectionId, ushort fromSlot, ushort toSlot, ushort quantity, ushort expectedItemId) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.SplitInventorySlot, connectionId, fromSlot, toSlot, quantity, expectedItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSortInventoryAsync(ulong connectionId) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.SortInventory, connectionId, arg0: 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitDestroyInventoryItemAsync(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.DestroyInventoryItem, connectionId, slotIndex, arg2: quantity, arg3: expectedItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitUpgradeInventoryItemAsync(ulong connectionId, ushort slotIndex, ushort protectionItemId = 0) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.UpgradeInventoryItem, connectionId, slotIndex, protectionItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitDropInventoryItemAsync(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.DropInventoryItem, connectionId, slotIndex, arg2: quantity, arg3: expectedItemId);

    /// <inheritdoc cref="Inventory.InventoryCommandService.TrySelectHotbarSlot"/>
    public OpStatus TrySelectHotbarSlot(ulong connectionId, byte slotIndex) => _parts.Bag.TrySelectHotbarSlot(connectionId, slotIndex);

    /// <inheritdoc cref="Inventory.InventoryCommandService.TryCraftRecipe"/>
    public OpStatus TryCraftRecipe(ulong connectionId, ushort recipeId, ushort quantity) => _parts.Bag.TryCraftRecipe(connectionId, recipeId, quantity);

    /// <inheritdoc cref="Inventory.InventoryCommandService.TryMoveInventorySlot"/>
    public OpStatus TryMoveInventorySlot(ulong connectionId, ushort fromSlot, ushort toSlot, ushort expectedItemId = 0) =>
        _parts.Bag.TryMoveInventorySlot(connectionId, fromSlot, toSlot, expectedItemId);

    /// <inheritdoc cref="Inventory.InventoryCommandService.TrySplitInventorySlot"/>
    public OpStatus TrySplitInventorySlot(ulong connectionId, ushort fromSlot, ushort toSlot, ushort quantity, ushort expectedItemId = 0) =>
        _parts.Bag.TrySplitInventorySlot(connectionId, fromSlot, toSlot, quantity, expectedItemId);

    /// <inheritdoc cref="Inventory.InventoryCommandService.TrySortInventory"/>
    public OpStatus TrySortInventory(ulong connectionId) => _parts.Bag.TrySortInventory(connectionId);

    /// <inheritdoc cref="Inventory.InventoryCommandService.TryDestroyInventoryItem"/>
    public OpStatus TryDestroyInventoryItem(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId = 0) =>
        _parts.Bag.TryDestroyInventoryItem(connectionId, slotIndex, quantity, expectedItemId);

    /// <inheritdoc cref="Inventory.InventoryCommandService.TryDropInventoryItem"/>
    public OpStatus TryDropInventoryItem(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId = 0) =>
        _parts.Bag.TryDropInventoryItem(connectionId, slotIndex, quantity, expectedItemId);

    /// <inheritdoc cref="Inventory.InventoryCommandService.EnqueuePickupLoot"/>
    public OpStatus EnqueuePickupLoot(ulong connectionId, ulong lootNetworkId) => _parts.Bag.EnqueuePickupLoot(connectionId, lootNetworkId);

    /// <inheritdoc cref="Inventory.ForgeEnhancementService.TryEnhanceInventoryItem"/>
    public WorldMutationOutcome TryEnhanceInventoryItem(ulong connectionId, ushort slotIndex, ushort protectionItemId, uint deterministicRollSeed = 0U) =>
        _parts.Enhancement.TryEnhanceInventoryItem(connectionId, slotIndex, protectionItemId, deterministicRollSeed);

    // A reward the bag had no room for stays its owner's while it lies there.
    // Building, harvesting and chunk changes.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitHarvestPropAsync(ulong connectionId, int tileX, int tileY) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.HarvestProp, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitPlaceStructureAsync(ulong connectionId, int tileX, int tileY, StructureKind structureType, StructureRotation rotation = StructureRotation.North) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.PlaceStructure, connectionId, tileX, tileY, structureType, rotation);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitPlaceStructureBatchAsync(ulong connectionId, (int X, int Y)[] tiles, StructureKind structureType, StructureRotation rotation = StructureRotation.North)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        return _parts.Commands.SubmitStructureBatchAsync(WorldCommandKind.PlaceStructureBatch, connectionId, structureType, rotation, tiles);
    }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitDemolishStructureAsync(ulong connectionId, int tileX, int tileY) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.DemolishStructure, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRepairStructureAsync(ulong connectionId, int tileX, int tileY) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.RepairStructure, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitUninstallStructureAsync(ulong connectionId, int tileX, int tileY) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.UninstallStructure, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitToggleDoorAsync(ulong connectionId, int tileX, int tileY) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.ToggleDoor, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitToggleNoRoofAsync(ulong connectionId, int tileX, int tileY, bool noRoof) =>
        _parts.Commands.SubmitTileFlagAsync(WorldCommandKind.ToggleNoRoof, connectionId, tileX, tileY, noRoof);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitBuildPermissionUpdateAsync(ulong connectionId, string targetCharacterName, bool allow)
    {
        ArgumentNullException.ThrowIfNull(targetCharacterName);
        return _parts.Commands.SubmitPayloadFlagAsync(WorldCommandKind.UpdateBuildPermission, connectionId, targetCharacterName, allow);
    }

    /// <inheritdoc cref="Props.PropHarvestCommandService.TryHarvestProp"/>
    public WorldMutationOutcome TryHarvestProp(ulong connectionId, int tileX, int tileY) => _parts.Harvest.TryHarvestProp(connectionId, tileX, tileY);

    /// <inheritdoc cref="Construction.BuildingService.TryPlaceStructure"/>
    public WorldMutationOutcome TryPlaceStructure(
        ulong connectionId,
        int tileX,
        int tileY,
        StructureKind structureType,
        StructureRotation rotation = StructureRotation.North,
        bool requireBuildTool = false) =>
        _parts.Building.TryPlaceStructure(connectionId, tileX, tileY, structureType, rotation, requireBuildTool);

    /// <inheritdoc cref="Construction.BuildingService.TryPlaceStructureBatch"/>
    public WorldMutationOutcome TryPlaceStructureBatch(
        ulong connectionId,
        (int X, int Y)[] tiles,
        StructureKind structureType,
        StructureRotation rotation = StructureRotation.North,
        bool requireBuildTool = false) =>
        _parts.Building.TryPlaceStructureBatch(connectionId, tiles, structureType, rotation, requireBuildTool);

    /// <inheritdoc cref="Construction.BuildingService.TryDemolishStructure"/>
    public WorldMutationOutcome TryDemolishStructure(ulong connectionId, int tileX, int tileY) =>
        _parts.Building.TryDemolishStructure(connectionId, tileX, tileY);

    /// <inheritdoc cref="Construction.BuildingService.TryRepairStructure"/>
    public WorldMutationOutcome TryRepairStructure(ulong connectionId, int tileX, int tileY) =>
        _parts.Building.TryRepairStructure(connectionId, tileX, tileY);

    /// <inheritdoc cref="Construction.BuildingService.TryUninstallStructure"/>
    public WorldMutationOutcome TryUninstallStructure(ulong connectionId, int tileX, int tileY) =>
        _parts.Building.TryUninstallStructure(connectionId, tileX, tileY);

    /// <inheritdoc cref="Construction.BuildingService.TryToggleDoor"/>
    public WorldMutationOutcome TryToggleDoor(ulong connectionId, int tileX, int tileY) => _parts.Building.TryToggleDoor(connectionId, tileX, tileY);

    /// <inheritdoc cref="Construction.BuildingService.TryToggleNoRoof"/>
    public WorldMutationOutcome TryToggleNoRoof(ulong connectionId, int tileX, int tileY, bool noRoof) =>
        _parts.Building.TryToggleNoRoof(connectionId, tileX, tileY, noRoof);

    /// <inheritdoc cref="Construction.BuildingService.TryUpdateBuildPermission"/>
    public OpStatus TryUpdateBuildPermission(ulong connectionId, string targetCharacterName, bool allow)
    {
        OpStatus status = _parts.Building.TryUpdateBuildPermission(connectionId, targetCharacterName, allow);
        this.RefreshSprinklers(status);
        return status;
    }

    internal OpStatus TryShareWithCharacter(ulong connectionId, Guid guestCharacterId, bool allow)
    {
        OpStatus status = _parts.Building.TryShareWithCharacter(connectionId, guestCharacterId, allow);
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
            _parts.Fields?.Shelter.RefreshSprinklers();
        }
    }

    internal bool TryFindCharacter(string name, out Guid characterId) => _parts.Building.TryFindCharacter(name, out characterId);

    /// <inheritdoc cref="Replication.ChunkDeltaServer.TryPopulateChunkDeltaPacket"/>
    public bool TryPopulateChunkDeltaPacket(ulong connectionId, int chunkX, int chunkY, uint knownRevision, MapChunkDelta target, bool isEndOfStream = true, ChunkDeltaColumns? columns = null) =>
        _parts.ChunkDeltas.TryPopulateChunkDeltaPacket(connectionId, chunkX, chunkY, knownRevision, target, isEndOfStream, columns);

    /// <summary>Gets the structure definitions used by the server.</summary>
    internal StructureCatalog StructureCatalog => _parts.Construction.Catalog;

    /// <inheritdoc cref="Construction.BuildingService.LoadBuildPermissions"/>
    public void LoadBuildPermissions(IReadOnlyList<(ulong OwnerId, ulong GuestId)> grants) => _parts.Building.LoadBuildPermissions(grants);

    // The auction house (ADR-086): the rules live in AuctionWorldService.

    /// <summary>Gets the auction house terms of the active economy.</summary>
    public AuctionConfig AuctionTerms => _parts.Tables.Economy?.Config.Auction ?? new AuctionConfig();

    /// <inheritdoc/>
    public ValueTask PrepareAuctionAsync(AuctionTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        ticket.Origin = this;
        return _parts.Auction.PrepareAsync(ticket);
    }

    /// <inheritdoc/>
    public ValueTask CompleteAuctionAsync(AuctionTicket ticket, bool committed) => _parts.Auction.Commits.CompleteAsync(ticket, committed);

    // Mail (ADR-110): the rules live in MailWorldService.

    /// <summary>Gets the mail terms of the active economy.</summary>
    public MailConfig MailTerms => _parts.Tables.Economy?.Config.Mail ?? new MailConfig();

    /// <inheritdoc/>
    public ValueTask PrepareMailAsync(MailTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        ticket.Origin = this;
        return _parts.Mail.PrepareAsync(ticket);
    }

    /// <inheritdoc/>
    public ValueTask CompleteMailAsync(MailTicket ticket, bool committed) => _parts.Mail.Commits.CompleteAsync(ticket, committed);

    // The guild vault (ADR-085): the rules live in GuildVaultWorldService.

    /// <inheritdoc/>
    public ValueTask PrepareVaultAsync(GuildVaultTicket ticket)
    {
        System.ArgumentNullException.ThrowIfNull(ticket);
        ticket.Origin = this;
        return _parts.GuildVault.PrepareAsync(ticket);
    }

    /// <inheritdoc/>
    public ValueTask CompleteVaultAsync(GuildVaultTicket ticket, bool committed) => _parts.GuildVault.Commits.CompleteAsync(ticket, committed);

    // Saving.

    /// <inheritdoc/>
    public Task FlushDirtyPersistenceAsync(CancellationToken ct = default) => _parts.Saves.FlushAsync(ct);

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
            _parts.Persistence.AddUnsaved(_parts.Players.Values, characters);
            characters.UnionWith(_parts.Owed.Ids);
            return _parts.Flusher.CountUnsavedChunksLocked();
        }
    }

    // Pets.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitPetCommandAsync(ulong connectionId, PetAction action, byte slot, byte bagSlot) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.PetCommand, connectionId, (ushort)action, slot, bagSlot);

    /// <inheritdoc cref="PetStable.TryCommand"/>
    public OpStatus TryPetCommand(ulong connectionId, PetAction action, byte slot, byte bagSlot) =>
        _parts.PetStable.TryCommand(connectionId, action, slot, bagSlot);

    // Prop regrowth.

    /// <inheritdoc cref="Props.SaplingPlanting.TryPlantSapling"/>
    internal OpStatus TryPlantSapling(ulong connectionId, int tileX, int tileY) => _parts.Saplings.TryPlantSapling(connectionId, tileX, tileY);

    // Guild war.

    /// <summary>Gets whether this world is the guild war battlefield.</summary>
    public bool IsWarWorld => _parts.Traits.IsWar;

    /// <summary>Gets whether this world is caverns.</summary>
    internal bool IsCavern => _parts.Traits.IsCavern;

    internal GuildWarService? War => _parts.Warfield.War;

    /// <inheritdoc cref="WarfieldService.OpenGuildWarsAsync"/>
    internal Task OpenGuildWarsAsync(IGuildWarRoster roster, IGuildWarStore store, WarRecruits recruits, GuildWarMover mover) =>
        _parts.Warfield.OpenGuildWarsAsync(roster, store, recruits, mover);

    /// <inheritdoc cref="WarfieldService.ExpectWarFighter"/>
    internal void ExpectWarFighter(CharacterRecord home, uint matchId) => _parts.Warfield.ExpectWarFighter(home, matchId);

    internal WarfieldService Warfield => _parts.Warfield;

    internal WarReadiness WarReadiness => _parts.WarReadiness;

    /// <inheritdoc cref="War.WarReadiness.IsFreeForWar"/>
    internal bool IsFreeForWar(ulong connectionId) => _parts.WarReadiness.IsFreeForWar(connectionId);

    // World boss.

    /// <summary>Test seam: a blow on the boss through the same hooks a real hit calls.</summary>
    internal void LandBlowOnWorldBoss(ulong connectionId, float damage)
    {
        lock (_gate)
        {
            if (!_parts.Players.TryGetByConnection(connectionId, out PlayerState? state) || !_parts.WorldBoss.WorldBossEntity.IsValid ||
                !_parts.Simulation.TryGetNetworkIdentity(_parts.WorldBoss.WorldBossEntity, out NetworkIdentity boss))
            {
                return;
            }

            Entity target = _parts.WorldBoss.WorldBossEntity;
            if (_parts.StatusEffects.TryGetBuffer(target, out Carbon.Combat.Statuses.StatusEffectBuffer struck))
            {
                struck.LastBlow = damage;
            }

            HealthComponent hp = _parts.Simulation.Entities.GetHealth(target);
            float left = MathF.Max(0f, hp.Current - damage);
            _parts.Simulation.Entities.SetHealth(target, new HealthComponent(left, hp.Max));
            _parts.Deaths.NoteHurt(state, boss.NetworkId);
            _parts.Rewards.OnDamaged(state, boss.NetworkId, hp.Current - left, left <= 0f);
            if (left <= 0f)
            {
                _parts.Deaths.Die(target);
            }
        }
    }

    /// <summary>Test seam: a hit through the combat path every swing, shot and skill takes.</summary>
    internal void StrikeWorldBoss(ulong connectionId, float damage)
    {
        lock (_gate)
        {
            if (_parts.Players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                _parts.CombatHitScratch[0] = _parts.WorldBoss.WorldBossEntity;
                _ = this.ApplyMonsterHitsFromScratchLocked(
                    state, _parts.Simulation.Entities.GetTransform(_parts.WorldBoss.WorldBossEntity).Position, Vector2.UnitX, 1, damage, false, 0f);
            }
        }
    }

    internal void CollectConnections(List<ulong> into)
    {
        lock (_gate)
        {
            foreach (KeyValuePair<ulong, PlayerState> pair in _parts.Players)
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
                return _parts.Owed.Any;
            }
        }
    }

    /// <summary>Gets the save started by the latest harvest.</summary>
    internal Task HarvestSave => _parts.Fields?.Pace?.HarvestSave ?? Task.CompletedTask;

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFarmActionAsync(ulong connectionId, FarmActionKind action, int tileX, int tileY)
    {
        Commands.WorldCommandKind kind = FarmHand.CommandOf(action);
        return kind == default
            ? ValueTask.FromResult(new WorldMutationOutcome(OpStatus.Invalid, 0))
            : _parts.Commands.SubmitAsync(kind, connectionId, tileX: tileX, tileY: tileY);
    }

    /// <summary>
    /// Plants, waters, harvests or clears the plot with the held item. Synchronous form used by the tick and tests;
    /// handlers use <see cref="SubmitFarmActionAsync"/>. A refused request changes nothing.
    /// </summary>
    public OpStatus TryFarmAction(ulong connectionId, FarmActionKind action, int tileX, int tileY) =>
        _parts.Fields?.Hand.Act(connectionId, action, tileX, tileY) ?? OpStatus.Forbidden;

    /// <inheritdoc/>
    public bool TryPopulateFarmPlotSync(ulong connectionId, int chunkX, int chunkY, int start, FarmPlotSync packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        return _parts.Fields?.Chunks.TryPopulate(connectionId, chunkX, chunkY, start, packet) ?? false;
    }

    // Base defence.

    /// <summary>Holds or releases the saves of a character, as a guild vault commit does (test seam).</summary>
    internal void HoldSaves(Guid characterId, bool hold)
    {
        lock (_gate)
        {
            if (hold)
            {
                _parts.Persistence.Hold(characterId);
            }
            else
            {
                _parts.Persistence.Unhold(characterId);
            }
        }
    }

    /// <summary>Places a finished structure owned by a character, without materials (test seam).</summary>
    internal BuildOutcomeCode PlaceOwnedStructure(Guid characterId, int tileX, int tileY, StructureKind type, StructureRotation rotation)
    {
        lock (_gate)
        {
            BuildActor actor = new(StructureOwners.OwnerIdOf(characterId), tileX, tileY, byte.MaxValue);
            return _parts.Construction.PlaceCreativeInstant(in actor, tileX, tileY, type, rotation).Code;
        }
    }

    /// <summary>Kills every battle monster through the kill path, as the player of a connection would (test seam).</summary>
    internal void SlayBattleMonsters(ulong connectionId)
    {
        lock (_gate)
        {
            if (!_parts.Players.TryGetByConnection(connectionId, out PlayerState? player))
            {
                return;
            }

            foreach (DefenceBattle battle in _parts.Defence.Battles)
            {
                foreach (Entity monster in battle.Monsters)
                {
                    if (!_parts.Simulation.Entities.IsAlive(monster) || !_parts.Simulation.TryGetNetworkIdentity(monster, out NetworkIdentity identity))
                    {
                        continue;
                    }

                    _parts.Deaths.NoteHurt(player, identity.NetworkId);
                    _parts.Deaths.Die(monster);
                }
            }
        }
    }

    // Quests.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestAcceptAsync(ulong connectionId) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.QuestAccept, connectionId, arg0: 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestTurnInAsync(ulong connectionId, ulong npcNetworkId) =>
        _parts.Commands.SubmitEntityCommandAsync(WorldCommandKind.QuestTurnIn, connectionId, npcNetworkId, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestTrackAsync(ulong connectionId, bool tracked) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.QuestTrack, connectionId, arg0: tracked ? (ushort)1 : (ushort)0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestSkipAsync(ulong connectionId) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.QuestSkip, connectionId, arg0: 0);

    /// <inheritdoc cref="QuestRequests.TrySkip"/>
    public OpStatus TrySkipQuest(ulong connectionId) => _parts.QuestRequests.TrySkip(connectionId);

    /// <summary>Gets the last read of a stored tower or rift best that a quest started (tests wait on it).</summary>
    internal Task QuestBestRead => _parts.QuestBest.LastRead;

    /// <summary>Gets the bests this world holds itself.</summary>
    internal IStoredBests OwnBests => _parts.StoredBests;

    /// <summary>Sets where quests read the best floor and tier; a world alone asks itself.</summary>
    internal IStoredBests StoredBests
    {
        set => _parts.QuestBest.Source = value;
    }

    /// <inheritdoc cref="WorldBountyCoordinator.TryActLocked"/>
    public OpStatus TryBountyAction(ulong connectionId, BountyActionKind action, byte slotIndex, int tileX, int tileY, int dayNumber)
    {
        lock (_gate)
        {
            return _parts.WorldBounties.TryActLocked(connectionId, action, slotIndex, tileX, tileY, dayNumber);
        }
    }

    /// <inheritdoc cref="QuestRequests.TryAccept"/>
    public OpStatus TryAcceptQuest(ulong connectionId) => _parts.QuestRequests.TryAccept(connectionId);

    /// <inheritdoc cref="QuestRequests.TryTurnIn"/>
    public OpStatus TryTurnInQuest(ulong connectionId, ulong npcNetworkId) => _parts.QuestRequests.TryTurnIn(connectionId, npcNetworkId);

    /// <inheritdoc cref="QuestRequests.TryTrack"/>
    public OpStatus TryTrackQuest(ulong connectionId, bool tracked) => _parts.QuestRequests.TryTrack(connectionId, tracked);

    // Chat.

    /// <summary>Gets the gold it costs to found a guild (<c>economy.json → guild.createGold</c>, ADR-060).</summary>
    public long GuildCreateGold => _parts.Tables.Economy?.Config.Guild.CreateGold ?? new Carbon.Economy.Config.GuildConfig().CreateGold;

    /// <summary>Gets the guild tunables (<c>economy.json → guild</c>).</summary>
    public Carbon.Economy.Config.GuildConfig GuildConfig => _parts.Tables.Economy?.Config.Guild ?? new Carbon.Economy.Config.GuildConfig();

    /// <inheritdoc/>
    public ValueTask<bool> CollectNearbyPlayersAsync(ulong connectionId, float radius, List<ulong> output) =>
        _parts.Chat.CollectNearbyPlayersAsync(connectionId, radius, output);

    /// <inheritdoc/>
    public ValueTask<bool> TryChargeDiamondsAsync(ulong connectionId, long diamonds) => _parts.Chat.TryChargeDiamondsAsync(connectionId, diamonds);

    /// <inheritdoc/>
    public ValueTask<bool> TryChargeGoldAsync(ulong connectionId, long gold) => _parts.Chat.TryChargeGoldAsync(connectionId, gold);

    /// <inheritdoc cref="PartyRewards.TryReadPartyVitals"/>
    internal bool TryReadPartyVitals(ulong connectionId, out PartyVitalsSnapshot vitals) => _parts.PartyRewards.TryReadPartyVitals(connectionId, out vitals);

    // Survival.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSetRestingAsync(ulong connectionId, bool rest) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.SetResting, connectionId, rest ? (ushort)1 : (ushort)0);

    /// <inheritdoc cref="SurvivalService.TrySetResting"/>
    public OpStatus TrySetResting(ulong connectionId, bool rest) => _parts.Survival.TrySetResting(connectionId, rest);

    // Death and respawn.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRespawnAsync(ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.Respawn, connectionId, (ushort)mode);

    /// <inheritdoc cref="PlayerDeathService.TryRespawn"/>
    public OpStatus TryRespawn(ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary) => _parts.Death.TryRespawn(connectionId, mode);

    /// <inheritdoc cref="PlayerDeathService.IsPlayerDead"/>
    public bool IsPlayerDead(ulong connectionId) => _parts.Death.IsPlayerDead(connectionId);

    // Duels and bouts.

    /// <inheritdoc/>
    public IWorldDuelService Duels => _parts.Duels;

    internal DuelService DuelRules => _parts.Duels;

    /// <inheritdoc/>
    public bool IsDueling(ulong connectionId) => _parts.Players.TryGetByConnection(connectionId, out PlayerState? state) && state.Bout is not null;

    // Water (ADR-032 D10–D12): the read side for tests and tools. The rules live in OxygenService.

    /// <summary>Gets the water movement and oxygen rules the world runs on (<c>water.json</c>).</summary>
    internal WaterRules WaterRules
    {
        get
        {
            lock (_gate)
            {
                return _parts.ChunkWorld.WaterRules;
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
            if (_parts.Players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                oxygenSeconds = _parts.Oxygen.OxygenOf(state);
                swimState = state.SwimState;
                return true;
            }

            oxygenSeconds = 0f;
            swimState = SwimState.Walking;
            return false;
        }
    }

    // Creative mode.

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCreativeSpawnItemAsync(
        ulong connectionId,
        ushort itemId,
        ushort quantity,
        ushort targetSlot,
        CreativeInventoryOp operation) =>
        _parts.Commands.SubmitAsync(
            WorldCommandKind.CreativeSpawnItem,
            connectionId,
            arg0: itemId,
            arg1: targetSlot,
            arg2: quantity,
            arg3: (ushort)operation);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCreativeFlightAsync(ulong connectionId, bool isFlying) =>
        _parts.Commands.SubmitAsync(
            WorldCommandKind.CreativeFlight,
            connectionId,
            arg0: isFlying ? (ushort)1 : (ushort)0,
            arg1: 0,
            arg2: 0,
            arg3: 0);

    /// <inheritdoc/>
    public OpStatus EnforceSingleplayerGameModePolicy(bool allowCheats, GameMode defaultMode, GameMode? requestedMode = null) =>
        _parts.CreativeModes.EnforceSingleplayerPolicy(allowCheats, defaultMode, requestedMode);

    /// <inheritdoc cref="CreativeHand.TryDo"/>
    public OpStatus TryCreativeSpawnItem(
        ulong connectionId,
        ushort itemId,
        ushort quantity,
        ushort targetSlot,
        CreativeInventoryOp operation) =>
        _parts.CreativeHand.TryDo(connectionId, itemId, quantity, targetSlot, operation);

    /// <inheritdoc cref="CreativeFlight.TrySet"/>
    public OpStatus TrySetCreativeFlight(ulong connectionId, bool isFlying) => _parts.CreativeFlight.TrySet(connectionId, isFlying);

    internal bool IsInCreativeOrGodMode(ulong connectionId)
    {
        lock (_gate)
        {
            return _parts.Players.TryGetByConnection(connectionId, out PlayerState? state) && (state.IsCreative || state.IsGodMode);
        }
    }

    // Admin commands.

    /// <summary>Gets the world outbound sink so <see cref="WorldDirectory"/> can dispatch admin transfer packets outside locks.</summary>
    internal IWorldOutboundSink OutboundSink => _parts.OutboundSink;

    /// <inheritdoc/>
    public IReadOnlyList<string> WorldIds => _worldIds ??= [this.WorldId];

    /// <inheritdoc/>
    public ulong GetWorldSeed(ulong connectionId = 0UL) => this.WorldSeed;

    /// <inheritdoc/>
    public WorldEnvironmentSnapshot GetEnvironmentSnapshot(string? worldId = null) => _parts.Admin.GetEnvironmentSnapshot();

    /// <inheritdoc/>
    public bool TryGetPlayerContext(ulong connectionId, out string worldId, out int playerLevel) =>
        _parts.Admin.TryGetPlayerContext(connectionId, out worldId, out playerLevel);

    /// <inheritdoc/>
    public ValueTask<WorldAdminOutcome> SubmitAdminActionAsync(
        WorldAdminRequest request,
        string? worldId = null,
        CancellationToken ct = default) =>
        _parts.Admin.SubmitAdminActionAsync(request, worldId, ct);
}
