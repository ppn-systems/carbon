// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using System;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Inventory;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Economy.Enhancement;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    /// <inheritdoc/>
    public bool GetInventorySnapshot(ulong connectionId, List<(ushort SlotIndex, ItemSlot Slot)> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        output.Clear();

        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                return false;
            }

            ReadOnlySpan<ItemSlot> slots = state.Inventory.Slots;
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i].IsEmpty)
                {
                    output.Add(((ushort)i, slots[i]));
                }
            }

            return true;
        }
    }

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

    /// <summary>Updates the selected hotbar slot and harvest tier. Synchronous form used by the tick and tests; handlers use the matching <c>Submit*Async</c> (ADR-017).</summary>
    public OpStatus TrySelectHotbarSlot(ulong connectionId, byte slotIndex)
    {
        if (slotIndex >= PlayerInventoryLayout.HotbarCount)
        {
            return OpStatus.Invalid;
        }

        EquipmentLook look;
        ulong[]? recipients;
        PlayerStatsSnapshot statsSnap;
        CooldownEntry[]? cooldowns;

        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead)
            {
                return OpStatus.Forbidden;
            }

            byte tier = _inventory.ResolveHarvestTier(state.Inventory, slotIndex);
            state.Session = state.Session with { SelectedHotbarSlot = slotIndex, SelectedHarvestTier = tier };
            this.RecomputeDerivedStatsLocked(state);
            this.MarkCharacterDirtyLocked(state, inventoryChanged: false);
            statsSnap = this.BuildPlayerStatsSnapshotLocked(state, clearLevelUpPending: false);
            cooldowns = this.SnapshotImmediateCooldownsLocked(state);
            look = EquipmentLook.Of(state);
            recipients = this.CopyNearbyRecipientsLocked(state);
        }

        _outboundSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldowns);
        if (recipients is not null)
        {
            look.SendTo(_outboundSink, recipients);
        }

        return OpStatus.Ok;
    }

    /// <summary>Validates and executes a crafting recipe on the player's general bag storage. Synchronous form used by the tick and tests; handlers use the matching <c>Submit*Async</c> (ADR-017).</summary>
    public OpStatus TryCraftRecipe(ulong connectionId, ushort recipeId, ushort quantity)
    {
        if (recipeId == 0 || quantity == 0 || quantity > 64)
        {
            return OpStatus.Invalid;
        }

        PlayerStatsSnapshot statsSnap;
        CooldownEntry[]? cooldowns;
        (ushort SlotIndex, ItemSlot Slot)[] modifiedCopy;
        bool walletChanged;
        long gold;
        long diamonds;
        ulong walletSequence;
        lock (_gate)
        {
            if (!_itemRules.Recipes.TryGet(recipeId, out CraftingRecipe? recipe))
            {
                return OpStatus.NotFound;
            }

            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !_simulation.Entities.HasTransform(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            Vector2 playerPos = _simulation.Entities.GetTransform(state.Entity).Position;
            ulong sequenceBefore = state.Wallet.Sequence;
            OpStatus status = _inventory.Craft(state, recipe, quantity, playerPos, _mutationSlotScratch, out int crafted);
            if (status != OpStatus.Ok)
            {
                return status;
            }

            byte newTier = _inventory.ResolveHarvestTier(state.Inventory, state.Session.SelectedHotbarSlot);
            state.Session = state.Session with { SelectedHarvestTier = newTier };
            int craftTx = (int)MathF.Floor(playerPos.X / this.TileSize);
            int craftTy = (int)MathF.Floor(playerPos.Y / this.TileSize);
            float xpScale = RoomRoleClassifier.Classify(_chunkWorld.Buildings, craftTx, craftTy).Role == RoomRole.Workshop ? 1.25f : 1f;
            this.GrantExperienceLocked(state, (uint)MathF.Round(15 * crafted * xpScale), out _);
            this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
            statsSnap = this.BuildPlayerStatsSnapshotLocked(state, clearLevelUpPending: true);
            cooldowns = this.SnapshotImmediateCooldownsLocked(state);
            modifiedCopy = [.. _mutationSlotScratch];
            walletChanged = state.Wallet.Sequence != sequenceBefore;
            gold = state.Wallet.Gold;
            diamonds = state.Wallet.Diamonds;
            walletSequence = state.Wallet.Sequence;
        }

        this.SendSlotsOutbound(connectionId, modifiedCopy);
        _outboundSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldowns);
        if (walletChanged)
        {
            _outboundSink.SendWalletSync(connectionId, gold, diamonds, walletSequence);
        }

        return OpStatus.Ok;
    }

    /// <summary>Moves, swaps, merges or equips an inventory slot, enforcing armor slot constraints. Synchronous form used by the tick and tests; handlers use the matching <c>Submit*Async</c> (ADR-017).</summary>
    public OpStatus TryMoveInventorySlot(ulong connectionId, ushort fromSlot, ushort toSlot, ushort expectedItemId = 0) =>
        this.ExecuteSlotCommand(connectionId, new InventorySlotCommand(InventorySlotCommandKind.Move, fromSlot, toSlot, ExpectedItemId: expectedItemId));

    /// <summary>Moves part of a bag stack into another bag slot (ADR-020). Synchronous form used by the tick and tests.</summary>
    public OpStatus TrySplitInventorySlot(ulong connectionId, ushort fromSlot, ushort toSlot, ushort quantity, ushort expectedItemId = 0) =>
        this.ExecuteSlotCommand(connectionId, new InventorySlotCommand(InventorySlotCommandKind.Split, fromSlot, toSlot, quantity, expectedItemId));

    /// <summary>Merges and sorts the backpack on the server (ADR-020). Synchronous form used by the tick and tests.</summary>
    public OpStatus TrySortInventory(ulong connectionId) =>
        this.ExecuteSlotCommand(connectionId, new InventorySlotCommand(InventorySlotCommandKind.Sort, 0));

    /// <summary>Destroys items in a slot permanently (ADR-020). Synchronous form used by the tick and tests.</summary>
    public OpStatus TryDestroyInventoryItem(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId = 0) =>
        this.ExecuteSlotCommand(connectionId, new InventorySlotCommand(InventorySlotCommandKind.Destroy, slotIndex, Quantity: quantity, ExpectedItemId: expectedItemId));

    /// <summary>
    /// Runs one forge enhancement attempt (ADR-024): <see cref="OpStatus.Ok"/> with a packed
    /// <see cref="ForgeEnhancementReceipt"/> once it ran, or why nothing was spent. Called by the tick (ADR-017) and tests.
    /// </summary>
    public WorldMutationOutcome TryEnhanceInventoryItem(ulong connectionId, ushort slotIndex, ushort protectionItemId, uint deterministicRollSeed = 0U)
    {
        PlayerStatsSnapshot statsSnap;
        CooldownEntry[]? cooldowns;
        ForgeAttempt attempt;
        EquipmentLook look;
        ulong[]? recipients = null;
        (ushort SlotIndex, ItemSlot Slot)[] modifiedCopy;

        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !_simulation.Entities.HasTransform(state.Entity))
            {
                return new WorldMutationOutcome(OpStatus.Forbidden, 0U);
            }

            Vector2 playerPos = _simulation.Entities.GetTransform(state.Entity).Position;
            OpStatus status = _inventory.Upgrade(
                state, slotIndex, protectionItemId, playerPos, deterministicRollSeed, _players.ConnectionIds, _mutationSlotScratch, out attempt, out uint experience);
            if (status != OpStatus.Ok)
            {
                return new WorldMutationOutcome(status, 0U);
            }

            if (experience > 0U)
            {
                this.GrantExperienceLocked(state, experience, out _);
            }

            this.RecomputeDerivedStatsLocked(state);
            statsSnap = this.BuildPlayerStatsSnapshotLocked(state, clearLevelUpPending: true);
            cooldowns = this.SnapshotImmediateCooldownsLocked(state);
            look = EquipmentLook.Of(state);
            if (attempt.Outcome != EnhancementOutcome.NoChange && (slotIndex >= PlayerInventoryLayout.BagLimit || slotIndex == state.Session.SelectedHotbarSlot))
            {
                recipients = this.CopyNearbyRecipientsLocked(state);
            }

            this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
            modifiedCopy = [.. _mutationSlotScratch];
        }

        this.SendSlotsOutbound(connectionId, modifiedCopy);
        _outboundSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldowns);
        if (recipients is not null)
        {
            look.SendTo(_outboundSink, recipients);
        }

        return new WorldMutationOutcome(OpStatus.Ok, new ForgeEnhancementReceipt(attempt.Outcome, (ushort)attempt.ItemId, attempt.PreviousLevel, attempt.NewLevel, attempt.ProtectionConsumed).Pack());
    }

    /// <summary>Drops items from the slot onto the ground as loot. Synchronous form used by the tick and tests; handlers use the matching <c>Submit*Async</c> (ADR-017).</summary>
    public OpStatus TryDropInventoryItem(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId = 0) =>
        this.ExecuteSlotCommand(connectionId, new InventorySlotCommand(InventorySlotCommandKind.Drop, slotIndex, Quantity: quantity, ExpectedItemId: expectedItemId));

    /// <summary>
    /// Runs a slot command for the player and replicates it: the changed slots to the owner; stats when gear, the held
    /// slot, or a drop/destroy changed them; and the look to nearby players when gear or the held item changed.
    /// </summary>
    private OpStatus ExecuteSlotCommand(ulong connectionId, in InventorySlotCommand command)
    {
        PlayerStatsSnapshot? statsSnap = null;
        CooldownEntry[]? cooldowns = null;
        EquipmentLook look = default;
        ulong[]? recipients = null;
        (ushort SlotIndex, ItemSlot Slot)[] modifiedCopy;

        lock (_gate)
        {
            bool needsTransform = command.Kind == InventorySlotCommandKind.Drop;
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                (needsTransform && !_simulation.Entities.HasTransform(state.Entity)))
            {
                return OpStatus.Forbidden;
            }

            Vector2 playerPos = needsTransform ? _simulation.Entities.GetTransform(state.Entity).Position : Vector2.Zero;
            OpStatus status = _inventory.Execute(state, in command, playerPos, _mutationSlotScratch);
            if (status != OpStatus.Ok)
            {
                return status;
            }

            if (_mutationSlotScratch.Count == 0)
            {
                return OpStatus.Ok;
            }

            byte selected = state.Session.SelectedHotbarSlot;
            state.Session = state.Session with { SelectedHarvestTier = _inventory.ResolveHarvestTier(state.Inventory, selected) };
            bool gearChanged = InventoryService.TouchesGear(_mutationSlotScratch, selected);

            if (gearChanged || command.Kind is InventorySlotCommandKind.Drop or InventorySlotCommandKind.Destroy)
            {
                this.RecomputeDerivedStatsLocked(state);
                statsSnap = this.BuildPlayerStatsSnapshotLocked(state, clearLevelUpPending: false);
                cooldowns = this.SnapshotImmediateCooldownsLocked(state);
            }

            if (gearChanged)
            {
                look = EquipmentLook.Of(state);
                recipients = this.CopyNearbyRecipientsLocked(state);
            }

            this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
            modifiedCopy = [.. _mutationSlotScratch];
        }

        this.SendSlotsOutbound(connectionId, modifiedCopy);
        if (statsSnap.HasValue)
        {
            PlayerStatsSnapshot s = statsSnap.Value;
            _outboundSink.SendPlayerStatsSync(connectionId, in s, cooldowns);
        }

        if (recipients is not null)
        {
            look.SendTo(_outboundSink, recipients);
        }

        return OpStatus.Ok;
    }

    /// <inheritdoc/>
    public OpStatus EnqueuePickupLoot(ulong connectionId, ulong lootNetworkId)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead)
            {
                return OpStatus.Forbidden;
            }

            state.PendingPickupLootId = lootNetworkId;
            return OpStatus.Ok;
        }
    }

    private void SendSlotsOutbound(ulong connectionId, (ushort SlotIndex, ItemSlot Slot)[] slots)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            (ushort idx, ItemSlot slot) = slots[i];
            _outboundSink.SendInventorySlotChanged(
                connectionId,
                idx,
                slot.ItemId,
                slot.Quantity,
                slot.Durability,
                ItemEnhancementPolicy.GetUpgradeLevel(in slot),
                slot.FreshnessSeconds);
        }
    }

    private void SpawnGroundLootLocked(Vector2 worldPos, in ItemSlot item) => _groundLoot.Spawn(worldPos, in item);

    private void QueueLootVisualRefreshLocked(ulong lootNetId, Vector2 pos)
    {
        if (!_replication.TryBuildSpawnSnapshot(lootNetId, out EntitySpawnSnapshot updatedSnap))
        {
            return;
        }

        this.CollectNearbyConnectionsAroundWorldLocked(pos, _aoiRecipientsScratch);
        for (int i = 0; i < _aoiRecipientsScratch.Count; i++)
        {
            ulong recipient = _aoiRecipientsScratch[i];
            _outbound.Pending.Despawns.Add(new OutboundDespawn(recipient, lootNetId));
            _outbound.Pending.Spawns.Add(new OutboundSpawn(recipient, updatedSnap));
        }
    }

    /// <summary>Copies the connections near the player (for a reply sent after the lock), or <see langword="null"/> when none.</summary>
    private ulong[]? CopyNearbyRecipientsLocked(PlayerState state)
    {
        if (!_simulation.Entities.HasTransform(state.Entity))
        {
            return null;
        }

        this.CollectNearbyConnectionsAroundWorldLocked(_simulation.Entities.GetTransform(state.Entity).Position, _aoiRecipientsScratch);
        return _aoiRecipientsScratch.Count > 0 ? [.. _aoiRecipientsScratch] : null;
    }
}
