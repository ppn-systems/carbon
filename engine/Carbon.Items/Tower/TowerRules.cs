// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Items.Tower;

/// <summary>Fixed rules of the challenge tower (ADR-095 D1, D3, D5).</summary>
public static class TowerRules
{
    /// <summary>Highest floor.</summary>
    public const int FloorCount = 30;

    /// <summary>Floors between two milestones; every such floor has a boss.</summary>
    public const int MilestoneFloors = 5;

    /// <summary>Number of milestones.</summary>
    public const int MilestoneCount = FloorCount / MilestoneFloors;

    /// <summary>How long a climber stays on the top floor after it is cleared, before the run ends.</summary>
    public const int FarewellSeconds = 4;

    /// <summary>Gets whether <paramref name="floor"/> has a boss.</summary>
    public static bool IsBossFloor(int floor) => floor % MilestoneFloors == 0;

    /// <summary>Gets whether a run may start on <paramref name="floor"/> after <paramref name="highestCleared"/> was cleared.</summary>
    public static bool CanStartAt(int floor, int highestCleared) =>
        floor == 1 || (floor > 1 && floor <= FloorCount && (floor - 1) % MilestoneFloors == 0 && floor - 1 <= highestCleared);

    /// <summary>Gets the week of <paramref name="now"/>; weeks change at 00:00 UTC on Monday.</summary>
    public static int WeekOf(DateTimeOffset now)
    {
        // 1970-01-01 was a Thursday, so three days are added to put the boundary on Monday.
        long days = now.ToUnixTimeSeconds() / 86_400L;
        return (int)((days + 3L) / 7L);
    }
}
