// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;
using Carbon.Abstractions.World.Commerce;

namespace Carbon.Abstractions.World;

/// <summary>
/// Role-segregated player inventory, hotbar, crafting, forge enhancement, and drop port (ISP).
/// </summary>
public interface IWorldInventoryService
{
    /// <summary>Copies occupied inventory slots for the session bound to <paramref name="connectionId"/>.</summary>
    bool TryGetInventorySnapshot(ulong connectionId, List<(ushort SlotIndex, ItemSlot Slot)> output);

    /// <summary>Queues updating the selected hotbar slot and harvest tier; completes after the next tick (ADR-017).</summary>
    ValueTask<WorldMutationOutcome> SubmitSelectHotbarSlotAsync(ulong connectionId, byte slotIndex);

    /// <summary>Queues a crafting recipe on the player's general bag storage; completes after the next tick (ADR-017).</summary>
    ValueTask<WorldMutationOutcome> SubmitCraftRecipeAsync(ulong connectionId, ushort recipeId, ushort quantity);

    /// <summary>
    /// Queues moving, swapping, merging or equipping an inventory slot (<c>0..41</c>), enforcing armor and accessory slot
    /// constraints (<c>36..41</c>); completes after the next tick (ADR-017). A non-zero <paramref name="expectedItemId"/>
    /// that no longer matches the source slot is <c>Conflict</c> (ADR-020 D2).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitMoveInventorySlotAsync(ulong connectionId, ushort fromSlot, ushort toSlot, ushort expectedItemId);

    /// <summary>
    /// Queues moving <paramref name="quantity"/> units of a bag stack into an empty bag slot or onto a matching stack
    /// (ADR-020); completes after the next tick.
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitSplitInventorySlotAsync(ulong connectionId, ushort fromSlot, ushort toSlot, ushort quantity, ushort expectedItemId);

    /// <summary>Queues merging and sorting the backpack (<c>9..35</c>) (ADR-020); completes after the next tick.</summary>
    ValueTask<WorldMutationOutcome> SubmitSortInventoryAsync(ulong connectionId);

    /// <summary>Queues destroying items in <paramref name="slotIndex"/> permanently (ADR-020); completes after the next tick.</summary>
    ValueTask<WorldMutationOutcome> SubmitDestroyInventoryItemAsync(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId);

    /// <summary>
    /// Queues a Creative Mode catalog spawn, direct slot set, or backpack clear (ADR-078); rejected with
    /// <see cref="Carbon.Contracts.Common.OpStatus.Forbidden"/> unless the player is in Creative Mode.
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitCreativeSpawnItemAsync(
        ulong connectionId,
        ushort itemId,
        ushort quantity,
        ushort targetSlot,
        Carbon.Contracts.Items.CreativeInventoryOp operation) =>
        ValueTask.FromResult(new WorldMutationOutcome(OpStatus.Forbidden, 0));

    /// <summary>
    /// Queues enhancing the weapon, tool or armor piece in <paramref name="slotIndex"/> (<c>+0..+10</c>); completes after
    /// the next tick (ADR-017), spending the protection scroll <paramref name="protectionItemId"/> when non-zero. On
    /// <see cref="Carbon.Contracts.Common.OpStatus.Ok"/> the revision is a packed <see cref="ForgeEnhancementReceipt"/> (ADR-024).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitUpgradeInventoryItemAsync(ulong connectionId, ushort slotIndex, ushort protectionItemId = 0);

    /// <summary>
    /// Queues dropping items from <paramref name="slotIndex"/> onto the ground as loot; completes after the next tick
    /// (ADR-017).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitDropInventoryItemAsync(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId);

    /// <summary>
    /// Queues repairing ONE item (ADR-028): <paramref name="steps"/> steps of the item in <paramref name="slotIndex"/>
    /// at <paramref name="venue"/>, for the materials and fee in <c>repair.json</c>. Completes after the next tick
    /// (ADR-017) with a packed <see cref="RepairReceipt"/> in <see cref="WorldMutationOutcome.Revision"/>.
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitRepairItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue);

    /// <summary>
    /// Queues one Enchanting panel action at a forge (ADR-052): <paramref name="action"/> on the item in
    /// <paramref name="slotIndex"/> with the scroll <paramref name="scrollItemId"/> (and line <paramref name="lineIndex"/>
    /// for a cleanse or reroll). Completes after the next tick (ADR-017) with a packed <see cref="EnchantReceipt"/> in
    /// <see cref="WorldMutationOutcome.Revision"/>.
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitEnchantItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex);

    /// <summary>
    /// Queues one socket action at a forge (ADR-093, ADR-099). Completes after the next tick (ADR-017).
    /// </summary>
    ValueTask<WorldMutationOutcome> SubmitSocketItemAsync(ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex);

    /// <summary>
    /// Queues spinning the Fortune Teller's Lucky Wheel (<c>1x</c> or <c>10x</c>; ADR-082) near <paramref name="npcNetworkId"/>;
    /// completes after the next tick (ADR-017) with the server-rolled wedge indices.
    /// </summary>
    ValueTask<LuckyWheelSpinReceipt> SubmitLuckyWheelSpinAsync(ulong connectionId, ulong npcNetworkId, byte spinCount) =>
        ValueTask.FromResult(LuckyWheelSpinReceipt.Refused(OpStatus.Invalid, Carbon.Contracts.Items.LuckyWheelError.InvalidRequest));

    /// <summary>
    /// Queries, opens, answers or leaves a rift offer or run (ADR-106) next to the Rift Keeper
    /// <paramref name="npcNetworkId"/>.
    /// </summary>
    ValueTask<Snapshots.RiftStatusSnapshot> SubmitRiftCommandAsync(ulong connectionId, Carbon.Contracts.Items.RiftAction action, ulong npcNetworkId, byte tier) =>
        ValueTask.FromResult(Snapshots.RiftStatusSnapshot.Refused(OpStatus.Invalid, Carbon.Contracts.Items.RiftError.InvalidRequest));

    /// <summary>
    /// Queries, enters, leaves or claims from the challenge tower (ADR-095) next to <paramref name="npcNetworkId"/>.
    /// Entering moves the player to the tower world; leaving moves them back on the next tick.
    /// </summary>
    ValueTask<Snapshots.TowerStatusSnapshot> SubmitTowerCommandAsync(ulong connectionId, Carbon.Contracts.Items.TowerAction action, ulong npcNetworkId, byte floor) =>
        ValueTask.FromResult(Snapshots.TowerStatusSnapshot.Refused(OpStatus.Invalid, Carbon.Contracts.Items.TowerError.InvalidRequest));

    /// <summary>Gets trading with village traders (ADR-025).</summary>
    IWorldTradeService Trade { get; }

    /// <summary>Gets furnace smelting (ADR-053).</summary>
    IWorldSmeltingService Smelting { get; }

    /// <summary>Gets storage chests (ADR-072).</summary>
    IWorldStorageService Storage { get; }

    /// <summary>Gets player-to-player trade (ADR-059).</summary>
    IWorldPlayerTradeService PlayerTrade { get; }

    /// <summary>Gets daily bounty board contracts (ADR-077).</summary>
    IWorldBountyService Bounties { get; }

    /// <summary>Queues trading season tokens for an item at the event keeper (ADR-109).</summary>
    ValueTask<WorldMutationOutcome> SubmitSeasonExchangeAsync(ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity);

    /// <summary>Queues an administrator's event switch (ADR-109 D6); <see langword="null"/> follows the calendar again.</summary>
    ValueTask<WorldMutationOutcome> SubmitSeasonSwitchAsync(ulong connectionId, Carbon.Contracts.Common.SeasonKind? season);

    /// <summary>Queues a treasure dig or giving the hunt up (ADR-088).</summary>
    ValueTask<WorldMutationOutcome> SubmitTreasureActionAsync(ulong connectionId, Carbon.Contracts.Items.TreasureAction action);

    /// <summary>Queues a cast of the held rod at a water tile for the next tick (ADR-083).</summary>
    ValueTask<WorldMutationOutcome> SubmitFishingCastAsync(ulong connectionId, int tileX, int tileY);

    /// <summary>Queues a reel of the running cast for the next tick (ADR-083).</summary>
    ValueTask<WorldMutationOutcome> SubmitFishingReelAsync(ulong connectionId);

    /// <summary>Queues accepting the current quest (ADR-107).</summary>
    ValueTask<WorldMutationOutcome> SubmitQuestAcceptAsync(ulong connectionId);

    /// <summary>Queues turning the accepted quest in; <paramref name="npcNetworkId"/> is the NPC talked to, or 0.</summary>
    ValueTask<WorldMutationOutcome> SubmitQuestTurnInAsync(ulong connectionId, ulong npcNetworkId);

    /// <summary>Queues showing or hiding the quest tracker.</summary>
    ValueTask<WorldMutationOutcome> SubmitQuestTrackAsync(ulong connectionId, bool tracked);

    /// <summary>Queues passing over the current quest, when it needs other players (ADR-121 D3).</summary>
    ValueTask<WorldMutationOutcome> SubmitQuestSkipAsync(ulong connectionId);
}
