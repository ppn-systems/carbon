// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Items;
using Carbon.Items.Containers;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Fishing;

/// <summary>
/// The running lines of a world (ADR-083 D1): who may hold one, where it starts, what breaks it, the bite and its end.
/// </summary>
internal sealed class FishingLines(
    PlayerRegistry players,
    WorldSimulation simulation,
    WorldTables tables,
    BagLocks bags,
    IWorldClock clock,
    FishingStatuses statuses,
    ushort tickRate)
{
    /// <summary>Whether this player can fish at all, and where they stand.</summary>
    public bool TryGetFisherLocked(PlayerState state, out Vector2 position)
    {
        position = default;
        if (!this.CanHoldLineLocked(state))
        {
            return false;
        }

        position = simulation.Entities.GetTransform(state.Entity).Position;
        return true;
    }

    /// <summary>Starts the wait for a bite on <paramref name="line"/>, which names the float, the rod and the biome.</summary>
    public void StartLocked(PlayerState state, FishingLine line, ulong waitTicks)
    {
        line.Phase = FishingPhase.Waiting;
        line.BiteTick = clock.CurrentTick + waitTicks;
        line.Still = new StandingStill(simulation.Entities.GetTransform(state.Entity).Position, simulation.Entities.GetHealth(state.Entity).Current);
        state.Fishing = line;
        statuses.QueueLocked(state.Session.ConnectionId, FishingPhase.Waiting, line.TileX, line.TileY);
    }

    /// <summary>Breaks casts, signals bites and expires windows. Runs once per tick; allocates nothing.</summary>
    public void StepLocked()
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            if (!state.Fishing.IsActive)
            {
                continue;
            }

            if (this.IsBrokenLocked(state))
            {
                this.EndLocked(state, FishingPhase.Cancelled);
                continue;
            }

            ref FishingLine line = ref state.Fishing;
            line.Still.See(simulation.Entities.GetHealth(state.Entity).Current);
            if (line.Phase == FishingPhase.Waiting && clock.CurrentTick >= line.BiteTick)
            {
                line.Phase = FishingPhase.Bite;
                line.BiteTick = clock.CurrentTick;
                statuses.QueueLocked(pair.Key, FishingPhase.Bite, line.TileX, line.TileY);
            }
            else if (line.Phase == FishingPhase.Bite && tables.Economy!.Fishing!.EndsBite(clock.CurrentTick - line.BiteTick, tickRate))
            {
                this.EndLocked(state, FishingPhase.Missed);
            }
        }
    }

    /// <summary>
    /// Whether something broke the running cast: moving, changing the held item, being hit, dying, trading or a duel
    /// (ADR-084). Leaving the world drops the whole player state, so it needs no check here.
    /// </summary>
    public bool IsBrokenLocked(PlayerState state)
    {
        ref FishingLine line = ref state.Fishing;
        if (tables.Economy?.Fishing is null || !this.CanHoldLineLocked(state) || state.Session.SelectedHotbarSlot != line.Slot)
        {
            return true;
        }

        ItemSlot held = state.Inventory.GetSlot(line.Slot);
        return held.ItemId != line.RodItemId ||
            line.Still.IsBroken(simulation.Entities.GetTransform(state.Entity).Position, simulation.Entities.GetHealth(state.Entity).Current);
    }

    /// <summary>The one way a line ends. Does nothing without one.</summary>
    public void EndLocked(PlayerState state, FishingPhase result, uint itemId = 0U)
    {
        if (!state.Fishing.IsActive)
        {
            return;
        }

        int tileX = state.Fishing.TileX;
        int tileY = state.Fishing.TileY;
        state.Fishing = default;
        statuses.QueueLocked(state.Session.ConnectionId, result, tileX, tileY, itemId);
    }

    private bool CanHoldLineLocked(PlayerState state) =>
        !state.IsDead && !bags.IsBagLocked(state.Session.ConnectionId) &&
        simulation.Entities.HasTransform(state.Entity) && simulation.Entities.HasHealth(state.Entity);
}
