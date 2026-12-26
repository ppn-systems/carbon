// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Time;

namespace Carbon.Combat.Statuses;

/// <summary>The time of a running effect, in simulation ticks.</summary>
/// <param name="RemainingTicks">Time left.</param>
/// <param name="DurationTicks">Full duration of the latest application, for the client's duration ring.</param>
/// <param name="TicksUntilNextPulse">Countdown to the next pulse; 0 before the effect is in a set.</param>
public readonly record struct StatusTimer(uint RemainingTicks, uint DurationTicks, uint TicksUntilNextPulse)
{
    /// <summary>Converts seconds to whole simulation ticks, at least one tick for any positive value.</summary>
    /// <param name="seconds">Seconds.</param>
    /// <param name="tickRate">Ticks per second.</param>
    public static uint ToTicks(float seconds, ushort tickRate) =>
        seconds <= 0f ? 0U : Math.Max(1U, (uint)SimulationTicks.Nearest(seconds, tickRate));

    /// <summary>Gets <see cref="RemainingTicks"/> in milliseconds.</summary>
    public uint RemainingMs(ushort tickRate) => ToMs(this.RemainingTicks, tickRate);

    /// <summary>Gets <see cref="DurationTicks"/> in milliseconds.</summary>
    public uint DurationMs(ushort tickRate) => ToMs(this.DurationTicks, tickRate);

    /// <summary>Gets the timer one tick later, and whether a pulse is due on this tick.</summary>
    /// <param name="pulseIntervalTicks">Ticks between pulses; 0 for none.</param>
    /// <param name="pulses">Whether the effect pulses now.</param>
    public StatusTimer Advance(uint pulseIntervalTicks, out bool pulses)
    {
        uint countdown = this.TicksUntilNextPulse;
        pulses = pulseIntervalTicks > 0 && countdown <= 1;
        if (pulseIntervalTicks > 0)
        {
            countdown = pulses ? pulseIntervalTicks : countdown - 1;
        }

        return new StatusTimer(this.RemainingTicks > 0 ? this.RemainingTicks - 1 : 0, this.DurationTicks, countdown);
    }

    private static uint ToMs(uint ticks, ushort tickRate) => (uint)Math.Min(uint.MaxValue, ticks * 1000UL / tickRate);
}
