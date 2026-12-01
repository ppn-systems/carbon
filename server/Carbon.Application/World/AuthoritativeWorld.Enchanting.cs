// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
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
        Span<CooldownEntry> cooldownStack = stackalloc CooldownEntry[StackCooldownCap];
        CooldownEntry[]? cooldownRented = null;
        int cooldownCount = 0;
        EnchantAttempt attempt;
        EquipmentLook look = default;
        Span<ulong> recipientStack = stackalloc ulong[StackRecipientCap];
        ulong[]? recipientRented = null;
        int recipientCount = 0;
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
                    statsSnap = this.BuildPlayerStatsSnapshotLocked(state, clearLevelUpPending: false);
                    cooldownCount = this.SnapshotCooldownsLocked(state, cooldownStack, out cooldownRented);
                    look = EquipmentLook.Of(state, _itemRules.Enchantments);
                    if (equipmentVisible)
                    {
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
            }

            return new WorldMutationOutcome(OpStatus.Ok, new EnchantReceipt(EnchantError.None, attempt.LineIndex, attempt.EnchantId, attempt.Rank).Pack());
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
}
