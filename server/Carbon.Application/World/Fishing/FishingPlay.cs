// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Common;
using Carbon.Simulation.Fishing;

namespace Carbon.Application.World.Fishing;

/// <summary>The contest (ADR-208): the angler's steps are played with the shared rule, and this alone decides.</summary>
internal sealed class FishingPlay(Lock gate, PlayerRegistry players, FishingLines lines, FishLanding landing, WorldTicks ticks)
{
    /// <summary>
    /// Plays the next steps of the contest. Synchronous form used by the tick and tests; handlers queue it for the tick.
    /// Steps that are refused change nothing.
    /// </summary>
    public OpStatus TryPlayFishFight(ulong connectionId, int firstStep, int count, ulong held)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead)
            {
                return OpStatus.Forbidden;
            }

            if (state.Fishing.Phase != FishingPhase.Fighting)
            {
                return OpStatus.NotFound;
            }

            if (lines.IsBrokenLocked(state))
            {
                lines.EndLocked(state, FishingPhase.Cancelled);
                return OpStatus.NotFound;
            }

            FishFight fight = state.Fishing.Fight!;
            long elapsed = fight.Elapsed(ticks.Now, ticks.Rate);
            if (FishFightReferee.IsBehind(in fight.State, elapsed))
            {
                lines.EndLocked(state, FishingPhase.Lost);
                return OpStatus.NotFound;
            }

            switch (FishFightReferee.Take(fight.Setup, ref fight.State, firstStep, count, held, elapsed))
            {
                case FishBatchVerdict.TooEarly:
                    return OpStatus.Conflict;
                case FishBatchVerdict.OutOfOrder:
                    return OpStatus.Invalid;
                case FishBatchVerdict.Taken:
                default:
                    break;
            }

            if (fight.State.Outcome == FishFightOutcome.Landed)
            {
                landing.LandLocked(state);
            }
            else if (fight.State.Outcome == FishFightOutcome.Lost)
            {
                lines.EndLocked(state, FishingPhase.Lost);
            }

            return OpStatus.Ok;
        }
    }
}
