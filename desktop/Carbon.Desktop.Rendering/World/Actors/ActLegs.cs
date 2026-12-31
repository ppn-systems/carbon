// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.VectorArt.Animation.Compiled;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// What the legs of a figure at an act do: a rider and a sailor keep their seat's clip, and on foot an act of the arms
/// keeps them walking. Otherwise the act's own clip has them.
/// </summary>
internal static class ActLegs
{
    /// <summary>Gets the clip of the seat, or <see langword="null"/> for a figure on its own feet.</summary>
    /// <param name="riderClip">The mount's clip for its rider, when riding.</param>
    /// <param name="aboard">Whether the figure is in a boat.</param>
    /// <param name="sailorClip">The boat's clip for its sailor.</param>
    public static string? Seat(string? riderClip, bool aboard, string? sailorClip) =>
        riderClip ?? (aboard ? sailorClip ?? "idle" : null);

    /// <summary>Gets the clip and its time the legs play over the act's clip; no clip to leave them to the act.</summary>
    /// <param name="rig">The figure's rig.</param>
    /// <param name="motion">The stride of each actor.</param>
    /// <param name="actor">The actor's key.</param>
    /// <param name="kind">The act.</param>
    /// <param name="seat">The seat's clip (<see cref="Seat"/>).</param>
    /// <param name="walks">Whether the figure is drawn walking on foot or wading.</param>
    /// <param name="velocity">World units a second.</param>
    /// <param name="animTime">The animation clock.</param>
    public static (CompiledVectorAnimation? Clip, float Time) Of(
        CompiledVectorRig rig,
        FigureAnimator motion,
        ulong actor,
        ActionAnimationKind kind,
        string? seat,
        bool walks,
        Vector2 velocity,
        float animTime)
    {
        if (seat is not null)
        {
            _ = rig.TryGetAnimation(seat, out CompiledVectorAnimation? sitting);
            return (sitting, animTime);
        }

        if (!walks || !ActPicture.KeepsLegs(kind))
        {
            return (null, 0f);
        }

        LocomotionSample stride = motion.Walk(actor, rig, velocity, animTime);
        _ = rig.TryGetAnimation(stride.Clip, out CompiledVectorAnimation? clip);
        return (clip, stride.Time);
    }
}
