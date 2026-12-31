// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.World.Fishing.Painters;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>
/// What was told of another's cast, as the story of one's own (ADR-153 D8): a pure function of the cast and its age, with
/// nothing remembered for each player.
/// </summary>
internal static class SeenCastStory
{
    /// <summary>How long a landed or lost fish is first seen on the hook: the bite nobody was told of.</summary>
    public const float BiteSeconds = 0.5f;

    /// <summary>Gets the cast as <see cref="CastStory"/> reads it.</summary>
    /// <param name="cast">What was last told.</param>
    /// <param name="still">Whether motion is reduced.</param>
    public static CastReport Of(in RemoteCast cast, bool still)
    {
        float age = cast.Age;
        return cast.Cast switch
        {
            SeenCast.Thrown => At(in cast, FishingPhase.None, FishingPhase.Waiting, age),
            // Found lying: past its flight and its landing ring from the first frame.
            SeenCast.Lying => At(in cast, FishingPhase.Waiting, FishingPhase.Waiting, age + CastStory.LandsAfter(still) + FishingWaterPainter.LandingSeconds),
            SeenCast.Fighting => At(in cast, FishingPhase.Bite, FishingPhase.Fighting, age),
            // The contest was seen: its end needs no bite before it.
            SeenCast.Landed when cast.AfterFight => At(in cast, FishingPhase.Fighting, FishingPhase.Caught, age) with { ItemId = cast.ItemId, Size = cast.Size },
            SeenCast.GotAway when cast.AfterFight => At(in cast, FishingPhase.Fighting, FishingPhase.Lost, age),
            SeenCast.Landed or SeenCast.GotAway when age < BiteSeconds => At(in cast, FishingPhase.Waiting, FishingPhase.Bite, age),
            SeenCast.Landed => At(in cast, FishingPhase.Bite, FishingPhase.Caught, age - BiteSeconds) with { ItemId = cast.ItemId, Size = cast.Size },
            SeenCast.GotAway => At(in cast, FishingPhase.Bite, FishingPhase.Missed, age - BiteSeconds),
            SeenCast.Empty => At(in cast, FishingPhase.Waiting, FishingPhase.Missed, age),
            SeenCast.CalledOff => At(in cast, FishingPhase.Waiting, FishingPhase.Cancelled, age),
            SeenCast.None or _ => default,
        };
    }

    /// <summary>Gets the moment that shows of it.</summary>
    public static CastMoment MomentOf(in RemoteCast cast, bool still)
    {
        CastReport report = Of(in cast, still);
        return CastStory.Of(report.Before, report.Now, report.Age, NibbleSchedule.SeedOf(report.TileX, report.TileY), still).Moment;
    }

    private static CastReport At(in RemoteCast cast, FishingPhase before, FishingPhase now, float age) =>
        new(before, now, age, cast.TileX, cast.TileY, ItemId: 0U);
}
