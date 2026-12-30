// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Shots.Shapes;

/// <summary>
/// The numbers of shots: heroes have those below <see cref="FirstMonsterNumber"/>, because the cast packet carries one
/// digit, and monsters the others. It says which drawing stands in for a number without a row; whose side a shot is on
/// comes from the server with the shot (ADR-169).
/// </summary>
internal static class ShotSide
{
    /// <summary>The first number of a monster's shot.</summary>
    public const ushort FirstMonsterNumber = 10;

    /// <summary>Gets whether the shot of this number is a monster's.</summary>
    public static bool IsMonsters(ushort number) => number >= FirstMonsterNumber;
}
