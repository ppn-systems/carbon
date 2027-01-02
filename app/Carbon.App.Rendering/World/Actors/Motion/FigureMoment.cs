// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.World;
using Carbon.App.Rendering.Common;
using Carbon.App.VectorArt.Compiled.Rigs;

namespace Carbon.App.Rendering.World.Actors.Motion;

/// <summary>
/// What a figure is about this frame: the clip its presenter chose for it and what bears on how that is drawn
/// (<see cref="FigureAnimator.Pose"/>).
/// </summary>
/// <param name="Key">Network id (or the reserved key of the local player).</param>
/// <param name="Rig">The figure's rig.</param>
/// <param name="Clip">The clip chosen; <c>walk</c> is turned into a stride or a run.</param>
/// <param name="Time">Its time in seconds, or its normalized progress.</param>
/// <param name="Normalized">Whether <paramref name="Time"/> is a progress: a blow, an act, a held picture.</param>
/// <param name="Velocity">World units a second.</param>
/// <param name="AnimTime">Render clock in seconds.</param>
internal readonly record struct FigureMoment(
    ulong Key, CompiledVectorRig Rig, string Clip, float Time, bool Normalized, Vector2 Velocity, float AnimTime)
{
    /// <summary>Gets where it faces.</summary>
    public Vector2 Facing { get; init; }

    /// <summary>Gets what its steps and its run are measured against.</summary>
    public Gait Gait { get; init; }

    public ImpactFeelOptions Feel { get; init; }

    public bool Low { get; init; }

    /// <summary>Gets whether its feet carry it: not mounted, aboard, swimming, airborne, resting or down.</summary>
    public bool OnFoot { get; init; }

    /// <summary>Gets whether it may do small acts once it stands: a villager keeps its own loops.</summary>
    public bool MayWait { get; init; }

    public bool Hero { get; init; }

    /// <summary>Gets whether its idle clip runs at its own speed.</summary>
    public bool Breathes { get; init; }

    /// <summary>Gets whether its idle clip holds still under Reduce Motion.</summary>
    public bool HoldsStill { get; init; }

    public bool Flying { get; init; }

    /// <summary>Gets the art pixels the knees give as a flight starts or ends.</summary>
    public float KneeSink { get; init; }

    public bool Down { get; init; }

    /// <summary>Gets the clip held over the chosen one, at the same time: a line out.</summary>
    public string? Held { get; init; }

    /// <summary>Gets how far the wind blows its cape, in radians.</summary>
    public float Blow { get; init; }

    public bool Mirrored { get; init; }

    public float HitFlash { get; init; }

    /// <summary>Gets the way from the attacker to the figure; zero for a blow from where it faces.</summary>
    public Vector2 BlowAway { get; init; }

    /// <summary>Gets the share of its health the last blow took, 0 where that is not told.</summary>
    public float BlowShare { get; init; }

    /// <summary>Gets whether a hit drives it from its place: a monster that is not in a strike.</summary>
    public bool Shoves { get; init; }

    /// <summary>Gets what is seen of a monster that its mood is read from.</summary>
    public Sighting? Seen { get; init; }

    /// <summary>Gets what a pet does of its own.</summary>
    public PetPosture Posture { get; init; }

    /// <summary>Gets how far a hit may carry it: 1 whole, less for a boss or a strike under way.</summary>
    public float HurtAmplitude { get; init; } = 1f;

    /// <summary>Gets the clip its legs keep while its arms work, if any.</summary>
    public CompiledVectorAnimation? LegsClip { get; init; }

    public float LegsTime { get; init; }

    public bool Upright { get; init; }
}
