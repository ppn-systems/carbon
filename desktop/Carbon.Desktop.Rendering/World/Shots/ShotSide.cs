// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>
/// Whose shot it is, read from its number: heroes have the numbers below <see cref="FirstMonsterNumber"/>, because the cast
/// packet carries one digit, and monsters the others. The packet names no owner, so this is the one place that says it.
/// </summary>
internal static class ShotSide
{
    /// <summary>The first number of a monster's shot.</summary>
    public const ushort FirstMonsterNumber = 10;

    /// <summary>Gets whether the shot of this number is a monster's.</summary>
    public static bool IsMonsters(ushort number) => number >= FirstMonsterNumber;
}
