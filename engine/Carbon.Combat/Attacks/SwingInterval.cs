// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Combat.Attacks;

/// <summary>How long a player waits between two swings of a weapon.</summary>
public static class SwingInterval
{
    /// <summary>
    /// Gets the ticks between two swings: the larger of 10 and half of the tick rate, divided by the speed of the
    /// weapon (never slower than 1), and never below 5. Not whole: the caller carries the share of a tick.
    /// </summary>
    /// <param name="tickRate">Simulation tick rate.</param>
    /// <param name="attackSpeed">Attack speed multiplier.</param>
    /// <returns>Ticks.</returns>
    public static float Ticks(int tickRate, float attackSpeed)
    {
        float baseTicks = Math.Max(10, tickRate / 2);
        float speed = attackSpeed >= 1f ? attackSpeed : 1f;
        return MathF.Max(5f, baseTicks / speed);
    }
}
