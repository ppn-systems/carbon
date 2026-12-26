// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;

namespace Carbon.Maps.Travel;

/// <summary>How long each journey by hand is prepared and how far one may drift while at it (ADR-187 D1, D2).</summary>
/// <param name="WaystoneSeconds">Seconds before a waystone journey starts.</param>
/// <param name="RecallSeconds">Seconds before a recall by scroll starts.</param>
/// <param name="BalloonSeconds">Seconds before a balloon journey starts.</param>
/// <param name="BreakDistance">World units a traveller may drift before the preparation breaks.</param>
public sealed record JourneyTimings(float WaystoneSeconds, float RecallSeconds, float BalloonSeconds, float BreakDistance)
{
    /// <summary>Gets the values that ship, for a catalog that names none.</summary>
    public static JourneyTimings Shipped { get; } = new(5f, 5f, 2f, 4f);

    /// <summary>Returns the same values when every one of them is positive.</summary>
    /// <exception cref="InvalidDataException">A value is zero, negative or not a number.</exception>
    public JourneyTimings Validated() =>
        this.WaystoneSeconds > 0f && this.RecallSeconds > 0f && this.BalloonSeconds > 0f && this.BreakDistance > 0f
            ? this
            : throw new InvalidDataException("worlds.json journeys must name positive times and a positive break distance.");
}
