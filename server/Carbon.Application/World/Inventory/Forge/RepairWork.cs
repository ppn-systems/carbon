// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce.Forge;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Repair;
using Carbon.Items.Repair;

namespace Carbon.Application.World.Inventory.Forge;

/// <summary>Repairing ONE item for materials (and the blacksmith fee) at a venue (ADR-028).</summary>
internal sealed class RepairWork(BagWorkRunner runner, CraftingVenueQuery venues, WorldTables tables, IWorldClock clock)
    : IBagWork<NothingMore>, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.RepairItem];

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => runner.Run(this, in command);

    /// <summary>
    /// Finds the venue's tier in reach, then <see cref="RepairWorkshop"/> checks the item, tier, materials and fee and
    /// spends them exactly once. On refusal nothing changed.
    /// </summary>
    public RepairAttempt RepairLocked(PlayerState state, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue, Vector2 position)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (slotIndex >= state.Inventory.Capacity)
        {
            return RepairAttempt.Refused(RepairError.InvalidRequest);
        }

        RepairTable table = tables.ItemRules.Repair;
        ulong tick = clock.CurrentTick;
        int tier = venues.GetRepairStationTier(position, venue, table);
        RepairOrder order = new(slotIndex, ExpectedItemId: expectedItemId, steps, venue);
        return RepairWorkshop.TryRepair(table, state.Wallet, state.Inventory, in order, tier, tick);
    }

    /// <summary>
    /// The answer is a packed <see cref="RepairReceipt"/>; a refusal is <see cref="OpStatus.Conflict"/> (or
    /// <see cref="OpStatus.OutOfRange"/>) with the reason in the receipt.
    /// </summary>
    /// <inheritdoc/>
    public WorkDone<NothingMore> DoLocked(PlayerState state, Vector2 position, in WorldCommand command)
    {
        RepairAttempt attempt = this.RepairLocked(state, command.Arg0, command.Arg1, (byte)command.Arg2, (RepairVenue)command.Arg3, position);
        if (!attempt.IsOk)
        {
            OpStatus refused = attempt.Error == RepairError.OutOfRange ? OpStatus.OutOfRange : OpStatus.Conflict;
            return new WorkDone<NothingMore>(new WorldMutationOutcome(refused, new RepairReceipt(attempt.Error, 0).Pack()));
        }

        return new WorkDone<NothingMore>(
            new WorldMutationOutcome(OpStatus.Ok, new RepairReceipt(RepairError.None, (byte)attempt.Steps).Pack()),
            new BagChange(Recomputes: true, SendsStats: true, PurseChanged: attempt.GoldSpent > 0L));
    }
}
