// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Characters;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Where a rider is and how they hold themselves this frame: on the seat, a moment behind the animal's back, leaning at
/// the gallop, part way up or down while getting on or off, or on their way off a thrown saddle. A pure function.
/// </summary>
/// <param name="Foot">The foot point to draw the rider at.</param>
/// <param name="Clip">The clip they hold, or <see langword="null"/> for their own.</param>
/// <param name="Tilt">Their forward lean in radians.</param>
internal readonly record struct RiderPlace(Vector2 Foot, string? Clip, float Tilt)
{
    /// <summary>The clip of the front and back views.</summary>
    public const string RideClip = "ride";

    /// <summary>The clip of a rider seen from the side.</summary>
    public const string RideSideClip = "ride_side";

    /// <summary>The clip of a thrown rider who sits where they landed.</summary>
    public const string SitClip = "sit";

    /// <summary>World units a rider may trail the animal's back by.</summary>
    public const float BounceSlack = 0.9f;

    // How far behind the saddle a thrown rider's arc bulges.
    private const float ThrowBack = 6f;

    /// <summary>Gets the place of a rider.</summary>
    /// <param name="input">This frame.</param>
    public static RiderPlace Of(in RiderPlaceInput input)
    {
        ArgumentNullException.ThrowIfNull(input.Mount);
        float sign = input.Mirrored ? -1f : 1f;
        float dip = input.Change?.Dip ?? 0f;
        bool side = input.View == RigView.Side;
        float seated = input.Change?.Seated ?? (input.Carries ? 1f : 0f);

        // The rider follows the back a moment late, but never comes further than a unit off the seat.
        float back = Math.Clamp(input.BackLate, input.BackNow - BounceSlack, input.BackNow + BounceSlack);
        float lean = input.Carries && input.Galloping && side ? sign * RiderSeat.GallopLean : 0f;
        float scale = input.Mount.Behind.WorldHeight / input.Mount.Behind.DesignHeight;
        Vector2 seat = input.Ground + (RiderSeat.Of(input.Mount, input.View, input.Mirrored) * scale) + new Vector2(0f, back + dip);
        Vector2 foot = Vector2.Lerp(input.Ground, RiderSeat.FootUnder(seat, lean), seated) - new Vector2(0f, input.Change?.Hop ?? 0f);

        bool thrown = input.Change is { Kind: MountChangeKind.Thrown };
        if (thrown)
        {
            foot.X -= sign * ThrowBack * MathF.Sin(MathF.PI * (1f - seated));
        }

        string? clip = seated > 0f ? (side ? RideSideClip : RideClip) : null;
        if (thrown && input.Change!.Value.Sitting)
        {
            clip = SitClip;
        }

        return new RiderPlace(foot, clip, lean);
    }
}
