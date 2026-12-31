// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Players.Economy;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Items.Containers;
using Carbon.Simulation.Fishing;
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
    WorldTicks ticks,
    LineNews news,
    BaitSupply bait)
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
        line.BiteTick = ticks.Now + waitTicks;
        line.Still = new StandingStill(simulation.Entities.GetTransform(state.Entity).Position, simulation.Entities.GetHealth(state.Entity).Current);
        state.Fishing = line;
        news.ThrownLocked(state, in line);
    }

    /// <summary>Breaks casts, signals bites, expires windows and abandoned contests. Runs once per tick; allocates nothing.</summary>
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
            if (line.Phase == FishingPhase.Waiting && ticks.Now >= line.BiteTick)
            {
                line.Phase = FishingPhase.Bite;
                line.BiteTick = ticks.Now;
                bait.UseOneLocked(state, line.BaitId);
                news.BitLocked(state, in line);
            }
            else if (line.Phase == FishingPhase.Bite && tables.Fishing!.EndsBite(ticks.Now - line.BiteTick, ticks.Rate))
            {
                this.EndLocked(state, FishingPhase.Missed);
            }
            else if (line.Phase == FishingPhase.Fighting &&
                FishFightReferee.IsBehind(in line.Fight!.State, line.Fight.Elapsed(ticks.Now, ticks.Rate)))
            {
                // ADR-208 D5: an angler who stops playing loses the fish.
                this.EndLocked(state, FishingPhase.Lost);
            }
        }
    }

    /// <summary>
    /// Whether something broke the running cast: moving, changing the held item, being hit, dying, trading, a duel
    /// (ADR-084) or quitting in a fight (ADR-124). Leaving the world otherwise drops the whole player state.
    /// </summary>
    public bool IsBrokenLocked(PlayerState state)
    {
        ref FishingLine line = ref state.Fishing;
        if (tables.Fishing is null || !this.CanHoldLineLocked(state) || state.Session.SelectedHotbarSlot != line.Slot)
        {
            return true;
        }

        ItemSlot held = state.Inventory.GetSlot(line.Slot);
        // The wait was rolled for the bait, so taking it off the hook before the bite ends the cast (ADR-209 D8).
        bool baitGone = line.Phase == FishingPhase.Waiting && line.BaitId != 0U && !BaitSupply.Holds(state, line.BaitId);
        return baitGone || held.ItemId != line.RodItemId ||
            line.Still.IsBroken(simulation.Entities.GetTransform(state.Entity).Position, simulation.Entities.GetHealth(state.Entity).Current);
    }

    /// <summary>The one way a line ends. Does nothing without one.</summary>
    public void EndLocked(PlayerState state, FishingPhase result, CatchReport caught = default)
    {
        if (!state.Fishing.IsActive)
        {
            return;
        }

        FishingLine line = state.Fishing;
        state.Fishing = default;
        news.EndedLocked(state, in line, result, in caught);
    }

    private bool CanHoldLineLocked(PlayerState state) =>
        // ADR-153 D6: a line needs somebody there to hold it.
        !state.IsDead && !state.IsLingering && !bags.IsBagLocked(state.Session.ConnectionId) &&
        simulation.Entities.HasTransform(state.Entity) && simulation.Entities.HasHealth(state.Entity);
}
