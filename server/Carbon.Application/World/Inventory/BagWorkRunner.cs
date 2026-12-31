// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Inventory.Slots;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Inventory;

/// <summary>
/// The frame around every work on a bag: takes the lock, finds who asks, runs the work, and when it was done lets
/// <see cref="BagAftermath"/> follow. A refused work marks and tells nothing.
/// </summary>
internal sealed class BagWorkRunner(Lock gate, PlayerRegistry players, LivingPlayers living, WorldSimulation simulation, BagAftermath aftermath)
{
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _changed = new(8);

    /// <summary>Runs a work of a living player; the changed slots are told in index order.</summary>
    public WorldMutationOutcome Run<TResult>(IBagWork<TResult> work, in WorldCommand command)
        where TResult : struct
    {
        ArgumentNullException.ThrowIfNull(work);
        lock (gate)
        {
            OpStatus check = work.CheckLocked(in command);
            if (check != OpStatus.Ok)
            {
                return new WorldMutationOutcome(check, 0U);
            }

            if (!living.TryGet(command.ConnectionId, out PlayerState? state, out Vector2 position))
            {
                return new WorldMutationOutcome(OpStatus.Forbidden, 0U);
            }

            Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
            state.Inventory.Slots.CopyTo(before);
            WorkDone<TResult> done = work.DoLocked(state, position, in command);
            if (done.Refused)
            {
                return done.Outcome;
            }

            aftermath.KeepLocked(state, done.Change.Recomputes);
            TResult result = done.Result;
            work.MarkedLocked(state, in command, in result);
            _changed.Clear();
            InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _changed);
            BagChange change = done.Change;
            aftermath.TellLocked(state, _changed, position, in change);
            work.ToldLocked(state, in command, in result);
            return done.Outcome;
        }
    }

    /// <summary>
    /// Runs a slot command: the changed slots in the order the command recorded them (a split tells the source before the
    /// new stack), with stats and look when gear or the held slot is among them.
    /// </summary>
    public WorldMutationOutcome Run(ISlotWork work, in WorldCommand command)
    {
        ArgumentNullException.ThrowIfNull(work);
        lock (gate)
        {
            if (!players.TryGetByConnection(command.ConnectionId, out PlayerState? state) ||
                state.IsDead ||
                (work.NeedsPosition && !simulation.Entities.HasTransform(state.Entity)))
            {
                return new WorldMutationOutcome(OpStatus.Forbidden, 0U);
            }

            Vector2 position = work.NeedsPosition ? simulation.Entities.GetTransform(state.Entity).Position : Vector2.Zero;
            _changed.Clear();
            OpStatus status = work.ArrangeLocked(state, position, in command, _changed);
            if (status != OpStatus.Ok || _changed.Count == 0)
            {
                return new WorldMutationOutcome(status, 0U);
            }

            bool gear = InventorySlotRules.TouchesGear(_changed, state.Session.SelectedHotbarSlot);
            aftermath.KeepLocked(state, gear);
            bool look = gear && simulation.Entities.HasTransform(state.Entity);
            Vector2 seenAt = look ? simulation.Entities.GetTransform(state.Entity).Position : Vector2.Zero;
            aftermath.TellLocked(state, _changed, seenAt, new BagChange(SendsStats: gear, ShowsLook: look));
            return new WorldMutationOutcome(OpStatus.Ok, 0U);
        }
    }
}
