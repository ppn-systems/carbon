// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Days;
using Carbon.Maps.Generators;

namespace Carbon.Maps.Days;

/// <summary>Who may sleep until dawn, and how long that night still is (ADR-200 D5, D7).</summary>
public static class NightSleepRules
{
    /// <summary>The hour a sleeper wakes at.</summary>
    public const float WakeHour = 6f;

    /// <summary>
    /// Gets what a player is told: nothing outside a bed or by day, else that the night can be slept through, or the
    /// first reason why not.
    /// </summary>
    public static NightSleepState OfferOf(in SleepCircumstances circumstances) =>
        !circumstances.LiesInBed || !WorldProgression.IsNightHour(circumstances.Hour) ? NightSleepState.None
        : !circumstances.IsAlone ? NightSleepState.OthersHere
        : circumstances.IsBloodMoon ? NightSleepState.BloodMoon
        : circumstances.IsTimeFrozen ? NightSleepState.TimeFrozen
        : circumstances.IsHunted ? NightSleepState.Hunted
        : NightSleepState.Offered;

    /// <summary>
    /// Gets the length of the night in whole real seconds, from <paramref name="hour"/> to the next
    /// <see cref="WakeHour"/>, never short of it. The only rounding of a night: clocks, ticked work and fields count this.
    /// </summary>
    public static long SecondsUntilWake(float hour)
    {
        float hours = WorldProgression.NormalizeHour(WakeHour - hour);
        return (long)Math.Ceiling((hours <= 0f ? 24f : hours) * (WorldProgression.DefaultDayLengthSeconds / 24f));
    }

    /// <summary>Gets the same night in ticks.</summary>
    public static long TicksUntilWake(float hour, ushort tickRate) => SecondsUntilWake(hour) * tickRate;
}
