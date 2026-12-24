// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.Attacks;

/// <summary>
/// How early an attack input may arrive before the swing cooldown ends and still land. A held button re-sends when the
/// swing animation ends, so the window covers the longest one; without it every second input is dropped.
/// </summary>
public static class AttackInputBuffer
{
    /// <summary>Seconds before the end of the cooldown from which an input waits for it.</summary>
    public const float Seconds = 0.45f;
}
