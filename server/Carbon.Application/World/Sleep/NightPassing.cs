// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Maps.Days;

namespace Carbon.Application.World.Sleep;

/// <summary>
/// The one owner of a night slept (ADR-200 D10): when a sleeper's night is due it says how long the night was and tells
/// every world that this much time has passed. No tick is run for it. Call on the tick, under no world lock.
/// </summary>
/// <param name="watches">Who may be falling asleep, one of each world.</param>
/// <param name="nights">What passes a night, one of each world.</param>
/// <param name="tickRate">World ticks per second.</param>
internal sealed class NightPassing(SleepWatch[] watches, WorldNight[] nights, ushort tickRate)
{
    /// <summary>Makes the owner of the nights of these worlds.</summary>
    public static NightPassing Over(IReadOnlyList<AuthoritativeWorld> all)
    {
        SleepWatch[] watches = new SleepWatch[all.Count];
        WorldNight[] nights = new WorldNight[all.Count];
        for (int i = 0; i < all.Count; i++)
        {
            watches[i] = all[i].Features.SleepWatch;
            nights[i] = all[i].Features.NightSlept;
        }

        return new NightPassing(watches, nights, all[0].TickRate);
    }

    public void Step()
    {
        for (int i = 0; i < watches.Length; i++)
        {
            if (!watches[i].TryGetDue(out PlayerState sleeper, out float hour))
            {
                continue;
            }

            PassedTime passed = new(NightSleepRules.SecondsUntilWake(hour), tickRate);
            for (int k = 0; k < nights.Length; k++)
            {
                nights[k].Pass(passed);
            }

            watches[i].Wake(sleeper);
            return;
        }
    }
}
