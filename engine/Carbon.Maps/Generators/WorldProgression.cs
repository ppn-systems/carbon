// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Environment;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Generators;

/// <summary>
/// The clock of a world: hours, days, nights and the moon, computed from the server's tick. How far from the origin a tile
/// counts is <see cref="Topography.ZoneProgression"/>'s.
/// </summary>
public static class WorldProgression
{
    /// <summary>Default starting hour of day (10:00 AM).</summary>
    public const float DefaultStartHour = 10f;

    /// <summary>Real seconds per full 24-hour in-game day cycle (10 real minutes; 25s per in-game hour).</summary>
    public const float DefaultDayLengthSeconds = 600f;

    /// <summary>In-game hour (<c>12:00</c> noon) when the lunar day index increments so nights keep one consistent moon phase.</summary>
    public const float LunarDayBoundaryHour = 12f;

    /// <summary>In-game hour (<c>17:30</c>) when nocturnal world event warnings begin ahead of nightfall.</summary>
    public const float NightEventWarningHour = 17.5f;

    /// <summary>Normalizes any finite hour value into <c>[0, 24)</c>.</summary>
    public static float NormalizeHour(float hour) => DeterministicMath.WrapHour(hour);

    /// <summary>
    /// Computes cumulative elapsed world hours since day 1 <c>00:00</c> from authoritative server tick and offset (ADR-068).
    /// </summary>
    public static double ComputeTotalElapsedHours(
        ulong serverTick,
        long timeOffsetTicks,
        ushort tickRate,
        float startHour = DefaultStartHour,
        float dayLengthSeconds = DefaultDayLengthSeconds)
    {
        if (tickRate == 0 || dayLengthSeconds <= 0f)
        {
            return NormalizeHour(startHour);
        }

        long effectiveTicks = unchecked((long)serverTick + timeOffsetTicks);
        double elapsedSeconds = effectiveTicks / (double)tickRate;
        return startHour + (elapsedSeconds * 24.0 / dayLengthSeconds);
    }

    /// <summary>
    /// Computes the 1-based calendar day number (<c>1, 2, ...</c>) from authoritative server tick and offset (ADR-068).
    /// </summary>
    public static int ComputeDayNumber(
        ulong serverTick,
        long timeOffsetTicks,
        ushort tickRate,
        float startHour = DefaultStartHour,
        float dayLengthSeconds = DefaultDayLengthSeconds)
    {
        double totalHours = ComputeTotalElapsedHours(serverTick, timeOffsetTicks, tickRate, startHour, dayLengthSeconds);
        return Math.Max(1, (int)Math.Floor(totalHours / 24.0) + 1);
    }

    /// <summary>
    /// Computes the 0-based lunar day index rolling over at <see cref="LunarDayBoundaryHour"/> (<c>12:00</c> noon) so
    /// an entire night (<c>19:00..05:00</c>) keeps one consistent moon phase and world event (ADR-068).
    /// </summary>
    public static int ComputeLunarDayIndex(
        ulong serverTick,
        long timeOffsetTicks,
        ushort tickRate,
        float startHour = DefaultStartHour,
        float dayLengthSeconds = DefaultDayLengthSeconds)
    {
        double totalHours = ComputeTotalElapsedHours(serverTick, timeOffsetTicks, tickRate, startHour, dayLengthSeconds);
        return Math.Max(0, (int)Math.Floor((totalHours - LunarDayBoundaryHour) / 24.0));
    }

    /// <summary>Maps a lunar day index to the 8-day lunar cycle (<see cref="MoonPhase"/>).</summary>
    public static MoonPhase ComputeMoonPhase(int lunarDayIndex)
    {
        int wrapped = ((lunarDayIndex % 8) + 8) % 8;
        return (MoonPhase)wrapped;
    }

    /// <summary>
    /// Computes deterministic synchronized in-game hour (<c>[0, 24)</c>) from authoritative server tick.
    /// </summary>
    public static float ComputeTimeOfDayHours(
        ulong serverTick,
        ushort tickRate,
        float startHour = DefaultStartHour,
        float dayLengthSeconds = DefaultDayLengthSeconds) =>
        ComputeTimeOfDayHours(serverTick, 0L, isTimeFrozen: false, startHour, tickRate, startHour, dayLengthSeconds);

    /// <summary>
    /// Computes deterministic synchronized in-game hour (<c>[0, 24)</c>) including admin clock offsets and freeze state.
    /// Shared across server simulation and desktop atmospheric rendering (DDD SSOT).
    /// </summary>
    public static float ComputeTimeOfDayHours(
        ulong serverTick,
        long timeOffsetTicks,
        bool isTimeFrozen,
        float frozenHour,
        ushort tickRate,
        float startHour = DefaultStartHour,
        float dayLengthSeconds = DefaultDayLengthSeconds)
    {
        if (isTimeFrozen)
        {
            return NormalizeHour(frozenHour);
        }

        if (tickRate == 0 || dayLengthSeconds <= 0f)
        {
            return NormalizeHour(startHour);
        }

        long effectiveTicks = unchecked((long)serverTick + timeOffsetTicks);
        double elapsedSeconds = effectiveTicks / (double)tickRate;
        double hours = (startHour + (elapsedSeconds * 24.0 / dayLengthSeconds)) % 24.0;
        float result = hours < 0.0 ? (float)(hours + 24.0) : (float)hours;
        return result >= 24f ? 0f : result;
    }

    /// <summary>
    /// Computes the tick offset needed for <paramref name="currentTick"/> to display <paramref name="targetHour"/>
    /// while preserving the current calendar day (and thus lunar progression).
    /// </summary>
    public static long ComputeTimeOffsetTicksForHour(
        float targetHour,
        ulong currentTick,
        long currentTimeOffsetTicks,
        ushort tickRate,
        float startHour = DefaultStartHour,
        float dayLengthSeconds = DefaultDayLengthSeconds)
    {
        if (tickRate == 0 || dayLengthSeconds <= 0f)
        {
            return currentTimeOffsetTicks;
        }

        double currentTotalHours = ComputeTotalElapsedHours(currentTick, currentTimeOffsetTicks, tickRate, startHour, dayLengthSeconds);
        int currentDayIndex = Math.Max(0, (int)Math.Floor(currentTotalHours / 24.0));
        float normalized = NormalizeHour(targetHour);
        double targetTotalHours = (currentDayIndex * 24.0) + normalized;
        double desiredHoursAhead = targetTotalHours - startHour;
        double ticksPerDay = dayLengthSeconds * tickRate;
        long targetEffectiveTick = (long)Math.Round(desiredHoursAhead / 24.0 * ticksPerDay);
        return targetEffectiveTick - unchecked((long)currentTick);
    }

    /// <summary>Returns <c>true</c> during nocturnal empowerment hours (<c>19:00..05:00</c>).</summary>
    public static bool IsNightHour(float hour)
    {
        float h = ((hour % 24f) + 24f) % 24f;
        return h >= 19.0f || h < 5.0f;
    }
}
