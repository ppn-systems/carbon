// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Combat;

/// <summary>Which burst an announced attack shows when it strikes, and for how long (ADR-158).</summary>
public static class StrikeBursts
{
    /// <summary>Seconds a burst lasts from the strike.</summary>
    public const float Seconds = 0.24f;

    /// <summary>Gets the burst of <paramref name="attack"/>, or <see cref="StrikeBurst.None"/> before and after it.</summary>
    /// <param name="attack">The announced attack.</param>
    /// <param name="drawsBow">Whether the attacker has a bow to release.</param>
    public static StrikeBurst Of(in AttackPhaseView attack, bool drawsBow) =>
        attack.StrikeSeconds is not (>= 0f and < Seconds)
            ? StrikeBurst.None
            : attack.Way switch
            {
                BlowWay.Slam => StrikeBurst.Ground,
                BlowWay.Spell => StrikeBurst.Hands,
                BlowWay.Shot => drawsBow ? StrikeBurst.Bow : StrikeBurst.None,
                BlowWay.Swing or BlowWay.Leap => StrikeBurst.None,
                _ => StrikeBurst.None,
            };
}
