// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Economy.Enchanting;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Commerce;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitEnchantItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex) =>
        _commands.SubmitAsync(WorldCommandKind.EnchantItem, connectionId, slotIndex, expectedItemId, (byte)action | (lineIndex << 8), scrollItemId);

    /// <summary>
    /// Runs one Enchanting panel action at a forge (ADR-052). Returns <see cref="OpStatus.Ok"/> with a packed
    /// <see cref="EnchantReceipt"/>; a refusal is <see cref="OpStatus.Conflict"/> (or <see cref="OpStatus.OutOfRange"/>) with
    /// the reason in the receipt, and nothing spent. Synchronous form used by the tick and tests; handlers use
    /// <see cref="SubmitEnchantItemAsync"/> (ADR-017).
    /// </summary>
    public WorldMutationOutcome TryEnchantItem(ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex)
    {
        PlayerStatsSnapshot statsSnap = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[StackCooldownCap]);
        EnchantAttempt attempt;
        EquipmentLook look = default;
        PostLockBuffer<ulong> recipientBuffer = new(stackalloc ulong[StackRecipientCap]);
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
                if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                    state.IsDead ||
                    !_simulation.Entities.HasTransform(state.Entity))
                {
                    return new WorldMutationOutcome(OpStatus.Forbidden, 0U);
                }

                Vector2 playerPos = _simulation.Entities.GetTransform(state.Entity).Position;
                attempt = _inventory.Enchant(state, slotIndex, expectedItemId, action, scrollItemId, lineIndex, playerPos, _mutationSlotScratch);
                if (!attempt.IsOk)
                {
                    OpStatus refused = attempt.Error == EnchantError.OutOfRange ? OpStatus.OutOfRange : OpStatus.Conflict;
                    return new WorldMutationOutcome(refused, new EnchantReceipt(attempt.Error, 0, 0, 0).Pack());
                }

                this.RecomputeDerivedStatsLocked(state);
                this.MarkCharacterDirtyLocked(state, inventoryChanged: true);

                // Others see the glint of the held weapon (ADR-052), so an equipped or held item re-broadcasts the look.
                bool equipmentVisible = slotIndex >= PlayerInventoryLayout.BagLimit || slotIndex == state.Session.SelectedHotbarSlot;
                walletChanged = attempt.GoldSpent > 0L;
                gold = state.Wallet.Gold;
                diamonds = state.Wallet.Diamonds;
                walletSequence = state.Wallet.Sequence;

                if (_isTickDraining)
                {
                    this.StageMutationSlotsLocked(connectionId);
                    this.EnqueueStatsSyncLocked(state, leveledUp: false);
                    if (equipmentVisible)
                    {
                        this.EnqueueEquipmentBroadcastLocked(state, playerPos);
                    }

                    if (walletChanged)
                    {
                        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, gold, diamonds, walletSequence));
                    }
                }
                else
                {
                    statsSnap = _statsSnapshots.Build(state, clearLevelUpPending: false);
                    this.SnapshotCooldownsLocked(state, ref cooldownBuffer);
                    look = EquipmentLook.Of(state, _itemRules.Enchantments);
                    if (equipmentVisible)
                    {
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
}
