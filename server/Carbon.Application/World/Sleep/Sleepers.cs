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
/// Who of one world lies abed and who is falling asleep (ADR-200 D7, ADR-203 D8). A sleep takes a second to take hold,
/// while the screen darkens. <see cref="NightPassing"/> decides for the whole host when it falls and when it ends.
/// </summary>
internal sealed class Sleepers(
    Lock gate,
    PlayerRegistry players,
    SleepSurroundings surroundings,
    PlayerRest rest,
    SleepNews news,
    IWorldClock clock,
    ushort tickRate)
{
    /// <summary>Falls asleep at the request of a player who is alone, if the night can be slept. Under the lock.</summary>
    public OpStatus TryDozeLocked(PlayerState state)
    {
        if (state.NightSleep == NightSleepState.Dozing || !surroundings.IsAlone || !surroundings.IsAbed(state, together: false))
        {
            return OpStatus.Forbidden;
        }

        this.DozeLocked(state);
        return OpStatus.Ok;
    }

    /// <summary>Adds this world's sleepers to the host's count.</summary>
    public void Count(bool together, ref NightCount count)
    {
        lock (gate)
        {
            foreach (KeyValuePair<ulong, PlayerState> pair in players)
            {
                PlayerState state = pair.Value;
                bool abed = surroundings.IsAbed(state, together);
                bool dozing = state.NightSleep == NightSleepState.Dozing;
                count = new NightCount(
                    count.Abed + (abed ? 1 : 0), count.Dozing + (dozing ? 1 : 0), count.IsDisturbed || (dozing && !abed));
            }
        }
    }

    /// <summary>Everyone abed falls asleep.</summary>
    public void DozeAll()
    {
        lock (gate)
        {
            foreach (KeyValuePair<ulong, PlayerState> pair in players)
            {
                if (surroundings.IsAbed(pair.Value, together: true))
                {
                    this.DozeLocked(pair.Value);
                }
            }
        }
    }

    /// <summary>Ends every sleep that is falling; whoever something came for stands up, the others stay abed.</summary>
    public void Break(bool together)
    {
        lock (gate)
        {
            foreach (KeyValuePair<ulong, PlayerState> pair in players)
            {
                PlayerState state = pair.Value;
                if (state.NightSleep != NightSleepState.Dozing)
                {
                    continue;
                }

                if (!surroundings.IsAbed(state, together))
                {
                    rest.WakeLocked(state);
                }

                news.Tell(state, NightSleepState.Broken);
            }
        }
    }

    /// <summary>Gets the hour a sleeper of this world fell asleep at, once the screen is dark.</summary>
    public bool TryGetDue(out float hour)
    {
        lock (gate)
        {
            foreach (KeyValuePair<ulong, PlayerState> pair in players)
            {
                if (pair.Value.NightSleep == NightSleepState.Dozing && clock.CurrentTick - pair.Value.DozedSinceTick >= tickRate)
                {
                    hour = surroundings.Hour;
                    return true;
                }
            }
        }

        hour = 0f;
        return false;
    }

    /// <summary>Stands the sleepers up on the morning.</summary>
    public void WakeAll()
    {
        lock (gate)
        {
            foreach (KeyValuePair<ulong, PlayerState> pair in players)
            {
                if (pair.Value.NightSleep == NightSleepState.Dozing)
                {
                    rest.WakeLocked(pair.Value);
                    news.Tell(pair.Value, NightSleepState.Morning);
                }
            }
        }
    }

    private void DozeLocked(PlayerState state)
    {
        state.DozedSinceTick = clock.CurrentTick;
        news.Tell(state, NightSleepState.Dozing);
    }
}
