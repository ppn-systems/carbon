// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Persistence.Progression;

/// <summary>A character's challenge tower progress (<c>tower_progress</c>, ADR-095 D8).</summary>
/// <param name="HighestFloor">Highest floor ever cleared.</param>
/// <param name="Week">Week of <paramref name="ClaimedMask"/>.</param>
/// <param name="ClaimedMask">Milestones paid in <paramref name="Week"/>, one bit each.</param>
public readonly record struct TowerProgressRecord(int HighestFloor, int Week, int ClaimedMask)
{
    /// <summary>Gets the milestones already paid in <paramref name="week"/>.</summary>
    public int ClaimedIn(int week) => this.Week == week ? this.ClaimedMask : 0;
}
