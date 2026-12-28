// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Days;

namespace Carbon.Application.World.Sleep;

/// <summary>
/// Who may sleep the night through, and who is falling asleep (ADR-200 D5, D7). A sleep asked for takes a second to take
/// hold, while the screen darkens; whatever takes the offer away in that second ends it, and no time passes.
/// </summary>
internal sealed class SleepWatch(
    Lock gate,
    PlayerRegistry players,
    SleepSurroundings surroundings,
    PlayerRest rest,
    SleepNews news,
    IWorldClock clock,
    ushort tickRate)
{
    /// <summary>Once a tick, breaks a sleep that was disturbed and tells who lies in bed what they may do. Under the lock.</summary>
    public void StepLocked()
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            if (state.NightSleep != NightSleepState.Dozing)
            {
                // What ended a sleep is said once, and stands until there is something else to say.
                NightSleepState offer = surroundings.OfferOf(state);
                if (offer != NightSleepState.None || state.NightSleep is not (NightSleepState.Morning or NightSleepState.Broken))
                {
                    news.Tell(state, offer);
                }
            }
            else if (surroundings.OfferOf(state) != NightSleepState.Offered)
            {
                this.BreakLocked(state);
            }
        }
    }

    /// <summary>Starts falling asleep, if the night can be slept. Under the lock.</summary>
    public OpStatus TryDozeLocked(PlayerState state)
    {
        if (state.NightSleep == NightSleepState.Dozing || surroundings.OfferOf(state) != NightSleepState.Offered)
        {
            return OpStatus.Forbidden;
        }

        state.DozedSinceTick = clock.CurrentTick;
        news.Tell(state, NightSleepState.Dozing);
        return OpStatus.Ok;
    }

    /// <summary>Gets the sleeper whose night is due, and the hour they fell asleep at.</summary>
    public bool TryGetDue(out PlayerState sleeper, out float hour)
    {
        lock (gate)
        {
            foreach (KeyValuePair<ulong, PlayerState> pair in players)
            {
                PlayerState state = pair.Value;
                if (state.NightSleep != NightSleepState.Dozing || clock.CurrentTick - state.DozedSinceTick < tickRate)
                {
                    continue;
                }

                // Asked once more: what happened since this world's step, in a later world's, must still count.
                if (surroundings.OfferOf(state) == NightSleepState.Offered)
                {
                    (sleeper, hour) = (state, surroundings.Hour);
                    return true;
                }

                this.BreakLocked(state);
            }
        }

        (sleeper, hour) = (null!, 0f);
        return false;
    }

    /// <summary>Stands the sleeper up on the morning.</summary>
    public void Wake(PlayerState sleeper)
    {
        lock (gate)
        {
            rest.WakeLocked(sleeper);
            news.Tell(sleeper, NightSleepState.Morning);
        }
    }

    private void BreakLocked(PlayerState state)
    {
        rest.WakeLocked(state);
        news.Tell(state, NightSleepState.Broken);
    }
}
