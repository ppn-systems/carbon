// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Application.World.Core;
using Carbon.Application.World.Entropy;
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

    // Until this second the weather a world was left in stays (ADR-200 D3); 0 when nothing is held.
    private long _heldUntil;

    // A new period replaces the weather, an admin's /weather included (ADR-091 D2); inside a period nothing is touched.
    public void StepLocked()
    {
        if (rules is null)
        {
            return;
        }

        long now = time.GetUtcNow().ToUnixTimeSeconds();
        if (_heldUntil != 0 && now >= _heldUntil)
        {
            _heldUntil = 0;
            _period = long.MinValue;
        }

        long period = now / rules.PeriodSeconds;
        if (period == _period)
        {
            return;
        }

        _period = period;
        WeatherKind scheduled = isOverworld ? rules.Resolve(entropy.WeatherKey, period) : WeatherKind.Clear;
        WeatherKind weather = _heldUntil == 0 ? scheduled : environment.Weather;

        // Crops count the rain of the timetable, held weather or not.
        bool rains = scheduled != WeatherKind.Clear;
        if (weather == environment.Weather && rains == environment.ScheduleRains)
        {
            return;
        }

        environment.ScheduleRains = rains;
        environment.SetWeather(weather);
        WorldEnvironmentSnapshot snapshot = environment.Snapshot(clock.CurrentTick);
        broadcast.QueueLocked(in snapshot);
    }

    /// <summary>Gets how long the present weather still lasts, or 0 without a timetable.</summary>
    public int SecondsLeftLocked()
    {
        if (rules is null)
        {
            return 0;
        }

        long now = time.GetUtcNow().ToUnixTimeSeconds();
        return now < _heldUntil ? (int)(_heldUntil - now) : rules.SecondsLeft(now);
    }

    /// <summary>Keeps the present weather for <paramref name="seconds"/>, then the timetable goes on.</summary>
    public void HoldLocked(int seconds)
    {
        _heldUntil = seconds > 0 ? time.GetUtcNow().ToUnixTimeSeconds() + seconds : 0;
        _period = long.MinValue;
    }
}
