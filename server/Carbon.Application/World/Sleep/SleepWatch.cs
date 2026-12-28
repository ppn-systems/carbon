// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps.Days;

namespace Carbon.Application.World.Sleep;

/// <summary>
/// What each player who lies in bed is told (ADR-200 D5, ADR-203 D8). Alone, the offer of the night or why not; with
/// others, only why not: nothing is pressed and nobody learns who else lies.
/// </summary>
internal sealed class SleepWatch(PlayerRegistry players, SleepSurroundings surroundings, SleepNews news)
{
    /// <summary>Once a tick. Under the lock.</summary>
    public void StepLocked()
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            if (state.NightSleep == NightSleepState.Dozing)
            {
                continue;
            }

            NightSleepState told = surroundings.MayOf(state);
            if (told == NightSleepState.Offered && !surroundings.IsAlone)
            {
                told = NightSleepState.None;
            }

            // What ended a sleep is said once, and stands until there is something else to say.
            if (told != NightSleepState.None || state.NightSleep is not (NightSleepState.Morning or NightSleepState.Broken))
            {
                news.Tell(state, told);
            }
        }
    }
}
