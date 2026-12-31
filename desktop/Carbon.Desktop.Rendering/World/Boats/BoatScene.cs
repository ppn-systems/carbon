// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>A boat and its sailor's place on it, resolved for one frame.</summary>
/// <param name="Key">The sailor.</param>
/// <param name="Boat">The boat to draw, or <see langword="null"/> when there is none.</param>
/// <param name="Bones">The pose both rigs take, valid until the next frame is prepared.</param>
/// <param name="View">The side both show.</param>
/// <param name="Mirrored">Whether they face west.</param>
/// <param name="Hull">Where the hull is drawn.</param>
/// <param name="Heading">The way the boat points, of length 1.</param>
/// <param name="SailorFoot">The foot point to draw the sailor at.</param>
/// <param name="Carries">Whether somebody stands on board, so they hold oar or tiller.</param>
/// <param name="Stroke">How far into a stroke the oars are, 0 to 1.</param>
/// <param name="Underway">0 at rest to 1 under way.</param>
/// <param name="Boarding">The change under way.</param>
/// <param name="Time">Render clock of the frame.</param>
/// <param name="Still">Whether motion is reduced.</param>
internal readonly record struct BoatScene(
    ulong Key,
    CompiledRideArt? Boat,
    BonePose[] Bones,
    RigView View,
    bool Mirrored,
    Vector2 Hull,
    Vector2 Heading,
    Vector2 SailorFoot,
    bool Carries,
    float Stroke,
    float Underway,
    BoatBoarding Boarding,
    float Time,
    bool Still)
{
    /// <summary>The clip of the front and back views of a sailor at the oars.</summary>
    public const string RowClip = "row";

    public const string RowSideClip = "row_side";

    /// <summary>The clip of the front and back views of a sailor at the tiller.</summary>
    public const string SteerClip = "steer";

    public const string SteerSideClip = "steer_side";

    /// <summary>
    /// Gets whether the hull is seen. It is gone before the ring of stepping off has spread, and from then on whoever
    /// left it is in the water.
    /// </summary>
    public bool ShowsHull => this.Boat is not null && this.Boarding.Rise > 0f;

    /// <summary>Gets the clip the sailor holds, or <see langword="null"/> for their own.</summary>
    public string? SailorClip => !this.Carries || this.Boat is not { } boat
        ? null
        : boat.Drive == RideDrive.Oars
            ? (this.View == RigView.Side ? RowSideClip : RowClip)
            : (this.View == RigView.Side ? SteerSideClip : SteerClip);

    /// <summary>Gets whether that clip runs with the stroke instead of the clock.</summary>
    public bool SailorFollowsStroke => this.Carries && this.Boat?.Drive == RideDrive.Oars;
}
