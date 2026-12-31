// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Rendering.World.Actors.Mounts;

/// <summary>
/// Decides how an animal stands under its rider this frame: the change under way, the clip, the idle life and the pose.
/// One skeleton serves both rigs, so nothing is stored per rider. <see cref="MountPresenter"/> paints the result.
/// </summary>
internal sealed class MountChoreography(IVectorArtLibrary? art, FigureAnimator motion)
{
    private const string IdleClip = "idle";
    private const string WalkClip = "walk";
    private const string RunClip = "run";

    // The rider bounces with the animal's back this much later.
    private const float BounceLag = 0.04f;
    private const float RearRadians = 22f * MathF.PI / 180f;
    private const float RearLift = 5f;

    // How much of the shadow goes while all four hooves are off the ground.
    private const float ShadowShrink = 0.15f;

    private readonly MountChange _changes = new();
    private readonly MountMemory _memory = new();
    private readonly BonePose[] _bones = new BonePose[(int)VectorBoneId.Count];

    /// <summary>Gets the changes under way.</summary>
    internal MountChange Changes => _changes;

    /// <summary>Gets the bones the last <see cref="Prepare"/> wrote, shared by both rigs.</summary>
    internal ReadOnlySpan<BonePose> Bones => _bones;

    /// <summary>
    /// Gets the size of the shadow under a rider's animal, 1 while a hoof is down. The ground is painted before the riders
    /// are prepared, so it answers for the frame before.
    /// </summary>
    public float ShadowScale(ulong rider) => 1f - (ShadowShrink * _memory.Flight(MountKey(rider)));

    /// <summary>Forgets the riders that left view.</summary>
    public void Prune(float animTime) => _memory.Prune(animTime);

    /// <summary>Resolves the animal and the rider's place for this frame.</summary>
    /// <param name="rider">The rider.</param>
    /// <param name="feel">Motion options.</param>
    /// <param name="detailed">Whether the preset draws more than static shapes.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    public MountScene Prepare(in RiderMoment rider, ImpactFeelOptions feel, bool detailed, float animTime)
    {
        this.NoteChange(in rider, animTime);
        bool moving = ActorGait.IsDrawnWalking(rider.Velocity);
        MountScene scene = new(null, _bones, RigView.Front, false, rider.Foot, 1f, 0f, 255, rider.Foot, null, 0f, false, -1f, -1f, -1f);
        bool changing = _changes.TrySample(rider.Key, animTime, moving || rider.Acting, feel.ReduceMotion, out MountChangeSample change);
        CompiledRideArt? mount = rider.Ridden ?? (changing && change.Kind != MountChangeKind.Mount ? change.Mount : null);
        if (mount is null)
        {
            return scene;
        }

        bool thrown = changing && change.Kind == MountChangeKind.Thrown;
        Direction8 direction = thrown ? change.Facing : rider.Direction;
        RigView view = RigPoser.ViewOf(direction);
        bool mirrored = VectorRigRenderer.IsMirrored(direction);
        float sign = mirrored ? -1f : 1f;
        ulong key = MountKey(rider.Key);
        CompiledVectorRig rig = mount.Behind;
        bool fleeing = thrown && change.Run > 0f;

        (string clipName, float time) = this.ClipFor(in rider, key, rig, moving, thrown, fleeing, animTime);
        bool standing = clipName == IdleClip;
        bool still = standing && feel.ReduceMotion;
        time = still ? 0f : time;
        _ = rig.TryResolveClip(clipName, IdleClip, out CompiledVectorAnimation? clip);
        RigPoseLayers layers = motion.Show(key, rig, clipName, time, false, animTime);
        (CompiledVectorAnimation? before, float since) = motion.Switched(key, animTime);
        bool wasStanding = before is not null && rig.TryGetAnimation(IdleClip, out CompiledVectorAnimation? idle) && ReferenceEquals(before, idle);

        MountIdleLife life = default;
        if (standing && !still)
        {
            life = MountIdleLife.Of(rider.Key, animTime, since);
            if (!detailed)
            {
                life = life with { Ear = 0f, Tail = 0f, Rest = 0f };
            }
        }

        float sink = !feel.ReduceMotion && !standing && wasStanding ? BodyWeight.Pulse(since, MountStride.StartSeconds) : 0f;
        float brace = !feel.ReduceMotion && standing && before is not null && !wasStanding ? BodyWeight.Pulse(since, MountStride.StopSeconds) : 0f;
        MountPose.Write(_bones, rig, view, new MountPoseInput(clip!, time, layers, life, sink, brace));

        float scale = rig.WorldHeight / rig.DesignHeight;
        _memory.NoteFlight(key, Math.Clamp(MountPose.HoofRise(_bones, rig) * scale / MountPose.FrontHoofRoom, 0f, 1f), animTime);
        Vector2 origin = thrown ? change.Foot + Ahead(view, sign, change.Run) : rider.Foot;
        float rear = thrown ? change.Rear : 0f;
        float tilt = view == RigView.Side ? -sign * rear * RearRadians : 0f;
        origin.Y += (changing ? change.Dip : 0f) - (view == RigView.Side ? 0f : rear * RearLift);
        bool galloping = clipName == RunClip && !fleeing;
        bool carries = rider.Ridden is not null;

        RiderPlace place = RiderPlace.Of(new RiderPlaceInput(
            mount,
            view,
            mirrored,
            rider.Foot,
            _bones[(int)VectorBoneId.Body].Dy * scale,
            BodyBounce(clip!, time, sink > 0f ? BodyWeight.Pulse(since - BounceLag, MountStride.StartSeconds) : 0f) * scale,
            carries,
            galloping,
            changing ? change : null));

        bool dusty = detailed && !feel.ReduceMotion;
        float phase = clip!.Duration > 0f ? time / clip.Duration : 0f;
        return new MountScene(
            mount,
            _bones,
            view,
            mirrored,
            origin,
            changing ? change.Height : 1f,
            tilt,
            changing ? (byte)MathF.Round(change.Alpha * 255f) : (byte)255,
            place.Foot,
            place.Clip,
            place.Tilt,
            !carries,
            dusty && galloping && carries ? MountStride.DustAge(phase, MountStride.HindLanding) : -1f,
            dusty && galloping && carries ? MountStride.DustAge(phase, MountStride.FrontLanding) : -1f,
            dusty && changing ? change.Dust : -1f);
    }

    /// <summary>The key the animal under a rider animates by.</summary>
    internal static ulong MountKey(ulong rider) => rider ^ (1UL << 62);

    // The clip the animal plays and how far into it: it flees at a run, strides while moving, else stands.
    private (string Clip, float Time) ClipFor(in RiderMoment rider, ulong key, CompiledVectorRig rig, bool moving, bool thrown, bool fleeing, float animTime)
    {
        if (fleeing)
        {
            return (RunClip, animTime);
        }

        if (moving && !thrown)
        {
            LocomotionSample stride = motion.Walk(key, rig, rider.Velocity, animTime);
            return (stride.Clip, stride.Time);
        }

        return (IdleClip, animTime + (rider.Key % 7 * 0.13f));
    }

    // Getting on, getting off and being thrown, seen from the change of the ridden item of someone already on screen.
    private void NoteChange(in RiderMoment rider, float animTime)
    {
        uint ridden = rider.Ridden?.ItemId ?? 0U;
        uint before = _memory.Observe(rider.Key, ridden, animTime, out bool seen);
        if (!seen || before == ridden || !rider.CanChange)
        {
            return;
        }

        if (rider.Ridden is { } mounted)
        {
            _changes.Begin(rider.Key, MountChangeKind.Mount, mounted, rider.Foot, rider.Direction, animTime);
        }
        else if (art is not null && art.TryGetRide(before, out CompiledRideArt? left))
        {
            MountChangeKind kind = (rider.Effects & ActorVisualEffectMask.Unsaddled) != 0 ? MountChangeKind.Thrown : MountChangeKind.Dismount;
            _changes.Begin(rider.Key, kind, left, rider.Foot, rider.Direction, animTime);
        }
    }

    // A thrown animal runs the way it faces: along the ground seen from the side, away from or towards the eye else.
    private static Vector2 Ahead(RigView view, float sign, float distance) => view switch
    {
        RigView.Side => new Vector2(sign * distance, 0f),
        RigView.Back => new Vector2(0f, -distance),
        RigView.Front or _ => new Vector2(0f, distance),
    };

    // How far the animal's back stood from rest a moment ago, in rig units.
    private static float BodyBounce(CompiledVectorAnimation clip, float time, float sink)
    {
        Span<BonePose> then = stackalloc BonePose[(int)VectorBoneId.Count];
        clip.Sample(time - BounceLag, isNormalized: false, then);
        return then[(int)VectorBoneId.Body].Dy + (sink * MountPose.SinkDepth);
    }
}
