// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Fishing;

/// <summary>Fishing (ADR-083, ADR-208): a player reels the line in, or strikes a fish that bit.</summary>
internal sealed class FishingReel(
    Lock gate, PlayerRegistry players, WorldTables tables, FishingLines lines, FishingStrike strike, IWorldClock clock, ushort tickRate)
{
    /// <summary>
    /// Reels in the running cast: after the bite and inside the window the contest begins, before it nothing is caught. A
    /// contest that runs is left alone. Synchronous form used by the tick and tests; handlers queue it for the tick.
    /// </summary>
    public OpStatus TryFishingReel(ulong connectionId)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead)
            {
                return OpStatus.Forbidden;
            }

            if (!state.Fishing.IsActive)
            {
                return OpStatus.NotFound;
            }

            // A cancel cause that arrived since the last tick (a trade, a moved rod) still wins over the reel.
            if (lines.IsBrokenLocked(state))
            {
                lines.EndLocked(state, FishingPhase.Cancelled);
                return OpStatus.NotFound;
            }

            if (state.Fishing.Phase == FishingPhase.Fighting)
            {
                return OpStatus.Conflict;
            }

            // A cast that is not broken has a table.
            if (state.Fishing.Phase != FishingPhase.Bite ||
                tables.Fishing!.IsTooLateToReel(clock.CurrentTick - state.Fishing.BiteTick, tickRate))
            {
                lines.EndLocked(state, FishingPhase.Missed);
                return OpStatus.Ok;
            }

            strike.StrikeLocked(state);
            return OpStatus.Ok;
        }
    }
}
