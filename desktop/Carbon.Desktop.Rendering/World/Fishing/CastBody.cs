// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>
/// What a cast does to the figure of whoever holds the rod, one's own or another's (ADR-153 D9). While
/// <see cref="Posed"/>, both hands are on the rod and the eyes on the float: the figure turns that way, holds the clip and
/// the rod as <see cref="Pose"/> says, and neither rests nor swings.
/// </summary>
/// <param name="Posed">Whether the cast has the body.</param>
/// <param name="Pose">How it stands and holds the rod; free when it has not.</param>
/// <param name="Toward">The way the cast turns it.</param>
internal readonly record struct CastBody(bool Posed, CastPose Pose, Direction8 Toward)
{
    /// <summary>Gets the angle the rod is drawn at, or <see langword="null"/> for the hand's own.</summary>
    public float? TipAngle => this.Posed && this.Pose.ShowsRod ? this.Pose.RodAngle : null;

    /// <summary>Gets what a cast does to a figure that stands at <paramref name="fisher"/>.</summary>
    public static CastBody Of(in CastScene scene, Vector2 fisher, bool walking) => scene.Poses(walking)
        ? new CastBody(Posed: true, CastPoser.Of(in scene, fisher), scene.Facing)
        : new CastBody(Posed: false, CastPose.Free, default);

    /// <summary>
    /// Gets what another's cast does to their figure: nothing while they walk, so that they never slide along in the pose,
    /// though the line and the float still play out.
    /// </summary>
    public static CastBody OfAnother(in CastScene scene, Vector2 fisher, bool walking) =>
        walking ? new CastBody(Posed: false, CastPose.Free, default) : Of(in scene, fisher, walking);

    /// <summary>Gets the way the figure faces, <paramref name="own"/> unless the cast turns it.</summary>
    public Direction8 Facing(Direction8 own) => this.Posed ? this.Toward : own;
}
