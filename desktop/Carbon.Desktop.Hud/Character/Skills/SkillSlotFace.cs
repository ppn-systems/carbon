// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>
/// What a skill slot shows: ready, with its key and cost, or waiting, with one number in the middle and nothing else.
/// </summary>
internal static class SkillSlotFace
{
    /// <summary>A wait of this long or less is over for the eye.</summary>
    internal const float WaitFloor = 0.02f;

    /// <summary>Gets whether the slot of a skill with <paramref name="cooldown"/> seconds left is waiting.</summary>
    internal static bool IsWaiting(float cooldown) => cooldown > WaitFloor;

    /// <summary>
    /// Writes the number of a wait into <paramref name="buffer"/>: whole seconds, rounded up, and under one second one digit
    /// after the point. Nothing when the slot is not waiting.
    /// </summary>
    /// <returns>The written part of <paramref name="buffer"/>.</returns>
    internal static ReadOnlySpan<char> Number(float cooldown, Span<char> buffer)
    {
        if (!IsWaiting(cooldown))
        {
            return [];
        }

        // The small margin keeps a wait of exactly 0.3 s from reading 0.4.
        int tenths = Math.Max(1, (int)MathF.Ceiling((cooldown * 10f) - 0.001f));
        if (tenths < 10)
        {
            return buffer[..GameText.Numbers.Fraction(tenths / 10d, 1, buffer)];
        }

        int seconds = (int)MathF.Ceiling(cooldown - 0.001f);
        return buffer[..GameText.Numbers.Quantity(seconds, buffer)];
    }
}
