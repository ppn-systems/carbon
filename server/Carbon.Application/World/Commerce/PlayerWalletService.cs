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
using Carbon.Items.Containers;
using Carbon.Simulation.World;
using Carbon.Economy.Repair;

namespace Carbon.Application.World.Commerce;

/// <summary>What a player has in their wallet, and what they spend of it to repair their gear (ADR-028).</summary>
internal sealed class PlayerWalletService
{
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _slotScratch = new(8);

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly InventoryService _inventory;
    private readonly PlayerUpdateReplicator _updates;
    private readonly OutboundTickBuffer _outbound;
    private readonly IWorldOutboundSink _sink;
    private readonly CharacterProgressionService _progression;
    private readonly ICharacterChanges _changes;
    private readonly IWorldClock _clock;

    /// <summary>Initializes a new instance of the <see cref="PlayerWalletService"/> class.</summary>
    public PlayerWalletService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        InventoryService inventory,
        PlayerUpdateReplicator updates,
        OutboundTickBuffer outbound,
        IWorldOutboundSink sink,
        CharacterProgressionService progression,
        ICharacterChanges changes,
        IWorldClock clock)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _inventory = inventory;
        _updates = updates;
        _outbound = outbound;
        _sink = sink;
        _progression = progression;
        _changes = changes;
        _clock = clock;
    }

    /// <summary>
    /// Gets the gold and diamond balances of the player on <paramref name="connectionId"/>.
    /// </summary>
    /// <param name="connectionId">Player connection.</param>
    /// <param name="gold">Gold balance.</param>
    /// <param name="diamonds">Diamond balance.</param>
    /// <returns><see langword="true"/> when the player is in the world.</returns>
    internal bool TryGetWalletBalances(ulong connectionId, out long gold, out long diamonds)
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
    /// Repairs ONE item for materials (and the blacksmith fee) at <paramref name="venue"/> (ADR-028). Returns
    /// <see cref="OpStatus.Ok"/> with a packed <see cref="RepairReceipt"/>; a refusal is <see cref="OpStatus.Conflict"/>
    /// (or <see cref="OpStatus.OutOfRange"/>) with the reason in the receipt, and nothing spent. Synchronous form used by
    /// the tick and tests; handlers use <see cref="AuthoritativeWorld.SubmitRepairItemAsync"/> (ADR-017).
    /// </summary>
    public WorldMutationOutcome TryRepairItem(ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue)
    {
        PlayerStatsSnapshot statsSnap = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[PlayerUpdateReplicator.StackCooldownCap]);
        RepairAttempt attempt;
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
                attempt = _inventory.Repair(state, slotIndex, expectedItemId, steps, venue, playerPos, _slotScratch);
                if (!attempt.IsOk)
                {
                    OpStatus refused = attempt.Error == RepairError.OutOfRange ? OpStatus.OutOfRange : OpStatus.Conflict;
                    return new WorldMutationOutcome(refused, new RepairReceipt(attempt.Error, 0).Pack());
                }

                _progression.RecomputeDerivedStats(state);
                _changes.MarkDirty(state, inventoryChanged: true);
                walletChanged = attempt.GoldSpent > 0L;
                gold = state.Wallet.Gold;
                diamonds = state.Wallet.Diamonds;
                walletSequence = state.Wallet.Sequence;

                if (_clock.IsDrainingCommands)
                {
                    _updates.StageSlots(connectionId, _slotScratch);
                    _updates.StageStats(state, leveledUp: false);
                    if (walletChanged)
                    {
                        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, gold, diamonds, walletSequence));
                    }
                }
                else
                {
                    statsSnap = _updates.BuildStats(state, clearLevelUpPending: false);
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

            return new WorldMutationOutcome(OpStatus.Ok, new RepairReceipt(RepairError.None, (byte)attempt.Steps).Pack());
        }
        finally
        {
            cooldownBuffer.Dispose();
            slotBuffer.Dispose();
        }
    }
}
