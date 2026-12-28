// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Weather;
using Carbon.Maps.Days;

namespace Carbon.Application.World.Sleep;

/// <summary>Takes a world's clock to the next morning (ADR-200 D7). Call under the world lock.</summary>
internal sealed class NightSky(WorldEnvironmentState environment, IWorldClock clock, ushort tickRate, EnvironmentBroadcast broadcast)
{
    public void ToMorningLocked()
    {
        if (environment.IsTimeFrozen)
        {
            return;
        }

        float hour = environment.ComputeTimeOfDayHours(clock.CurrentTick, tickRate);
        environment.AddTimeTicks(NightSleepRules.TicksUntilWake(hour, tickRate), tickRate);
        broadcast.QueueLocked(environment.Snapshot(clock.CurrentTick));
    }
}
