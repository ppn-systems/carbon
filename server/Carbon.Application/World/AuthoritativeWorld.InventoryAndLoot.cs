// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Quests;
using Carbon.Contracts.Items;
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
using Carbon.Items.Enhancement;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Commerce;
using Carbon.Maps.Building.Rooms;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    /// <inheritdoc/>
    public bool TryGetInventorySnapshot(ulong connectionId, List<(ushort SlotIndex, ItemSlot Slot)> output)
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

        EquipmentLook look = default;
        PlayerStatsSnapshot statsSnap = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[StackCooldownCap]);
        PostLockBuffer<ulong> recipientBuffer = new(stackalloc ulong[StackRecipientCap]);
        bool dispatchImmediate = false;

        try
        {
            lock (_gate)
            {
                if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead)
                {
                    return OpStatus.Forbidden;
                }

                if (state.Session.SelectedHotbarSlot != slotIndex)
                {
                    this.EndFishingLocked(state, FishingPhase.Cancelled);
                }

                byte tier = _inventory.ResolveHarvestTier(state.Inventory, slotIndex, ushort.MaxValue);
                if (state.Session.SelectedHotbarSlot != slotIndex || state.Session.SelectedHarvestTier != tier)
                {
                    state.Session = state.Session with { SelectedHotbarSlot = slotIndex, SelectedHarvestTier = tier };
                }
                this.RecomputeDerivedStatsLocked(state);
                this.MarkCharacterDirtyLocked(state, inventoryChanged: false);

                if (_isTickDraining)
                {
                    this.EnqueueStatsSyncLocked(state, leveledUp: false);
                    if (_simulation.Entities.HasTransform(state.Entity))
                    {
                        this.EnqueueEquipmentBroadcastLocked(state, _simulation.Entities.GetTransform(state.Entity).Position);
                    }
                }
                else
                {
                    statsSnap = _statsSnapshots.Build(state, clearLevelUpPending: false);
                    this.SnapshotCooldownsLocked(state, ref cooldownBuffer);
                    look = EquipmentLook.Of(state, _itemRules.Enchantments);
                    this.SnapshotNearbyRecipientsLocked(state, ref recipientBuffer);
                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                ReadOnlySpan<CooldownEntry> cooldowns = cooldownBuffer.Items;
                IPlayerStateSink playerSink = _outboundSink;
                playerSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldowns);

                if (recipientBuffer.Count > 0)
                {
                    ReadOnlySpan<ulong> recipients = recipientBuffer.Items;
                    look.SendTo(_outboundSink, recipients);
                }
            }

            return OpStatus.Ok;
        }
        finally
        {
            cooldownBuffer.Dispose();
            recipientBuffer.Dispose();
        }
    }

    /// <summary>Validates and executes a crafting recipe on the player's general bag storage. Synchronous form used by the tick and tests; handlers use the matching <c>Submit*Async</c> (ADR-017).</summary>
    public OpStatus TryCraftRecipe(ulong connectionId, ushort recipeId, ushort quantity)
    {
        if (recipeId == 0 || quantity == 0 || quantity > 64)
        {
            return OpStatus.Invalid;
        }

        PlayerStatsSnapshot statsSnap = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[StackCooldownCap]);
        PostLockBuffer<(ushort SlotIndex, ItemSlot Slot)> slotBuffer = new(stackalloc (ushort, ItemSlot)[StackSlotCap]);
        bool walletChanged = false;
        long gold = 0L;
        long diamonds = 0L;
        ulong walletSequence = 0UL;
        bool dispatchImmediate = false;

        try
        {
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

                byte newTier = _inventory.ResolveHarvestTier(state.Inventory, state.Session.SelectedHotbarSlot, ushort.MaxValue);
                if (state.Session.SelectedHarvestTier != newTier)
                {
                    state.Session = state.Session with { SelectedHarvestTier = newTier };
                }
                int craftTx = (int)MathF.Floor(playerPos.X / this.TileSize);
                int craftTy = (int)MathF.Floor(playerPos.Y / this.TileSize);
                float xpScale = RoomRoleClassifier.Classify(_chunkWorld.Buildings, craftTx, craftTy).Role == RoomRole.Workshop ? 1.25f : 1f;
                this.GrantPowerAndPotentialLocked(state, (ulong)Math.Round(15 * crafted * xpScale));
                _codex.RecordItemDiscoveredLocked(state, recipe.Output.ItemId);
                this.OnAchievementDeedLocked(state, AchievementDeed.ItemCrafted, recipe.Output.ItemId, (uint)Math.Max(0, crafted));
                this.OnPlayerDeedLocked(state, PlayerDeed.Craft, recipe.Output.ItemId, crafted * recipe.Output.Quantity);
                this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
                walletChanged = state.Wallet.Sequence != sequenceBefore;
                gold = state.Wallet.Gold;
                diamonds = state.Wallet.Diamonds;
                walletSequence = state.Wallet.Sequence;

                if (_isTickDraining)
                {
                    this.StageMutationSlotsLocked(connectionId);
                    this.EnqueueStatsSyncLocked(state, leveledUp: state.HasLeveledUpPending);
                    if (walletChanged)
                    {
                        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, gold, diamonds, walletSequence));
                    }
                }
                else
                {
                    statsSnap = _statsSnapshots.Build(state, clearLevelUpPending: true);
                    this.SnapshotCooldownsLocked(state, ref cooldownBuffer);
                    slotBuffer.CopyFrom(_mutationSlotScratch);
                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots = slotBuffer.Items;
                SendSlotsOutbound(_outboundSink, connectionId, slots);

                ReadOnlySpan<CooldownEntry> cooldowns = cooldownBuffer.Items;
                IPlayerStateSink playerSink = _outboundSink;
                playerSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldowns);

                if (walletChanged)
                {
                    ICommerceOutboundSink commerceSink = _outboundSink;
                    commerceSink.SendWalletSync(connectionId, gold, diamonds, walletSequence);
                }
            }

            return OpStatus.Ok;
        }
        finally
        {
            cooldownBuffer.Dispose();
            slotBuffer.Dispose();
        }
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
        PlayerStatsSnapshot statsSnap = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[StackCooldownCap]);
        ForgeAttempt attempt;
        EquipmentLook look = default;
        PostLockBuffer<ulong> recipientBuffer = new(stackalloc ulong[StackRecipientCap]);
        PostLockBuffer<ulong> announceBuffer = new(stackalloc ulong[StackRecipientCap]);
        PostLockBuffer<(ushort SlotIndex, ItemSlot Slot)> slotBuffer = new(stackalloc (ushort, ItemSlot)[StackSlotCap]);
        bool walletChanged = false;
        long gold = 0L;
        long diamonds = 0L;
        ulong walletSequence = 0UL;
        bool announce = false;
        string playerName = string.Empty;
        byte announceLevel = 0;
        bool dispatchImmediate = false;

        try
        {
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
                    state, slotIndex, protectionItemId, playerPos, deterministicRollSeed, _mutationSlotScratch, out attempt, out uint experience);
                if (status != OpStatus.Ok)
                {
                    return new WorldMutationOutcome(status, 0U);
                }

                if (attempt.Outcome == EnhancementOutcome.Success)
                {
                    this.OnAchievementDeedLocked(state, AchievementDeed.ItemEnhanced, attempt.ItemId);
                }

                if (experience > 0U)
                {
                    this.GrantPowerAndPotentialLocked(state, experience);
                }

                this.RecomputeDerivedStatsLocked(state);
                this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
                if (attempt.Outcome == EnhancementOutcome.Success)
                {
                    this.OnPlayerDeedLocked(state, PlayerDeed.Enhance, 0U);
                }

                bool equipmentVisible = attempt.Outcome != EnhancementOutcome.NoChange &&
                    (slotIndex >= PlayerInventoryLayout.BagLimit || slotIndex == state.Session.SelectedHotbarSlot);
                walletChanged = attempt.GoldSpent > 0L;
                gold = state.Wallet.Gold;
                diamonds = state.Wallet.Diamonds;
                walletSequence = state.Wallet.Sequence;
                announce = _itemRules.Enhancement.IsAnnounced(attempt.Outcome, attempt.NewLevel);
                announceLevel = attempt.IsDestroyed ? attempt.PreviousLevel : attempt.NewLevel;

                if (_isTickDraining)
                {
                    this.StageMutationSlotsLocked(connectionId);
                    this.EnqueueStatsSyncLocked(state, leveledUp: state.HasLeveledUpPending);
                    if (equipmentVisible)
                    {
                        this.EnqueueEquipmentBroadcastLocked(state, playerPos);
                    }

                    if (walletChanged)
                    {
                        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, gold, diamonds, walletSequence));
                    }

                    if (announce)
                    {
                        int offset = _outbound.Pending.Recipients.Count;
                        foreach (ulong connection in _players.ConnectionIds)
                        {
                            _outbound.Pending.Recipients.Add(connection);
                        }

                        _outbound.Pending.EnhancementAnnouncements.Add(new OutboundEnhancementAnnouncement(
                            offset, _outbound.Pending.Recipients.Count - offset, state.SourceCharacter.Name, (ushort)attempt.ItemId, attempt.Outcome, announceLevel));
                    }
                }
                else
                {
                    statsSnap = _statsSnapshots.Build(state, clearLevelUpPending: true);
                    this.SnapshotCooldownsLocked(state, ref cooldownBuffer);
                    look = EquipmentLook.Of(state, _itemRules.Enchantments);
                    if (equipmentVisible)
                    {
                        this.SnapshotNearbyRecipientsLocked(state, ref recipientBuffer);
                    }

                    if (announce)
                    {
                        playerName = state.SourceCharacter.Name;
                        this.SnapshotAllConnectionsLocked(ref announceBuffer);
                    }

                    slotBuffer.CopyFrom(_mutationSlotScratch);
                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots = slotBuffer.Items;
                SendSlotsOutbound(_outboundSink, connectionId, slots);

                ReadOnlySpan<CooldownEntry> cooldowns = cooldownBuffer.Items;
                IPlayerStateSink playerSink = _outboundSink;
                playerSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldowns);

                if (recipientBuffer.Count > 0)
                {
                    ReadOnlySpan<ulong> recipients = recipientBuffer.Items;
                    look.SendTo(_outboundSink, recipients);
                }

                if (walletChanged)
                {
                    ICommerceOutboundSink commerceSink = _outboundSink;
                    commerceSink.SendWalletSync(connectionId, gold, diamonds, walletSequence);
                }

                if (announce && announceBuffer.Count > 0)
                {
                    ReadOnlySpan<ulong> announceRecipients = announceBuffer.Items;
                    ICommerceOutboundSink commerceSink = _outboundSink;
                    commerceSink.SendEnhancementAnnouncement(announceRecipients, playerName, (ushort)attempt.ItemId, attempt.Outcome, announceLevel);
                }
            }

            return new WorldMutationOutcome(OpStatus.Ok, new ForgeEnhancementReceipt(attempt.Outcome, (ushort)attempt.ItemId, attempt.PreviousLevel, attempt.NewLevel, attempt.ProtectionConsumed).Pack());
        }
        finally
        {
            cooldownBuffer.Dispose();
            recipientBuffer.Dispose();
            announceBuffer.Dispose();
            slotBuffer.Dispose();
        }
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
        // ADR-095: what is dropped in an arena would be swept away with it.
        if (command.Kind == InventorySlotCommandKind.Drop && this.IsTowerWorld)
        {
            return OpStatus.Forbidden;
        }

        PlayerStatsSnapshot statsSnap = default;
        bool hasStats = false;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[StackCooldownCap]);
        EquipmentLook look = default;
        PostLockBuffer<ulong> recipientBuffer = new(stackalloc ulong[StackRecipientCap]);
        PostLockBuffer<(ushort SlotIndex, ItemSlot Slot)> slotBuffer = new(stackalloc (ushort, ItemSlot)[StackSlotCap]);
        bool dispatchImmediate = false;

        try
        {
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
                byte newTier = _inventory.ResolveHarvestTier(state.Inventory, selected, ushort.MaxValue);
                if (state.Session.SelectedHarvestTier != newTier)
                {
                    state.Session = state.Session with { SelectedHarvestTier = newTier };
                }
                bool gearChanged = InventorySlotRules.TouchesGear(_mutationSlotScratch, selected);
                bool statsChanged = gearChanged || command.Kind is InventorySlotCommandKind.Drop or InventorySlotCommandKind.Destroy;

                if (statsChanged)
                {
                    this.RecomputeDerivedStatsLocked(state);
                }

                this.MarkCharacterDirtyLocked(state, inventoryChanged: true);

                if (_isTickDraining)
                {
                    this.StageMutationSlotsLocked(connectionId);
                    if (statsChanged)
                    {
                        this.EnqueueStatsSyncLocked(state, leveledUp: false);
                    }

                    if (gearChanged && _simulation.Entities.HasTransform(state.Entity))
                    {
                        this.EnqueueEquipmentBroadcastLocked(state, _simulation.Entities.GetTransform(state.Entity).Position);
                    }
                }
                else
                {
                    if (statsChanged)
                    {
                        statsSnap = _statsSnapshots.Build(state, clearLevelUpPending: false);
                        this.SnapshotCooldownsLocked(state, ref cooldownBuffer);
                        hasStats = true;
                    }

                    if (gearChanged)
                    {
                        look = EquipmentLook.Of(state, _itemRules.Enchantments);
                        this.SnapshotNearbyRecipientsLocked(state, ref recipientBuffer);
                    }

                    slotBuffer.CopyFrom(_mutationSlotScratch);
                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots = slotBuffer.Items;
                SendSlotsOutbound(_outboundSink, connectionId, slots);

                if (hasStats)
                {
                    ReadOnlySpan<CooldownEntry> cooldowns = cooldownBuffer.Items;
                    IPlayerStateSink playerSink = _outboundSink;
                    playerSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldowns);
                }

                if (recipientBuffer.Count > 0)
                {
                    ReadOnlySpan<ulong> recipients = recipientBuffer.Items;
                    look.SendTo(_outboundSink, recipients);
                }
            }

            return OpStatus.Ok;
        }
        finally
        {
            cooldownBuffer.Dispose();
            recipientBuffer.Dispose();
            slotBuffer.Dispose();
        }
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

    private void StageMutationSlotsLocked(ulong connectionId)
    {
        for (int i = 0; i < _mutationSlotScratch.Count; i++)
        {
            (ushort idx, ItemSlot slot) = _mutationSlotScratch[i];
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, idx, slot));
        }
    }

    private static void SendSlotsOutbound(IPlayerStateSink sink, ulong connectionId, ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            (ushort idx, ItemSlot slot) = slots[i];
            sink.SendInventorySlotChanged(
                connectionId,
                idx,
                slot.ItemId,
                slot.Quantity,
                slot.Durability,
                ItemEnhancementPolicy.GetUpgradeLevel(in slot),
                slot.FreshnessSeconds,
                slot.Enchantments.PackedLines,
                slot.Enchantments.AppliedCount,
                slot.Sockets.Packed);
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

    /// <summary>Copies the connections near the player into a stack or pooled buffer (zero steady-state allocation).</summary>
    private void SnapshotNearbyRecipientsLocked(PlayerState state, ref PostLockBuffer<ulong> buffer)
    {
        if (!_simulation.Entities.HasTransform(state.Entity))
        {
            buffer.Dispose();
            return;
        }

        this.CollectNearbyConnectionsAroundWorldLocked(_simulation.Entities.GetTransform(state.Entity).Position, _aoiRecipientsScratch);
        buffer.CopyFrom(_aoiRecipientsScratch);
    }

    private void SnapshotAllConnectionsLocked(ref PostLockBuffer<ulong> buffer)
    {
        _aoiRecipientsScratch.Clear();
        foreach (ulong connection in _players.ConnectionIds)
        {
            _aoiRecipientsScratch.Add(connection);
        }

        buffer.CopyFrom(_aoiRecipientsScratch);
    }
}
