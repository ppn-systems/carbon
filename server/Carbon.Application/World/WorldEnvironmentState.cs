// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Contracts.Maps;
using Carbon.Maps.Generators;

namespace Carbon.Application.World;

/// <summary>
/// Server-authoritative world day-time offset, freeze toggle, and atmospheric weather state (ADR-065).
/// Kept inside <see cref="AuthoritativeWorld"/> under <c>_gate</c> so time controls never mutate the monotonic tick counter.
/// </summary>
internal sealed class WorldEnvironmentState
{
    public long TimeOffsetTicks { get; private set; }

    public bool IsTimeFrozen { get; private set; }

    public float FrozenHour { get; private set; } = WorldProgression.DefaultStartHour;

    public WeatherKind Weather { get; private set; } = WeatherKind.Clear;

    public float RainIntensity { get; private set; }

    /// <summary>Computes normalized in-game hour <c>[0, 24)</c> matching client atmospheric lighting.</summary>
    public float ComputeTimeOfDayHours(ulong serverTick, ushort tickRate)
    {
        if (this.IsTimeFrozen)
        {
            return NormalizeHour(this.FrozenHour);
        }

        long effectiveTick = unchecked((long)serverTick + this.TimeOffsetTicks);
        if (tickRate == 0 || WorldProgression.DefaultDayLengthSeconds <= 0f)
        {
            return WorldProgression.DefaultStartHour;
        }

        double elapsedSeconds = effectiveTick / (double)tickRate;
        double hours = (WorldProgression.DefaultStartHour + (elapsedSeconds * 24.0 / WorldProgression.DefaultDayLengthSeconds)) % 24.0;
        return hours < 0.0 ? (float)(hours + 24.0) : (float)hours;
    }

    /// <summary>Sets the world clock to <paramref name="targetHour"/> while preserving Freeze state if active.</summary>
    public void SetTimeOfDayHours(float targetHour, ulong currentTick, ushort tickRate)
    {
        float normalized = NormalizeHour(targetHour);
        if (this.IsTimeFrozen)
        {
            this.FrozenHour = normalized;
            return;
        }

        double desiredHoursAhead = normalized - WorldProgression.DefaultStartHour;
        double ticksPerDay = WorldProgression.DefaultDayLengthSeconds * tickRate;
        long targetEffectiveTick = (long)Math.Round(desiredHoursAhead / 24.0 * ticksPerDay);
        this.TimeOffsetTicks = targetEffectiveTick - unchecked((long)currentTick);
    }

    /// <summary>Shifts the world clock forward or backward by <paramref name="deltaTicks"/>.</summary>
    public void AddTimeTicks(long deltaTicks, ushort tickRate)
    {
        if (this.IsTimeFrozen && tickRate > 0)
        {
            double deltaHours = deltaTicks / (double)tickRate * (24.0 / WorldProgression.DefaultDayLengthSeconds);
            this.FrozenHour = NormalizeHour((float)(this.FrozenHour + deltaHours));
            return;
        }

        this.TimeOffsetTicks = unchecked(this.TimeOffsetTicks + deltaTicks);
    }

    /// <summary>Freezes or resumes day-night progression at the current visual hour.</summary>
    public void SetFreeze(bool freeze, ulong currentTick, ushort tickRate)
    {
        if (freeze == this.IsTimeFrozen)
        {
            return;
        }

        if (freeze)
        {
            this.FrozenHour = this.ComputeTimeOfDayHours(currentTick, tickRate);
            this.IsTimeFrozen = true;
        }
        else
        {
            float resumeHour = this.FrozenHour;
            this.IsTimeFrozen = false;
            this.SetTimeOfDayHours(resumeHour, currentTick, tickRate);
        }
    }

    /// <summary>Updates the atmospheric weather preset and normalized rain intensity.</summary>
    public void SetWeather(WeatherKind weather)
    {
        this.Weather = weather;
        this.RainIntensity = weather switch
        {
            WeatherKind.Rain => 0.7f,
            WeatherKind.Thunder => 1f,
            WeatherKind.Clear or _ => 0f,
        };
    }

    /// <summary>Captures a wire-ready snapshot stamped at <paramref name="serverTick"/>.</summary>
    public WorldEnvironmentSnapshot Snapshot(ulong serverTick) =>
        new(
            this.TimeOffsetTicks,
            this.IsTimeFrozen,
            this.FrozenHour,
            this.Weather,
            this.RainIntensity,
            serverTick);

    private static float NormalizeHour(float hour)
    {
        float h = ((hour % 24f) + 24f) % 24f;
        return h >= 24f ? 0f : h;
    }
}
