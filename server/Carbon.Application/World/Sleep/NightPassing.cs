// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Maps.Days;

namespace Carbon.Application.World.Sleep;

/// <summary>
/// The one owner of a night slept (ADR-200 D10): when a sleeper's night is due it says how long the night was and tells
/// every world that this much time has passed. No tick is run for it. Call on the tick, under no world lock.
/// </summary>
internal sealed class NightPassing(IReadOnlyList<AuthoritativeWorld> worlds)
{
    public void Step()
    {
        for (int i = 0; i < worlds.Count; i++)
        {
            SleepWatch watch = worlds[i].Features.SleepWatch;
            if (!watch.TryGetDue(out PlayerState sleeper, out float hour))
            {
                continue;
            }

            PassedTime passed = new(NightSleepRules.SecondsUntilWake(hour), worlds[i].TickRate);
            for (int k = 0; k < worlds.Count; k++)
            {
                worlds[k].Features.NightSlept.Pass(passed);
            }

            watch.Wake(sleeper);
            return;
        }
    }
}
