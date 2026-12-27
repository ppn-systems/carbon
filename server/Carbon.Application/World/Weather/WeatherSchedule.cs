// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Maps.Environment;
using Carbon.Maps.Weather;

namespace Carbon.Application.World.Weather;

/// <summary>
/// Gives each period its weather (ADR-091 D1, D2): the Overworld picks one with the secret key, every other world is
/// clear. Without weather rules nothing here changes anything. Call under the world lock.
/// </summary>
internal sealed class WeatherSchedule(
    WeatherRules? rules,
    GameplayEntropy entropy,
    TimeProvider time,
    bool isOverworld,
    WorldEnvironmentState environment,
    IWorldClock clock,
    EnvironmentBroadcast broadcast)
{
    private long _period = long.MinValue;

    // A new period replaces the weather, an admin's /weather included (ADR-091 D2); inside a period nothing is touched.
    public void StepLocked()
    {
        if (rules is null)
        {
            return;
        }

        long period = time.GetUtcNow().ToUnixTimeSeconds() / rules.PeriodSeconds;
        if (period == _period)
        {
            return;
        }

        _period = period;
        WeatherKind weather = isOverworld ? rules.Resolve(entropy.WeatherKey, period) : WeatherKind.Clear;
        bool rains = weather != WeatherKind.Clear;
        if (weather == environment.Weather && rains == environment.ScheduleRains)
        {
            return;
        }

        environment.ScheduleRains = rains;
        environment.SetWeather(weather);
        WorldEnvironmentSnapshot snapshot = environment.Snapshot(clock.CurrentTick);
        broadcast.QueueLocked(in snapshot);
    }
}
