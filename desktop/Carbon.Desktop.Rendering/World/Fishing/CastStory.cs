// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Desktop.Rendering.World.Fishing.Painters;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>
/// The story of a cast, as a pure function: from the phase the server said before, the one it says now and how long ago,
/// which moment it is and how far along. Every painter, the pose and the sound read this and nothing else about time.
/// </summary>
internal static class CastStory
{
    /// <summary>The rod going back before the whip.</summary>
    public const float WindSeconds = 0.14f;

    /// <summary>The float's arc from the tip to the water.</summary>
    public const float FlightSeconds = 0.45f;

    /// <summary>How soon after a bite the line is taut.</summary>
    public const float TautSeconds = 0.15f;

    /// <summary>The share of the lift in which the shadow is drawn in, before the fish breaks the water.</summary>
    public const float BreakShare = 0.34f;

    /// <summary>From the catch to the fish above the head.</summary>
    public const float LiftSeconds = 0.75f;

    /// <summary>How long a catch is held up.</summary>
    public const float HoldSeconds = 1.4f;

    public const float EmptySeconds = 0.7f;
    public const float SnapSeconds = 1.1f;
    public const float CalledOffSeconds = 0.6f;

    // Where an end that may not move stands.
    private const float StillShare = 0.5f;

    /// <summary>Gets the seconds from the cast until the float is seen on the water.</summary>
    public static float LandsAfter(bool still) => still ? 0f : WindSeconds + FlightSeconds;

    /// <summary>Gets the seconds from the catch until the fish is seen to break the water.</summary>
    public static float BreaksAfter(bool still) => still ? 0f : BreakShare * LiftSeconds;

    /// <summary>Gets the moment of a cast.</summary>
    /// <param name="before">The phase before the one the server says now.</param>
    /// <param name="now">The phase now.</param>
    /// <param name="age">Seconds since it was said.</param>
    /// <param name="seed">The float's seed, for its nibbles.</param>
    /// <param name="still">Whether motion is reduced.</param>
    public static CastBeat Of(FishingPhase before, FishingPhase now, float age, uint seed, bool still) => now switch
    {
        FishingPhase.Waiting => Waiting(age, seed, still),
        FishingPhase.Bite => new CastBeat(CastMoment.Bite, still ? 1f : Math.Min(1f, age / TautSeconds), age),
        FishingPhase.Fighting => new CastBeat(CastMoment.Fight, 1f, age),
        FishingPhase.Caught => Caught(age, still),
        FishingPhase.Missed when before == FishingPhase.Bite => End(CastMoment.Snap, age, SnapSeconds, still),
        FishingPhase.Missed => End(CastMoment.Empty, age, EmptySeconds, still),
        FishingPhase.Lost => End(CastMoment.Snap, age, SnapSeconds, still),
        FishingPhase.Cancelled => End(CastMoment.CalledOff, age, CalledOffSeconds, still),
        FishingPhase.None or _ => default,
    };

    private static CastBeat Waiting(float age, uint seed, bool still)
    {
        float lands = LandsAfter(still);
        if (age < lands)
        {
            return new CastBeat(CastMoment.Throw, age / lands, age);
        }

        return !still && NibbleSchedule.TryAt(age, seed, out float into)
            ? new CastBeat(CastMoment.Nibble, into / NibbleSchedule.Seconds, age - lands)
            : new CastBeat(CastMoment.Wait, 0f, age - lands);
    }

    private static CastBeat Caught(float age, bool still)
    {
        // With motion reduced the fish does not leap: it is in the hands at once.
        float lift = still ? 0f : LiftSeconds;
        if (age < lift)
        {
            return new CastBeat(CastMoment.Lift, age / lift, age);
        }

        float held = age - lift;
        return held < HoldSeconds ? new CastBeat(CastMoment.Hold, held / HoldSeconds, held) : default;
    }

    private static CastBeat End(CastMoment moment, float age, float lasts, bool still) =>
        age < lasts ? new CastBeat(moment, still ? StillShare : age / lasts, still ? lasts * StillShare : age) : default;
}
