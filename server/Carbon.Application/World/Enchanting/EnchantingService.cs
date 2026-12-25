// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Inventory;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Simulation.World;
using Carbon.Economy.Enchanting;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;

namespace Carbon.Application.World.Enchanting;

/// <summary>The Enchanting panel at a forge (ADR-052) and the worn gear that mends itself.</summary>
internal sealed class EnchantingService
{
    /// <summary>Seconds between two Renewal Weave repairs.</summary>
    private const float MendIntervalSeconds = 60f;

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
    private readonly BagLocks _bags;

    /// <summary>Initializes a new instance of the <see cref="EnchantingService"/> class.</summary>
    public EnchantingService(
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
        BagLocks bags)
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
        _bags = bags;
    }

    /// <summary>
    /// Runs one Enchanting panel action at a forge (ADR-052). Returns <see cref="OpStatus.Ok"/> with a packed
    /// <see cref="EnchantReceipt"/>; a refusal is <see cref="OpStatus.Conflict"/> (or <see cref="OpStatus.OutOfRange"/>) with
    /// the reason in the receipt, and nothing spent. Synchronous form used by the tick and tests; handlers use
    /// <see cref="AuthoritativeWorld.SubmitEnchantItemAsync"/> (ADR-017).
    /// </summary>
    public WorldMutationOutcome TryEnchantItem(ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex)
    {
        PlayerStatsSnapshot statsSnap = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[PlayerUpdateReplicator.StackCooldownCap]);
        EnchantAttempt attempt;
        EquipmentLook look = default;
        PostLockBuffer<ulong> recipientBuffer = new(stackalloc ulong[PlayerUpdateReplicator.StackRecipientCap]);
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
                if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                    state.IsDead ||
                    !_simulation.Entities.HasTransform(state.Entity))
                {
                    return new WorldMutationOutcome(OpStatus.Forbidden, 0U);
                }

                Vector2 playerPos = _simulation.Entities.GetTransform(state.Entity).Position;
                attempt = _inventory.Enchant(state, slotIndex, expectedItemId, action, scrollItemId, lineIndex, playerPos, _slotScratch);
                if (!attempt.IsOk)
                {
                    OpStatus refused = attempt.Error == EnchantError.OutOfRange ? OpStatus.OutOfRange : OpStatus.Conflict;
                    return new WorldMutationOutcome(refused, new EnchantReceipt(attempt.Error, 0, 0, 0).Pack());
                }

                _progression.RecomputeDerivedStats(state);
                _changes.MarkDirty(state, inventoryChanged: true);

                // Others see the glint of the held weapon (ADR-052), so an equipped or held item re-broadcasts the look.
                bool equipmentVisible = slotIndex >= PlayerInventoryLayout.BagLimit || slotIndex == state.Session.SelectedHotbarSlot;
                walletChanged = attempt.GoldSpent > 0L;
                gold = state.Wallet.Gold;
                diamonds = state.Wallet.Diamonds;
                walletSequence = state.Wallet.Sequence;

                if (_clock.IsDrainingCommands)
                {
                    _updates.StageSlots(connectionId, _slotScratch);
                    _updates.StageStats(state, leveledUp: false);
                    if (equipmentVisible)
                    {
                        _updates.StageEquipment(state, playerPos);
                    }

                    if (walletChanged)
                    {
                        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, gold, diamonds, walletSequence));
                    }
                }
                else
                {
                    statsSnap = _updates.BuildStats(state, clearLevelUpPending: false);
                    _updates.SnapshotCooldowns(state, ref cooldownBuffer);
                    look = EquipmentLook.Of(state, _tables.ItemRules.Enchantments);
                    if (equipmentVisible)
                    {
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

                ReadOnlySpan<CooldownEntry> cooldowns = cooldownBuffer.Items;
                IPlayerStateSink playerSink = _sink;
                playerSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldowns);

                if (recipientBuffer.Count > 0)
                {
                    ReadOnlySpan<ulong> recipients = recipientBuffer.Items;
                    look.SendTo(_sink, recipients);
                }

                if (walletChanged)
                {
                    ICommerceOutboundSink commerceSink = _sink;
                    commerceSink.SendWalletSync(connectionId, gold, diamonds, walletSequence);
                }
            }

            return new WorldMutationOutcome(OpStatus.Ok, new EnchantReceipt(EnchantError.None, attempt.LineIndex, attempt.EnchantId, attempt.Rank).Pack());
        }
        finally
        {
            cooldownBuffer.Dispose();
            recipientBuffer.Dispose();
            slotBuffer.Dispose();
        }
    }

    /// <summary>
    /// Once a minute, each worn or held item with a Renewal Weave line (ADR-052) restores its per-minute durability, up to
    /// its maximum. A broken item (0 durability) is gone (ADR-035) and an item above the player's level gives nothing, so
    /// the line slows wear down without replacing material repair (ADR-028). A locked bag (<see cref="BagLocks.IsBagLocked"/>) misses that minute. Allocation-free; tick only.
    /// </summary>
    public void MendEnchantedGearLocked(PlayerState state, float deltaSeconds)
    {
        if (state.IsDead)
        {
            return;
        }

        state.MendSeconds += deltaSeconds;
        if (state.MendSeconds < MendIntervalSeconds)
        {
            return;
        }

        state.MendSeconds -= MendIntervalSeconds;
        // A bag spoken for by a trade, a duel or a commit stays as it is; the next minute mends it.
        if (_bags.IsBagLocked(state.Session.ConnectionId))
        {
            return;
        }

        InventoryContainer inventory = state.Inventory;
        for (int slot = PlayerInventoryLayout.HeadSlot; slot <= PlayerInventoryLayout.Accessory2Slot && slot < inventory.Capacity; slot++)
        {
            this.MendSlotLocked(state, slot);
        }

        if (state.Session.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount)
        {
            this.MendSlotLocked(state, state.Session.SelectedHotbarSlot);
        }
    }

    private void MendSlotLocked(PlayerState state, int slotIndex)
    {
        ItemSlot slot = state.Inventory.GetSlot(slotIndex);
        if (slot.IsEmpty || slot.Enchantments.PackedLines == 0UL || slot.Durability <= 0f)
        {
            return;
        }

        float perMinute = _tables.ItemRules.Enchantments.SumEffect(in slot, EnchantEffect.SelfRepairPerMinute);
        if (perMinute <= 0f ||
            !_tables.ItemRules.Items.TryGet(slot.ItemId, out ItemArchetype? def) ||
            def.MaxDurability <= 0f)
        {
            return;
        }

        float max = ItemEnhancementPolicy.GetEffectiveMaxDurability(_tables.ItemRules, def, slot.UpgradeLevel);
        if (slot.Durability >= max)
        {
            return;
        }

        ItemSlot mended = slot with { Durability = MathF.Min(max, slot.Durability + perMinute) };
        state.Inventory.SetSlot(slotIndex, in mended);
        _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, (ushort)slotIndex, mended));
        _changes.MarkDirty(state, inventoryChanged: true);
    }
}
