// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Weather;
using Carbon.Maps.Days;

namespace Carbon.Application.World.Persistence.WorldState;

/// <summary>The day and the sky of one world as they are kept: taken from the world and put back. Call under the world lock.</summary>
internal sealed class ClockedSky(
    WorldEnvironmentState environment,
    IWorldClock clock,
    ushort tickRate,
    WeatherSchedule weather,
    NightState night)
{
    public WorldClockState CaptureLocked() => environment.Capture(clock.CurrentTick, tickRate, weather.SecondsLeftLocked());

    public void RestoreLocked(in WorldClockState kept)
    {
        environment.Restore(in kept, clock.CurrentTick, tickRate);
        weather.HoldLocked(kept.WeatherSecondsLeft);

        night.ResumeLocked();
    }
}
