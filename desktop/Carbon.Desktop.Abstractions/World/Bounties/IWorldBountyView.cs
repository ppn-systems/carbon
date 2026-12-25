// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Bounties;

/// <summary>
/// Read-only query port for the daily bounty board (ADR-077).
/// </summary>
public interface IWorldBountyView
{
    /// <summary>Gets the latest cached daily bounty board snapshot.</summary>
    BountyBoardView BountyBoard => BountyBoardView.Empty;

    /// <summary>Gets the day all boards share, which no command of a world moves, or <see langword="null"/>.</summary>
    int? BountyClockDay => null;

    /// <summary>Gets the hour of that day in <c>[0, 24)</c>, or <see langword="null"/>.</summary>
    float? BountyClockHour => null;
}
