// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Items.Tower;

/// <summary>The rules of the challenge tower that the client knows as well (ADR-225 D1 to D4).</summary>
public static class TowerRules
{
    /// <summary>The tower has no top; this is only the highest floor the wire and the store can name.</summary>
    public const int HighestNamedFloor = ushort.MaxValue;

    /// <summary>A floor's monsters have its number plus this as their level.</summary>
    public const int LevelOffset = 4;

    /// <summary>Every such floor has a boss and, the first time it is passed, a chest.</summary>
    public const int ChestFloors = 5;

    /// <summary>The chest of every such floor holds a gem for certain.</summary>
    public const int SureGemFloors = 10;

    /// <summary>Gets the monster level of <paramref name="floor"/>.</summary>
    public static int LevelOf(int floor) => Math.Min(ushort.MaxValue, Math.Max(1, floor) + LevelOffset);

    /// <summary>Gets whether <paramref name="floor"/> has a boss and a chest.</summary>
    public static bool IsBossFloor(int floor) => floor > 0 && floor % ChestFloors == 0;

    /// <summary>Gets whether the chest of <paramref name="floor"/> holds a gem for certain.</summary>
    public static bool HasSureGem(int floor) => floor > 0 && floor % SureGemFloors == 0;

    /// <summary>Gets whether a run may start on <paramref name="floor"/> after <paramref name="highestPassed"/> was passed.</summary>
    public static bool CanStartAt(int floor, int highestPassed) =>
        floor == 1 || (floor > 1 && floor <= HighestNamedFloor && (floor - 1) % ChestFloors == 0 && floor - 1 <= highestPassed);

    /// <summary>Gets the highest floor a run may start on after <paramref name="highestPassed"/> was passed.</summary>
    public static int HighestStart(int highestPassed)
    {
        int passed = Math.Clamp(highestPassed, 0, HighestNamedFloor - 1);
        return (passed / ChestFloors * ChestFloors) + 1;
    }
}
