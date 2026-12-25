// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Draws the animals: <see cref="Prepare"/> poses one for a rider, <see cref="DrawBehind"/> paints what the rider sits in
/// front of and <see cref="DrawFront"/> what lies over them. One skeleton serves both, so nothing is stored per rider.
/// </summary>
internal sealed class MountPresenter(IVectorArtLibrary? art, ActorAnimationTracker animStates)
{
    /// <summary>The clip of the front and back views of a rider.</summary>
    internal const string RideClip = "ride";

    /// <summary>The clip of a rider seen from the side.</summary>
    internal const string RideSideClip = "ride_side";

    private const string SitClip = "sit";
    private const string IdleClip = "idle";
    private const string WalkClip = "walk";
    private const string RunClip = "run";

    // The rider bounces with the animal's back this much later.
    private const float BounceLag = 0.04f;
    private const float BounceSlack = 0.9f;
    private const float SinkDepth = 3f;
    private const float RearRadians = 22f * MathF.PI / 180f;
    private const float RearLift = 5f;
    private const float ThrowBack = 6f;

    private readonly MountChange _changes = new();
    private readonly BonePose[] _bones = new BonePose[(int)VectorBoneId.Count];

    /// <summary>Gets the changes under way.</summary>
    internal MountChange Changes => _changes;

    /// <summary>Gets the bones the last <see cref="Prepare"/> wrote, shared by both rigs.</summary>
    internal ReadOnlySpan<BonePose> Bones => _bones;

    /// <summary>Resolves the animal and the rider's place for this frame.</summary>
    /// <param name="rider">The rider.</param>
    /// <param name="feel">Motion options.</param>
    /// <param name="detailed">Whether the preset draws more than static shapes.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    public MountScene Prepare(in RiderMoment rider, ImpactFeelOptions feel, bool detailed, float animTime)
    {
        this.NoteChange(in rider, animTime);
        bool moving = rider.Velocity.LengthSquared() > 9f;
        MountScene scene = new(null, RigView.Front, false, rider.Foot, 1f, 0f, 255, rider.Foot, null, 0f, false, -1f, -1f, -1f);
        bool changing = _changes.TrySample(rider.Key, animTime, moving || rider.Acting, feel.ReduceMotion, out MountChangeSample change);
        CompiledMountArt? mount = rider.Ridden ?? (changing && change.Kind != MountChangeKind.Mount ? change.Mount : null);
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

        string clipName = IdleClip;
        float time = animTime + (rider.Key % 7 * 0.13f);
        if (fleeing)
        {
            clipName = RunClip;
            time = animTime;
        }
        else if (moving && !thrown)
        {
            LocomotionSample stride = animStates.Locomote(key, rig, rider.Velocity, animTime);
            (clipName, time) = (stride.Clip, stride.Time);
        }

        bool standing = clipName == IdleClip;
        bool still = standing && feel.ReduceMotion;
        time = still ? 0f : time;
        _ = rig.TryResolveClip(clipName, IdleClip, out CompiledVectorAnimation? clip);
        RigPoseLayers layers = animStates.Update(key, rig, clipName, time, false, animTime);
        (CompiledVectorAnimation? before, float since) = animStates.Switched(key, animTime);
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

        float sink = !feel.ReduceMotion && !standing && wasStanding ? MountStride.Sink(since) : 0f;
        float brace = !feel.ReduceMotion && standing && before is not null && !wasStanding ? MountStride.Brace(since) : 0f;
        MountPose.Write(_bones, rig, view, new MountPoseInput(clip!, time, layers, life, sink, brace));

        float scale = rig.WorldHeight / rig.DesignHeight;
        Vector2 origin = thrown ? change.Foot + new Vector2(sign * change.Run, 0f) : rider.Foot;
        float rear = thrown ? change.Rear : 0f;
        float tilt = view == RigView.Side ? -sign * rear * RearRadians : 0f;
        origin.Y += (changing ? change.Dip : 0f) - (view == RigView.Side ? 0f : rear * RearLift);
        bool galloping = clipName == RunClip && !fleeing;
        bool carries = rider.Ridden is not null;

        // The rider follows the back a moment late, but never comes further than a unit off the seat.
        float under = _bones[(int)VectorBoneId.Body].Dy * scale;
        float late = BodyBounce(clip!, time, sink > 0f ? MountStride.Sink(since - BounceLag) : 0f) * scale;
        float back = Math.Clamp(late, under - BounceSlack, under + BounceSlack);
        float lean = carries && galloping && view == RigView.Side ? sign * RiderSeat.GallopLean : 0f;
        Vector2 seat = rider.Foot + (RiderSeat.Of(mount, view, mirrored) * scale) + new Vector2(0f, back + (changing ? change.Dip : 0f));
        Vector2 saddled = RiderSeat.FootUnder(seat, lean);
        float seated = changing ? change.Seated : (carries ? 1f : 0f);
        Vector2 riderFoot = Vector2.Lerp(rider.Foot, saddled, seated) - new Vector2(0f, changing ? change.Hop : 0f);
        if (thrown)
        {
            riderFoot.X -= sign * ThrowBack * MathF.Sin(MathF.PI * (1f - change.Seated));
        }

        string? riderClip = seated > 0f ? (view == RigView.Side ? RideSideClip : RideClip) : null;
        if (thrown && change.Sitting)
        {
            riderClip = SitClip;
        }

        bool dusty = detailed && !feel.ReduceMotion;
        float phase = clip!.Duration > 0f ? time / clip.Duration : 0f;
        return new MountScene(
            mount,
            view,
            mirrored,
            origin,
            changing ? change.Height : 1f,
            tilt,
            changing ? (byte)MathF.Round(change.Alpha * 255f) : (byte)255,
            riderFoot,
            riderClip,
            lean,
            !carries,
            dusty && galloping && carries ? MountStride.DustAge(phase, MountStride.HindLanding) : -1f,
            dusty && galloping && carries ? MountStride.DustAge(phase, MountStride.FrontLanding) : -1f,
            dusty && changing ? change.Dust : -1f);
    }

    /// <summary>Draws the dust and the rig behind the rider; call before the figure.</summary>
    public void DrawBehind(GeometryBatch batch, in MountScene scene)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (scene.Mount is not { } mount)
        {
            return;
        }

        float sign = scene.Mirrored ? -1f : 1f;
        bool side = scene.View == RigView.Side;
        if (scene.Departing)
        {
            ActorFeedbackRenderer.DrawContactShadow(batch, scene.Origin, mount.ShadowRadius, 1f, scene.Alpha / 255f);
        }

        MountDust.Draw(batch, scene.Origin + new Vector2(side ? -sign * 11f : -7f, 0f), side ? -sign : -1f, scene.HindDust);
        MountDust.Draw(batch, scene.Origin + new Vector2(side ? sign * 8f : 7f, 0f), side ? -sign : 1f, scene.FrontDust);
        MountDust.Draw(batch, scene.Origin + new Vector2(-10f, 0f), -1f, scene.ChangeDust);
        MountDust.Draw(batch, scene.Origin + new Vector2(10f, 0f), 1f, scene.ChangeDust);
        this.DrawRig(batch, mount.Behind, in scene);
    }

    /// <summary>Draws the rig in front of the rider; call after the figure.</summary>
    public void DrawFront(GeometryBatch batch, in MountScene scene)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (scene.Mount is { } mount)
        {
            this.DrawRig(batch, mount.Front, in scene);
        }
    }

    /// <summary>The key the animal under a rider animates by.</summary>
    internal static ulong MountKey(ulong rider) => rider ^ (1UL << 62);

    private void DrawRig(GeometryBatch batch, CompiledVectorRig rig, in MountScene scene)
    {
        if (scene.Alpha == 0)
        {
            return;
        }

        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        _bones.CopyTo(bones);
        for (int i = 0; i < bones.Length; i++)
        {
            bones[i].TiltRadians = scene.Tilt;
        }

        float scale = rig.WorldHeight / rig.DesignHeight;
        RigShapePainter.DrawPassShapes(
            batch,
            rig,
            rig.Shapes,
            in bones,
            scene.Origin,
            scene.Mirrored ? -scale : scale,
            scale * scene.HeightScale,
            isSouth: scene.View == RigView.Front,
            isSide: scene.View == RigView.Side,
            isNorth: scene.View == RigView.Back,
            capePass: false,
            hitFlash: 0f,
            default,
            supportsModularHuman: false,
            scene.Alpha,
            RigOverlay.None);
    }

    // Getting on, getting off and being thrown, seen from the change of the ridden item of someone already on screen.
    private void NoteChange(in RiderMoment rider, float animTime)
    {
        uint ridden = rider.Ridden?.ItemId ?? 0U;
        uint before = animStates.ObserveMount(rider.Key, ridden, animTime, out bool seen);
        if (!seen || before == ridden || !rider.CanChange)
        {
            return;
        }

        if (rider.Ridden is { } mounted)
        {
            _changes.Begin(rider.Key, MountChangeKind.Mount, mounted, rider.Foot, rider.Direction, animTime);
        }
        else if (art is not null && art.TryGetMount(before, out CompiledMountArt? left))
        {
            MountChangeKind kind = (rider.Effects & ActorVisualEffectMask.Unsaddled) != 0 ? MountChangeKind.Thrown : MountChangeKind.Dismount;
            _changes.Begin(rider.Key, kind, left, rider.Foot, rider.Direction, animTime);
        }
    }

    // How far the animal's back stood from rest a moment ago, in rig units.
    private static float BodyBounce(CompiledVectorAnimation clip, float time, float sink)
    {
        Span<BonePose> then = stackalloc BonePose[(int)VectorBoneId.Count];
        CompiledVectorRig.SampleClip(clip, time - BounceLag, isNormalized: false, then);
        return then[(int)VectorBoneId.Body].Dy + (sink * SinkDepth);
    }
}
