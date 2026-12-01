// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Buffers;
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
        Span<CooldownEntry> cooldownStack = stackalloc CooldownEntry[StackCooldownCap];
        CooldownEntry[]? cooldownRented = null;
        int cooldownCount = 0;
        Span<ulong> recipientStack = stackalloc ulong[StackRecipientCap];
        ulong[]? recipientRented = null;
        int recipientCount = 0;
        bool dispatchImmediate = false;

        try
        {
            lock (_gate)
            {
                if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead)
                {
                    return OpStatus.Forbidden;
                }

                byte tier = _inventory.ResolveHarvestTier(state.Inventory, slotIndex, state.Level);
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
                    statsSnap = this.BuildPlayerStatsSnapshotLocked(state, clearLevelUpPending: false);
                    cooldownCount = this.SnapshotCooldownsLocked(state, cooldownStack, out cooldownRented);
                    look = EquipmentLook.Of(state, _itemRules.Enchantments);
                    recipientCount = this.SnapshotNearbyRecipientsLocked(state, recipientStack, out recipientRented);
                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                ReadOnlySpan<CooldownEntry> cooldowns = cooldownRented is not null
                    ? cooldownRented.AsSpan(0, cooldownCount)
                    : cooldownStack[..cooldownCount];
                IPlayerStateSink playerSink = _outboundSink;
                playerSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldowns);

                if (recipientCount > 0)
                {
                    ReadOnlySpan<ulong> recipients = recipientRented is not null
                        ? recipientRented.AsSpan(0, recipientCount)
                        : recipientStack[..recipientCount];
                    look.SendTo(_outboundSink, recipients);
                }
            }

            return OpStatus.Ok;
        }
        finally
        {
            if (cooldownRented is not null)
            {
                ArrayPool<CooldownEntry>.Shared.Return(cooldownRented);
            }

            if (recipientRented is not null)
            {
                ArrayPool<ulong>.Shared.Return(recipientRented);
            }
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
        Span<CooldownEntry> cooldownStack = stackalloc CooldownEntry[StackCooldownCap];
        CooldownEntry[]? cooldownRented = null;
        int cooldownCount = 0;
        Span<(ushort SlotIndex, ItemSlot Slot)> slotStack = stackalloc (ushort, ItemSlot)[StackSlotCap];
        (ushort SlotIndex, ItemSlot Slot)[]? slotRented = null;
        int slotCount = 0;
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

                byte newTier = _inventory.ResolveHarvestTier(state.Inventory, state.Session.SelectedHotbarSlot, state.Level);
                if (state.Session.SelectedHarvestTier != newTier)
                {
                    state.Session = state.Session with { SelectedHarvestTier = newTier };
                }
                int craftTx = (int)MathF.Floor(playerPos.X / this.TileSize);
                int craftTy = (int)MathF.Floor(playerPos.Y / this.TileSize);
                float xpScale = RoomRoleClassifier.Classify(_chunkWorld.Buildings, craftTx, craftTy).Role == RoomRole.Workshop ? 1.25f : 1f;
                this.GrantExperienceLocked(state, (uint)MathF.Round(15 * crafted * xpScale), out _);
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
                    statsSnap = this.BuildPlayerStatsSnapshotLocked(state, clearLevelUpPending: true);
                    cooldownCount = this.SnapshotCooldownsLocked(state, cooldownStack, out cooldownRented);
                    slotCount = CopyScratch(_mutationSlotScratch, slotStack, out slotRented);
                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots = slotRented is not null
                    ? slotRented.AsSpan(0, slotCount)
                    : slotStack[..slotCount];
                SendSlotsOutbound(_outboundSink, connectionId, slots);

                ReadOnlySpan<CooldownEntry> cooldowns = cooldownRented is not null
                    ? cooldownRented.AsSpan(0, cooldownCount)
                    : cooldownStack[..cooldownCount];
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
            if (cooldownRented is not null)
            {
                ArrayPool<CooldownEntry>.Shared.Return(cooldownRented);
            }

            if (slotRented is not null)
            {
                ArrayPool<(ushort SlotIndex, ItemSlot Slot)>.Shared.Return(slotRented);
            }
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
        Span<CooldownEntry> cooldownStack = stackalloc CooldownEntry[StackCooldownCap];
        CooldownEntry[]? cooldownRented = null;
        int cooldownCount = 0;
        ForgeAttempt attempt;
        EquipmentLook look = default;
        Span<ulong> recipientStack = stackalloc ulong[StackRecipientCap];
        ulong[]? recipientRented = null;
        int recipientCount = 0;
        Span<ulong> announceStack = stackalloc ulong[StackRecipientCap];
        ulong[]? announceRented = null;
        int announceCount = 0;
        Span<(ushort SlotIndex, ItemSlot Slot)> slotStack = stackalloc (ushort, ItemSlot)[StackSlotCap];
        (ushort SlotIndex, ItemSlot Slot)[]? slotRented = null;
        int slotCount = 0;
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

                if (experience > 0U)
                {
                    this.GrantExperienceLocked(state, experience, out _);
                }

                this.RecomputeDerivedStatsLocked(state);
                this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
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
                    statsSnap = this.BuildPlayerStatsSnapshotLocked(state, clearLevelUpPending: true);
                    cooldownCount = this.SnapshotCooldownsLocked(state, cooldownStack, out cooldownRented);
                    look = EquipmentLook.Of(state, _itemRules.Enchantments);
                    if (equipmentVisible)
                    {
                        recipientCount = this.SnapshotNearbyRecipientsLocked(state, recipientStack, out recipientRented);
                    }

                    if (announce)
                    {
                        playerName = state.SourceCharacter.Name;
                        announceCount = this.SnapshotAllConnectionsLocked(announceStack, out announceRented);
                    }

                    slotCount = CopyScratch(_mutationSlotScratch, slotStack, out slotRented);
                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots = slotRented is not null
                    ? slotRented.AsSpan(0, slotCount)
                    : slotStack[..slotCount];
                SendSlotsOutbound(_outboundSink, connectionId, slots);

                ReadOnlySpan<CooldownEntry> cooldowns = cooldownRented is not null
                    ? cooldownRented.AsSpan(0, cooldownCount)
                    : cooldownStack[..cooldownCount];
                IPlayerStateSink playerSink = _outboundSink;
                playerSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldowns);

                if (recipientCount > 0)
                {
                    ReadOnlySpan<ulong> recipients = recipientRented is not null
                        ? recipientRented.AsSpan(0, recipientCount)
                        : recipientStack[..recipientCount];
                    look.SendTo(_outboundSink, recipients);
                }

                if (walletChanged)
                {
                    ICommerceOutboundSink commerceSink = _outboundSink;
                    commerceSink.SendWalletSync(connectionId, gold, diamonds, walletSequence);
                }

                if (announce && announceCount > 0)
                {
                    ReadOnlySpan<ulong> announceRecipients = announceRented is not null
                        ? announceRented.AsSpan(0, announceCount)
                        : announceStack[..announceCount];
                    ICommerceOutboundSink commerceSink = _outboundSink;
                    commerceSink.SendEnhancementAnnouncement(announceRecipients, playerName, (ushort)attempt.ItemId, attempt.Outcome, announceLevel);
                }
            }

            return new WorldMutationOutcome(OpStatus.Ok, new ForgeEnhancementReceipt(attempt.Outcome, (ushort)attempt.ItemId, attempt.PreviousLevel, attempt.NewLevel, attempt.ProtectionConsumed).Pack());
        }
        finally
        {
            if (cooldownRented is not null)
            {
                ArrayPool<CooldownEntry>.Shared.Return(cooldownRented);
            }

            if (recipientRented is not null)
            {
                ArrayPool<ulong>.Shared.Return(recipientRented);
            }

            if (announceRented is not null)
            {
                ArrayPool<ulong>.Shared.Return(announceRented);
            }

            if (slotRented is not null)
            {
                ArrayPool<(ushort SlotIndex, ItemSlot Slot)>.Shared.Return(slotRented);
            }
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
        PlayerStatsSnapshot statsSnap = default;
        bool hasStats = false;
        Span<CooldownEntry> cooldownStack = stackalloc CooldownEntry[StackCooldownCap];
        CooldownEntry[]? cooldownRented = null;
        int cooldownCount = 0;
        EquipmentLook look = default;
        Span<ulong> recipientStack = stackalloc ulong[StackRecipientCap];
        ulong[]? recipientRented = null;
        int recipientCount = 0;
        Span<(ushort SlotIndex, ItemSlot Slot)> slotStack = stackalloc (ushort, ItemSlot)[StackSlotCap];
        (ushort SlotIndex, ItemSlot Slot)[]? slotRented = null;
        int slotCount = 0;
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
                byte newTier = _inventory.ResolveHarvestTier(state.Inventory, selected, state.Level);
                if (state.Session.SelectedHarvestTier != newTier)
                {
                    state.Session = state.Session with { SelectedHarvestTier = newTier };
                }
                bool gearChanged = InventoryService.TouchesGear(_mutationSlotScratch, selected);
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
                        statsSnap = this.BuildPlayerStatsSnapshotLocked(state, clearLevelUpPending: false);
                        cooldownCount = this.SnapshotCooldownsLocked(state, cooldownStack, out cooldownRented);
                        hasStats = true;
                    }

                    if (gearChanged)
                    {
                        look = EquipmentLook.Of(state, _itemRules.Enchantments);
                        recipientCount = this.SnapshotNearbyRecipientsLocked(state, recipientStack, out recipientRented);
                    }

                    slotCount = CopyScratch(_mutationSlotScratch, slotStack, out slotRented);
                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots = slotRented is not null
                    ? slotRented.AsSpan(0, slotCount)
                    : slotStack[..slotCount];
                SendSlotsOutbound(_outboundSink, connectionId, slots);

                if (hasStats)
                {
                    ReadOnlySpan<CooldownEntry> cooldowns = cooldownRented is not null
                        ? cooldownRented.AsSpan(0, cooldownCount)
                        : cooldownStack[..cooldownCount];
                    IPlayerStateSink playerSink = _outboundSink;
                    playerSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldowns);
                }

                if (recipientCount > 0)
                {
                    ReadOnlySpan<ulong> recipients = recipientRented is not null
                        ? recipientRented.AsSpan(0, recipientCount)
                        : recipientStack[..recipientCount];
                    look.SendTo(_outboundSink, recipients);
                }
            }

            return OpStatus.Ok;
        }
        finally
        {
            if (cooldownRented is not null)
            {
                ArrayPool<CooldownEntry>.Shared.Return(cooldownRented);
            }

            if (recipientRented is not null)
            {
                ArrayPool<ulong>.Shared.Return(recipientRented);
            }

            if (slotRented is not null)
            {
                ArrayPool<(ushort SlotIndex, ItemSlot Slot)>.Shared.Return(slotRented);
            }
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
                slot.Enchantments.AppliedCount);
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
    private int SnapshotNearbyRecipientsLocked(PlayerState state, Span<ulong> stackBuffer, out ulong[]? rented)
    {
        if (!_simulation.Entities.HasTransform(state.Entity))
        {
            rented = null;
            return 0;
        }

        this.CollectNearbyConnectionsAroundWorldLocked(_simulation.Entities.GetTransform(state.Entity).Position, _aoiRecipientsScratch);
        return CopyScratch(_aoiRecipientsScratch, stackBuffer, out rented);
    }

    private int SnapshotAllConnectionsLocked(Span<ulong> stackBuffer, out ulong[]? rented)
    {
        _aoiRecipientsScratch.Clear();
        foreach (ulong connection in _players.ConnectionIds)
        {
            _aoiRecipientsScratch.Add(connection);
        }

        return CopyScratch(_aoiRecipientsScratch, stackBuffer, out rented);
    }
}
