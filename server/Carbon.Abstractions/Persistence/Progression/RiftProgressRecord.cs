// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Persistence.Progression;

/// <summary>A character's rift progress (<c>rift_progress</c>, ADR-106 D9).</summary>
/// <param name="BestTier">Highest tier ever cleared.</param>
/// <param name="Day">UTC day of <paramref name="Taken"/>.</param>
/// <param name="Taken">Rewards taken on <paramref name="Day"/>.</param>
public readonly record struct RiftProgressRecord(int BestTier, int Day, int Taken)
{
    /// <summary>Gets the rewards already taken on <paramref name="day"/>.</summary>
    public int TakenOn(int day) => this.Day == day ? this.Taken : 0;

    /// <summary>Combines two copies of one character's progress; neither the tier nor a day's count ever goes back.</summary>
    public RiftProgressRecord Merge(in RiftProgressRecord other)
    {
        int day = System.Math.Max(this.Day, other.Day);
        return new RiftProgressRecord(
            System.Math.Max(this.BestTier, other.BestTier),
            day,
            System.Math.Max(this.TakenOn(day), other.TakenOn(day)));
    }
}
