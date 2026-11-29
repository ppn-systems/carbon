// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Players;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Economy.Repair;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Application.World;

/// <summary>
/// Economy commands and queries; the rules live in <see cref="EconomyService"/>.
/// </summary>
public sealed partial class AuthoritativeWorld
{
    /// <summary>
    /// Gets the gold and diamond balances of the player on <paramref name="connectionId"/>.
    /// </summary>
    /// <param name="connectionId">Player connection.</param>
    /// <param name="gold">Gold balance.</param>
    /// <param name="diamonds">Diamond balance.</param>
    /// <returns><see langword="true"/> when the player is in the world.</returns>
    public bool TryGetWalletBalances(ulong connectionId, out long gold, out long diamonds)
    {
        lock (_gate)
        {
            if (_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                gold = state.Wallet.Gold;
                diamonds = state.Wallet.Diamonds;
                return true;
            }
        }

        gold = 0;
        diamonds = 0;
        return false;
    }

    /// <summary>
    /// Maps a <see cref="WorldActorCatalog"/> monster archetype to its <c>loot.json</c> table id.
    /// </summary>
    /// <param name="archetypeId">Monster archetype id.</param>
    /// <returns>The loot table id, or <see langword="null"/> for actors without one.</returns>
    public static string? ResolveLootTableId(ushort archetypeId) => EconomyService.ResolveLootTableId(archetypeId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRepairItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue) =>
        _commands.SubmitAsync(WorldCommandKind.RepairItem, connectionId, slotIndex, expectedItemId, steps, (ushort)venue);

    /// <summary>
    /// Repairs ONE item for materials (and the blacksmith fee) at <paramref name="venue"/> (ADR-028). Returns
    /// <see cref="OpStatus.Ok"/> with a packed <see cref="RepairReceipt"/>; a refusal is <see cref="OpStatus.Conflict"/>
    /// (or <see cref="OpStatus.OutOfRange"/>) with the reason in the receipt, and nothing spent. Synchronous form used by
    /// the tick and tests; handlers use <see cref="SubmitRepairItemAsync"/> (ADR-017).
    /// </summary>
    public WorldMutationOutcome TryRepairItem(ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue)
    {
        PlayerStatsSnapshot statsSnap = default;
        Span<CooldownEntry> cooldownStack = stackalloc CooldownEntry[StackCooldownCap];
        CooldownEntry[]? cooldownRented = null;
        int cooldownCount = 0;
        RepairAttempt attempt;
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
                attempt = _inventory.Repair(state, slotIndex, expectedItemId, steps, venue, playerPos, _mutationSlotScratch);
                if (!attempt.IsOk)
                {
                    OpStatus refused = attempt.Error == RepairError.OutOfRange ? OpStatus.OutOfRange : OpStatus.Conflict;
                    return new WorldMutationOutcome(refused, new RepairReceipt(attempt.Error, 0).Pack());
                }

                this.RecomputeDerivedStatsLocked(state);
                this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
                walletChanged = attempt.GoldSpent > 0L;
                gold = state.Wallet.Gold;
                diamonds = state.Wallet.Diamonds;
                walletSequence = state.Wallet.Sequence;

                if (_isTickDraining)
                {
                    this.StageMutationSlotsLocked(connectionId);
                    this.EnqueueStatsSyncLocked(state, leveledUp: false);
                    if (walletChanged)
                    {
                        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, gold, diamonds, walletSequence));
                    }
                }
                else
                {
                    statsSnap = this.BuildPlayerStatsSnapshotLocked(state, clearLevelUpPending: false);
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

            return new WorldMutationOutcome(OpStatus.Ok, new RepairReceipt(RepairError.None, (byte)attempt.Steps).Pack());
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
}
