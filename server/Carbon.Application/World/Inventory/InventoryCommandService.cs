// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Deeds;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Storage;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Simulation.World;
using Carbon.Application.World.Codex;
using Carbon.Items.Crafting;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Streaming;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Fishing;

namespace Carbon.Application.World.Inventory;

/// <summary>The player's own inventory commands: the hotbar, crafting, and moving, splitting, sorting, destroying and dropping slots. The slot rules are in <see cref="InventoryService"/>.</summary>
internal sealed class InventoryCommandService
{
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _slotScratch = new(8);

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly InventoryService _inventory;
    private readonly PlayerUpdateReplicator _updates;
    private readonly AreaOfInterest _area;
    private readonly OutboundTickBuffer _outbound;
    private readonly IWorldOutboundSink _sink;
    private readonly WorldTables _tables;
    private readonly CharacterProgressionService _progression;
    private readonly ICharacterChanges _changes;
    private readonly IWorldClock _clock;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly CodexDiscoveries _codex;
    private readonly PowerAwardService _power;
    private readonly PlayerDeeds _deeds;
    private readonly FishingLines _fishingLines;
    private readonly float _tileSize;
    private readonly bool _isArena;
    private readonly ChestService _storage;

    /// <summary>Initializes a new instance of the <see cref="InventoryCommandService"/> class.</summary>
    public InventoryCommandService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        InventoryService inventory,
        PlayerUpdateReplicator updates,
        AreaOfInterest area,
        OutboundTickBuffer outbound,
        IWorldOutboundSink sink,
        WorldTables tables,
        CharacterProgressionService progression,
        ICharacterChanges changes,
        IWorldClock clock,
        ChunkWorld2D chunkWorld,
        CodexDiscoveries codex,
        PowerAwardService power,
        PlayerDeeds deeds,
        FishingLines fishingLines,
        float tileSize,
        bool isArena,
        ChestService storage)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _inventory = inventory;
        _updates = updates;
        _area = area;
        _outbound = outbound;
        _sink = sink;
        _tables = tables;
        _progression = progression;
        _changes = changes;
        _clock = clock;
        _chunkWorld = chunkWorld;
        _codex = codex;
        _power = power;
        _deeds = deeds;
        _fishingLines = fishingLines;
        _tileSize = tileSize;
        _isArena = isArena;
        _storage = storage;
    }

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

    /// <summary>Updates the selected hotbar slot and harvest tier. Synchronous form used by the tick and tests; handlers use the matching <c>Submit*Async</c> (ADR-017).</summary>
    public OpStatus TrySelectHotbarSlot(ulong connectionId, byte slotIndex)
    {
        if (slotIndex >= PlayerInventoryLayout.HotbarCount)
        {
            return OpStatus.Invalid;
        }

        EquipmentLook look = default;
        PlayerStatsSnapshot statsSnap = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[PlayerUpdateReplicator.StackCooldownCap]);
        PostLockBuffer<ulong> recipientBuffer = new(stackalloc ulong[PlayerUpdateReplicator.StackRecipientCap]);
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
                    _fishingLines.EndLocked(state, FishingPhase.Cancelled);
                }

                byte tier = _inventory.ResolveHarvestTier(state.Inventory, slotIndex);
                if (state.Session.SelectedHotbarSlot != slotIndex || state.Session.SelectedHarvestTier != tier)
                {
                    state.Session = state.Session with { SelectedHotbarSlot = slotIndex, SelectedHarvestTier = tier };
                }
                _progression.RecomputeDerivedStats(state);
                _changes.MarkDirty(state, inventoryChanged: false);

                if (_clock.IsDrainingCommands)
                {
                    _updates.StageStats(state, leveledUp: false);
                    if (_simulation.Entities.HasTransform(state.Entity))
                    {
                        _updates.StageEquipment(state, _simulation.Entities.GetTransform(state.Entity).Position);
                    }
                }
                else
                {
                    statsSnap = _updates.BuildStats(state, clearLevelUpPending: false);
                    _updates.SnapshotCooldowns(state, ref cooldownBuffer);
                    look = EquipmentLook.Of(state, _tables.ItemRules.Enchantments);
                    _area.SnapshotNearby(state, ref recipientBuffer);
                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                ReadOnlySpan<CooldownEntry> cooldowns = cooldownBuffer.Items;
                IPlayerStateSink playerSink = _sink;
                playerSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldowns);

                if (recipientBuffer.Count > 0)
                {
                    ReadOnlySpan<ulong> recipients = recipientBuffer.Items;
                    look.SendTo(_sink, recipients);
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
        if (recipeId == 0 || quantity == 0 || quantity > CraftingLimits.MaxPerRequest)
        {
            return OpStatus.Invalid;
        }

        PlayerStatsSnapshot statsSnap = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[PlayerUpdateReplicator.StackCooldownCap]);
        PostLockBuffer<(ushort SlotIndex, ItemSlot Slot)> slotBuffer = new(stackalloc (ushort, ItemSlot)[PlayerUpdateReplicator.StackSlotCap]);
        bool walletChanged = false;
        long gold = 0L;
        long diamonds = 0L;
        ulong walletSequence = 0UL;
        bool dispatchImmediate = false;

        try
        {
            lock (_gate)
            {
                if (!_tables.ItemRules.Recipes.TryGet(recipeId, out CraftingRecipe? recipe))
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
                OpStatus status = _inventory.Craft(state, recipe, quantity, playerPos, _slotScratch, out int crafted, _storage);
                if (status != OpStatus.Ok)
                {
                    return status;
                }

                byte newTier = _inventory.ResolveHarvestTier(state.Inventory, state.Session.SelectedHotbarSlot);
                if (state.Session.SelectedHarvestTier != newTier)
                {
                    state.Session = state.Session with { SelectedHarvestTier = newTier };
                }
                int craftTx = (int)MathF.Floor(playerPos.X / _tileSize);
                int craftTy = (int)MathF.Floor(playerPos.Y / _tileSize);
                float xpScale = RoomRoleClassifier.Classify(_chunkWorld.Buildings, craftTx, craftTy).Role == RoomRole.Workshop ? 1.25f : 1f;
                _power.Grant(state, (ulong)Math.Round(15 * crafted * xpScale));
                _codex.RecordItemDiscoveredLocked(state, recipe.Output.ItemId);
                _deeds.RecordDeed(state, AchievementDeed.ItemCrafted, recipe.Output.ItemId, (uint)Math.Max(0, crafted));
                _deeds.RecordQuestDeed(state, PlayerDeed.Craft, recipe.Output.ItemId, crafted * recipe.Output.Quantity);
                _changes.MarkDirty(state, inventoryChanged: true);
                walletChanged = state.Wallet.Sequence != sequenceBefore;
                gold = state.Wallet.Gold;
                diamonds = state.Wallet.Diamonds;
                walletSequence = state.Wallet.Sequence;

                if (_clock.IsDrainingCommands)
                {
                    _updates.StageSlots(connectionId, _slotScratch);
                    _updates.StageStats(state, leveledUp: state.HasLeveledUpPending);
                    if (walletChanged)
                    {
                        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, gold, diamonds, walletSequence));
                    }
                }
                else
                {
                    statsSnap = _updates.BuildStats(state, clearLevelUpPending: true);
                    _updates.SnapshotCooldowns(state, ref cooldownBuffer);
                    slotBuffer.CopyFrom(_slotScratch);
                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots = slotBuffer.Items;
                _updates.SendSlots(connectionId, slots);

                ReadOnlySpan<CooldownEntry> cooldowns = cooldownBuffer.Items;
                IPlayerStateSink playerSink = _sink;
                playerSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldowns);

                if (walletChanged)
                {
                    ICommerceOutboundSink commerceSink = _sink;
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
        if (command.Kind == InventorySlotCommandKind.Drop && _isArena)
        {
            return OpStatus.Forbidden;
        }

        PlayerStatsSnapshot statsSnap = default;
        bool hasStats = false;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[PlayerUpdateReplicator.StackCooldownCap]);
        EquipmentLook look = default;
        PostLockBuffer<ulong> recipientBuffer = new(stackalloc ulong[PlayerUpdateReplicator.StackRecipientCap]);
        PostLockBuffer<(ushort SlotIndex, ItemSlot Slot)> slotBuffer = new(stackalloc (ushort, ItemSlot)[PlayerUpdateReplicator.StackSlotCap]);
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
                OpStatus status = _inventory.Execute(state, in command, playerPos, _slotScratch);
                if (status != OpStatus.Ok)
                {
                    return status;
                }

                if (_slotScratch.Count == 0)
                {
                    return OpStatus.Ok;
                }

                byte selected = state.Session.SelectedHotbarSlot;
                byte newTier = _inventory.ResolveHarvestTier(state.Inventory, selected);
                if (state.Session.SelectedHarvestTier != newTier)
                {
                    state.Session = state.Session with { SelectedHarvestTier = newTier };
                }
                bool gearChanged = InventorySlotRules.TouchesGear(_slotScratch, selected);

                if (gearChanged)
                {
                    _progression.RecomputeDerivedStats(state);
                }

                _changes.MarkDirty(state, inventoryChanged: true);

                if (_clock.IsDrainingCommands)
                {
                    _updates.StageSlots(connectionId, _slotScratch);
                    if (gearChanged)
                    {
                        _updates.StageStats(state, leveledUp: false);
                    }

                    if (gearChanged && _simulation.Entities.HasTransform(state.Entity))
                    {
                        _updates.StageEquipment(state, _simulation.Entities.GetTransform(state.Entity).Position);
                    }
                }
                else
                {
                    if (gearChanged)
                    {
                        statsSnap = _updates.BuildStats(state, clearLevelUpPending: false);
                        _updates.SnapshotCooldowns(state, ref cooldownBuffer);
                        hasStats = true;
                        look = EquipmentLook.Of(state, _tables.ItemRules.Enchantments);
                        _area.SnapshotNearby(state, ref recipientBuffer);
                    }

                    slotBuffer.CopyFrom(_slotScratch);
                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots = slotBuffer.Items;
                _updates.SendSlots(connectionId, slots);

                if (hasStats)
                {
                    ReadOnlySpan<CooldownEntry> cooldowns = cooldownBuffer.Items;
                    IPlayerStateSink playerSink = _sink;
                    playerSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldowns);
                }

                if (recipientBuffer.Count > 0)
                {
                    ReadOnlySpan<ulong> recipients = recipientBuffer.Items;
                    look.SendTo(_sink, recipients);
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
}
