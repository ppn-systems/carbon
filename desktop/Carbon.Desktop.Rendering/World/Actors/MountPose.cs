// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Poses the skeleton both rigs of a mount share. The clips move the body, neck, tail and legs; the neck and tail hang on
/// the body, the ears and eyes on the neck, and a leg always reaches the ground. A pure function of its input.
/// </summary>
internal static class MountPose
{
    /// <summary>World units a start presses the body down: two cells.</summary>
    internal const float SinkDepth = 3f;

    /// <summary>World units, three art pixels, the lowest hoof may leave the ground seen from the front or from behind.</summary>
    internal const float FrontHoofRoom = 4.5f;

    private const float BraceRadians = 0.3f;
    private const float EarRadians = 0.35f;
    private const float BlinkScale = 0.15f;

    /// <summary>Writes the bones of <paramref name="rig"/> into <paramref name="bones"/>.</summary>
    /// <param name="bones">One pose per <see cref="VectorBoneId"/>.</param>
    /// <param name="rig">The rig behind the rider, whose pivots both share.</param>
    /// <param name="view">The view drawn.</param>
    /// <param name="input">This frame.</param>
    public static void Write(Span<BonePose> bones, CompiledVectorRig rig, RigView view, in MountPoseInput input)
    {
        ArgumentNullException.ThrowIfNull(rig);
        CompiledVectorRig.SampleClip(input.Clip, input.Time, isNormalized: false, bones);
        if (input.Layers.HasCrossFade)
        {
            Span<BonePose> from = stackalloc BonePose[(int)VectorBoneId.Count];
            CompiledVectorRig.SampleClip(input.Layers.FromClip!, input.Layers.FromTime, input.Layers.FromIsNormalized, from);
            CompiledVectorRig.BlendFrom(bones, from, input.Layers.FromWeight);
        }

        MountIdleLife life = input.Life;
        float pant = 0f;
        if (life.Rest > 0f && rig.TryGetAnimation(RestClip, out CompiledVectorAnimation? rest))
        {
            Span<BonePose> resting = stackalloc BonePose[(int)VectorBoneId.Count];
            CompiledVectorRig.SampleClip(rest, input.Time, isNormalized: false, resting);
            CompiledVectorRig.BlendFrom(bones, resting, life.Rest);
            pant = life.Rest;
        }

        bones[(int)VectorBoneId.Headgear].RotRad += life.Ear * EarRadians;
        bones[(int)VectorBoneId.Tail].RotRad += life.Tail;
        bones[(int)VectorBoneId.Aura].ScaleY = life.Blinks ? BlinkScale : 1f;
        bones[(int)VectorBoneId.Cape].ScaleY = pant; // the tongue shows only while it pants
        bones[(int)VectorBoneId.ArmBack].RotRad -= input.Brace * BraceRadians;
        bones[(int)VectorBoneId.ArmFront].RotRad -= input.Brace * BraceRadians;
        if (view != RigView.Side)
        {
            Foreshorten(bones);
        }

        Plant(bones, rig, input.Sink * SinkDepth);
        if (view != RigView.Side)
        {
            Gather(bones, rig);
        }

        Hang(bones, rig, VectorBoneId.Head, VectorBoneId.Body);
        Hang(bones, rig, VectorBoneId.Tail, VectorBoneId.Body);
        Hang(bones, rig, VectorBoneId.Headgear, VectorBoneId.Head);
        Hang(bones, rig, VectorBoneId.Aura, VectorBoneId.Head);
        Hang(bones, rig, VectorBoneId.Cape, VectorBoneId.Head);
    }

    /// <summary>The clip a standing animal goes over to after a while.</summary>
    internal const string RestClip = "rest";

    // From the front and from behind nothing swings forward: a lowered neck drops, a wagged tail sways, ears twitch.
    private static void Foreshorten(Span<BonePose> bones)
    {
        ref BonePose head = ref bones[(int)VectorBoneId.Head];
        head.Dy += MathF.Sin(head.RotRad) * 8f;
        head.RotRad = 0f;
        ref BonePose ears = ref bones[(int)VectorBoneId.Headgear];
        ears.Dy -= MathF.Abs(ears.RotRad) * 4f;
        ears.RotRad = 0f;
        ref BonePose tail = ref bones[(int)VectorBoneId.Tail];
        tail.Dx += MathF.Sin(tail.RotRad) * 5f;
        tail.RotRad = 0f;
        bones[(int)VectorBoneId.Body].RotRad = 0f;
        for (int i = 0; i < s_legs.Length; i++)
        {
            bones[(int)s_legs[i]].RotRad = 0f;
        }
    }

    private static readonly VectorBoneId[] s_legs =
        [VectorBoneId.LegLeft, VectorBoneId.LegRight, VectorBoneId.ArmBack, VectorBoneId.ArmFront];

    // A swung leg is stretched so the hoof stays at the height the clip gave it, and a sunk body shortens all four.
    private static void Plant(Span<BonePose> bones, CompiledVectorRig rig, float sink)
    {
        bones[(int)VectorBoneId.Body].Dy += sink;
        for (int i = 0; i < s_legs.Length; i++)
        {
            ref BonePose leg = ref bones[(int)s_legs[i]];
            float reach = -rig.GetBonePivot(s_legs[i]).Y;
            leg.ScaleY *= (reach - sink) / reach / MathF.Cos(leg.RotRad);
            leg.Dy += sink;
        }
    }

    /// <summary>Gets how high, in rig units, the lowest of the four hooves of a written pose stands above the ground.</summary>
    public static float HoofRise(ReadOnlySpan<BonePose> bones, CompiledVectorRig rig)
    {
        ArgumentNullException.ThrowIfNull(rig);
        float lowest = float.MaxValue;
        for (int i = 0; i < s_legs.Length; i++)
        {
            lowest = MathF.Min(lowest, RiseOf(in bones[(int)s_legs[i]], rig.GetBonePivot(s_legs[i])));
        }

        return lowest;
    }

    // A hoof hangs under its pivot at the length the leg is stretched to, along the way the leg points.
    private static float RiseOf(in BonePose leg, Vector2 pivot) => (-pivot.Y * (1f - (leg.ScaleY * MathF.Cos(leg.RotRad)))) - leg.Dy;

    // Seen end on, a gallop reads as the animal leaving its shadow, so each hoof tucks no higher than the room it has.
    private static void Gather(Span<BonePose> bones, CompiledVectorRig rig)
    {
        float room = FrontHoofRoom * rig.DesignHeight / rig.WorldHeight;
        for (int i = 0; i < s_legs.Length; i++)
        {
            ref BonePose leg = ref bones[(int)s_legs[i]];
            float rise = RiseOf(in leg, rig.GetBonePivot(s_legs[i]));
            if (rise > room)
            {
                float share = room / rise;
                leg.Dy *= share;
                leg.ScaleY = 1f - ((1f - leg.ScaleY) * share);
            }
        }
    }

    // The child turns and moves with its parent: the parent's turn about its own pivot is applied to the child's pivot.
    private static void Hang(Span<BonePose> bones, CompiledVectorRig rig, VectorBoneId child, VectorBoneId parent)
    {
        BonePose carrier = bones[(int)parent];
        ref BonePose bone = ref bones[(int)child];
        Vector2 own = rig.GetBonePivot(child);
        Vector2 about = rig.GetBonePivot(parent);
        (float sin, float cos) = MathF.SinCos(carrier.RotRad);
        Vector2 arm = own + new Vector2(bone.Dx, bone.Dy) - about;
        Vector2 moved = about + new Vector2((arm.X * cos) - (arm.Y * sin), (arm.X * sin) + (arm.Y * cos)) + new Vector2(carrier.Dx, carrier.Dy) - own;
        bone.Dx = moved.X;
        bone.Dy = moved.Y;
        bone.RotRad += carrier.RotRad;
    }
}
