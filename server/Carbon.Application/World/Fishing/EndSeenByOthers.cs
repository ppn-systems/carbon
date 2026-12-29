// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;

namespace Carbon.Application.World.Fishing;

/// <summary>What the others are told of the end of a line (ADR-153 D3).</summary>
internal static class EndSeenByOthers
{
    /// <summary>Gets it from the phase the line was in and how it ended.</summary>
    public static SeenCast Of(FishingPhase before, FishingPhase result) => result switch
    {
        FishingPhase.Caught => SeenCast.Landed,
        // A reel after the bite came too late, or the window ran out.
        FishingPhase.Missed => before == FishingPhase.Bite ? SeenCast.GotAway : SeenCast.Empty,
        FishingPhase.Lost => SeenCast.GotAway,
        // Cancelled, and the same whether a fish was on the hook or not (D2).
        FishingPhase.None or FishingPhase.Waiting or FishingPhase.Bite or FishingPhase.Cancelled or FishingPhase.Fighting or _ => SeenCast.CalledOff,
    };
}
