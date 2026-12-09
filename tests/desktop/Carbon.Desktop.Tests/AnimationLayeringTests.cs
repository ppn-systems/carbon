// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Batching.Common;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.Rendering.World.Actors;

namespace Carbon.Desktop.Tests;

/// <summary>Animation layering model (ADR-063): clip cross-fade, and the layers composed over it.</summary>
public sealed class AnimationLayeringTests
{
    private const int Bones = (int)VectorBoneId.Count;

    internal static CompiledVectorAnimation ConstantClip(float bodyDx, bool loop, float? blendIn = null)
    {
        BonePose[] pose = new BonePose[Bones];
        for (int i = 0; i < Bones; i++)
        {
            pose[i] = BonePose.Identity;
        }

        pose[(int)VectorBoneId.Body] = new BonePose { Dx = bodyDx, ScaleX = 1f, ScaleY = 1f };
        return new CompiledVectorAnimation(1f, loop, [new CompiledKeyframe(0f, pose), new CompiledKeyframe(1f, pose)], blendInSeconds: blendIn);
    }

    internal static CompiledVectorAnimation Walk(float duration, float stride) =>
        new(duration, true, ConstantClip(0f, true).Keyframes, strideLength: stride);

    internal static CompiledVectorRig Rig(params (string Name, CompiledVectorAnimation Clip)[] clips)
    {
        Dictionary<string, CompiledVectorAnimation> map = new(StringComparer.OrdinalIgnoreCase);
        foreach ((string name, CompiledVectorAnimation clip) in clips)
        {
            map[name] = clip;
        }

        return new CompiledVectorRig("test", "Test", string.Empty, 1, new ColorRgba(255, 255, 255, 255), 34f, 34f, 30f,
            Vector2.Zero, Vector2.Zero, Vector2.Zero, new Vector2[Bones], [], map);
    }

    private static float BlendedBodyDx(float fromDx, float toDx, float weight)
    {
        Span<BonePose> to = stackalloc BonePose[Bones];
        Span<BonePose> from = stackalloc BonePose[Bones];
        CompiledVectorRig.SampleClip(ConstantClip(toDx, true), 0.5f, true, to);
        CompiledVectorRig.SampleClip(ConstantClip(fromDx, true), 0.5f, true, from);
        CompiledVectorRig.BlendFrom(to, from, weight);
        return to[(int)VectorBoneId.Body].Dx;
    }

    [Fact]
    public void BlendFrom_WeightZeroAndOne_GivesThePureClips()
    {
        BlendedBodyDx(4f, 10f, 0f).Should().Be(10f, "weight 0 keeps the current clip");
        BlendedBodyDx(4f, 10f, 1f).Should().Be(4f, "weight 1 shows the previous clip");
    }

    [Fact]
    public void BlendFrom_IncreasingWeight_MovesMonotonicallyTowardThePreviousPose()
    {
        float last = BlendedBodyDx(4f, 10f, 0f);
        for (int i = 1; i <= 10; i++)
        {
            float next = BlendedBodyDx(4f, 10f, i / 10f);
            next.Should().BeLessThan(last, "more weight on the previous pose moves toward it");
            last = next;
        }
    }

    [Fact]
    public void FromWeight_OverTheBlendWindow_FallsFromOneToZero()
    {
        ActorAnimationTracker.FromWeight(0f, 0.1f).Should().Be(1f);
        ActorAnimationTracker.FromWeight(0.05f, 0.1f).Should().BeApproximately(0.5f, 1e-4f);
        ActorAnimationTracker.FromWeight(0.1f, 0.1f).Should().Be(0f);
        ActorAnimationTracker.FromWeight(0.01f, 0f).Should().Be(0f, "a zero window is a hard cut");
    }

    [Fact]
    public void Update_ClipSwitch_FadesThePreviousClipOutOverItsBlendIn()
    {
        CompiledVectorAnimation idle = ConstantClip(0f, true);
        CompiledVectorAnimation walk = ConstantClip(5f, true, blendIn: 0.2f);
        CompiledVectorRig rig = Rig(("idle", idle), ("walk", walk));
        ActorAnimationTracker tracker = new();

        tracker.Update(1UL, rig, "idle", 0.3f, false, 0f).HasCrossFade.Should().BeFalse("the first frame has nothing to fade from");
        tracker.Update(1UL, rig, "idle", 0.4f, false, 0.1f).HasCrossFade.Should().BeFalse("the clip did not change");

        RigPoseLayers atSwitch = tracker.Update(1UL, rig, "walk", 0.5f, false, 1f);
        atSwitch.FromClip.Should().BeSameAs(idle);
        atSwitch.FromWeight.Should().Be(1f);
        atSwitch.FromTime.Should().Be(0.4f, "the previous clip holds the pose it was showing");

        tracker.Update(1UL, rig, "walk", 0.6f, false, 1.1f).FromWeight.Should().BeApproximately(0.5f, 1e-4f);
        tracker.Update(1UL, rig, "walk", 0.7f, false, 1.2f).HasCrossFade.Should().BeFalse("walk's 0.2 s blend-in is over");
    }

    [Fact]
    public void Update_AttackCutBeforeItsActiveEnd_SnapsToTheNextClip()
    {
        CompiledVectorAnimation attack = ConstantClip(3f, false);
        CompiledVectorRig rig = Rig(("idle", ConstantClip(0f, true)), ("attack", attack), ("cast", ConstantClip(6f, false)));
        ActorAnimationTracker tracker = new();

        _ = tracker.Update(7UL, rig, "attack", 0.2f, true, 0f);
        tracker.Update(7UL, rig, "cast", 0.0f, true, 0.01f).HasCrossFade.Should().BeFalse("the attack was cut during its wind-up");

        _ = tracker.Update(8UL, rig, "attack", 0.95f, true, 0f);
        tracker.Update(8UL, rig, "idle", 0.5f, false, 0.01f).HasCrossFade.Should().BeTrue("a finished attack settles into idle");
    }

    [Fact]
    public void Update_SameOneShotRestarted_CrossFadesFromTheLastPose()
    {
        CompiledVectorAnimation attack = ConstantClip(3f, false);
        CompiledVectorRig rig = Rig(("idle", ConstantClip(0f, true)), ("attack", attack));
        ActorAnimationTracker tracker = new();

        _ = tracker.Update(1UL, rig, "attack", 0.9f, true, 0f);
        RigPoseLayers next = tracker.Update(1UL, rig, "attack", 0.05f, true, 0.01f);
        next.FromClip.Should().BeSameAs(attack, "the next combo swing on the same clip starts from the last swing's end pose");
    }

    [Fact]
    public void Prune_ActorNotSeen_IsDropped()
    {
        CompiledVectorRig rig = Rig(("idle", ConstantClip(0f, true)));
        ActorAnimationTracker tracker = new();
        _ = tracker.Update(1UL, rig, "idle", 0f, false, 0f);
        tracker.Prune(2f);
        tracker.Count.Should().Be(1);
        tracker.Prune(10f);
        tracker.Count.Should().Be(0);
    }

    [Fact]
    public void AdvancePhase_Distance_AdvancesByDistanceOverStride()
    {
        ActorAnimationTracker.AdvancePhase(0.1f, 30f, 120f).Should().BeApproximately(0.35f, 1e-5f);
        ActorAnimationTracker.AdvancePhase(0.9f, 24f, 120f).Should().BeApproximately(0.1f, 1e-5f, "the phase wraps");
    }

    [Fact]
    public void Locomote_ConstantSpeed_PhaseFollowsDistanceNotWallClock()
    {
        CompiledVectorRig rig = Rig(("idle", ConstantClip(0f, true)), ("walk", Walk(0.5f, 100f)));
        ActorAnimationTracker slow = new();
        ActorAnimationTracker fast = new();
        LocomotionSample a0 = slow.Locomote(7UL, rig, new Vector2(50f, 0f), 0f);
        LocomotionSample b0 = fast.Locomote(7UL, rig, new Vector2(100f, 0f), 0f);
        LocomotionSample a1 = slow.Locomote(7UL, rig, new Vector2(50f, 0f), 0.1f);
        LocomotionSample b1 = fast.Locomote(7UL, rig, new Vector2(100f, 0f), 0.1f);

        ((a1.Time - a0.Time) / 0.5f).Should().BeApproximately(50f * 0.1f / 100f, 1e-4f, "5 units over a 100-unit stride is 5 % of the loop");
        ((b1.Time - b0.Time) / 0.5f).Should().BeApproximately(100f * 0.1f / 100f, 1e-4f, "twice the speed steps twice as fast");
        a1.Clip.Should().Be("walk");
    }

    [Fact]
    public void Locomote_FasterThanWalk_PicksRunOrLeansWithoutOne()
    {
        CompiledVectorAnimation walk = Walk(0.5f, 100f); // walks at 200 units/s
        CompiledVectorRig withRun = Rig(("idle", ConstantClip(0f, true)), ("walk", walk), ("run", Walk(0.4f, 180f)));
        CompiledVectorRig withoutRun = Rig(("idle", ConstantClip(0f, true)), ("walk", walk));
        ActorAnimationTracker tracker = new();

        tracker.Locomote(1UL, withRun, new Vector2(200f, 0f), 0f).Clip.Should().Be("walk", "walk speed walks");
        tracker.Locomote(2UL, withRun, new Vector2(450f, 0f), 0f).Clip.Should().Be("run");
        LocomotionSample leaning = tracker.Locomote(3UL, withoutRun, new Vector2(450f, 0f), 0f);
        leaning.Clip.Should().Be("walk");
        leaning.RunLean.Should().Be(1f, "a rig without a run clip leans instead");
        tracker.Locomote(4UL, withoutRun, new Vector2(200f, 0f), 0f).RunLean.Should().Be(0f);
    }

    [Fact]
    public void StrideOf_ClipWithoutStride_FallsBackToRigHeight()
    {
        CompiledVectorRig rig = Rig(("idle", ConstantClip(0f, true)));
        ActorAnimationTracker.StrideOf(ConstantClip(0f, true), rig).Should().Be(34f * ActorAnimationTracker.FallbackStrideHeights);
        ActorAnimationTracker.StrideOf(Walk(0.5f, 90f), rig).Should().Be(90f);
    }

    [Fact]
    public void ApplyAdditive_WeightZero_IsTheIdentity()
    {
        Span<BonePose> bones = stackalloc BonePose[Bones];
        CompiledVectorRig.SampleClip(ConstantClip(3f, true), 0.5f, true, bones);
        Span<BonePose> hurt = stackalloc BonePose[Bones];
        MonsterHurtPose.WriteProceduralPose(hurt);

        CompiledVectorRig.ApplyAdditive(bones, hurt, 0f);

        bones[(int)VectorBoneId.Body].Dx.Should().Be(3f);
        bones[(int)VectorBoneId.Head].RotRad.Should().Be(0f);
    }

    [Fact]
    public void ApplyAdditive_Weight_AddsOffsetsAndRotationAndMultipliesScale()
    {
        Span<BonePose> bones = stackalloc BonePose[Bones];
        CompiledVectorRig.SampleClip(ConstantClip(3f, true), 0.5f, true, bones);
        Span<BonePose> delta = stackalloc BonePose[Bones];
        for (int i = 0; i < Bones; i++)
        {
            delta[i] = BonePose.Identity;
        }

        delta[(int)VectorBoneId.Body] = new BonePose { Dx = 2f, RotRad = 0.4f, ScaleX = 1.2f, ScaleY = 0.8f };

        CompiledVectorRig.ApplyAdditive(bones, delta, 0.5f);

        BonePose body = bones[(int)VectorBoneId.Body];
        body.Dx.Should().BeApproximately(4f, 1e-5f);
        body.RotRad.Should().BeApproximately(0.2f, 1e-5f);
        body.ScaleX.Should().BeApproximately(1.1f, 1e-5f);
        body.ScaleY.Should().BeApproximately(0.9f, 1e-5f);
    }

    [Fact]
    public void WriteProceduralPose_LeansHeadAndTorsoBackAwayFromTheAttacker()
    {
        Span<BonePose> hurt = stackalloc BonePose[Bones];
        MonsterHurtPose.WriteProceduralPose(hurt);

        hurt[(int)VectorBoneId.Head].Dx.Should().BeLessThan(0f, "the head snaps back, away from an attacker in front");
        hurt[(int)VectorBoneId.Body].RotRad.Should().BeGreaterThan(0f, "a positive bone rotation tips the torso back in the east-facing side view");
        hurt[(int)VectorBoneId.LegLeft].Should().Be(BonePose.Identity, "the feet stay planted");
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.02f, 0.5f)]
    [InlineData(0.04f, 1f)]
    [InlineData(0.18f, 0f)]
    public void Weight_HitAge_RisesToThePeakThenDecays(float hitAge, float expected) =>
        MonsterHurtPose.Weight(hitAge).Should().BeApproximately(expected, 1e-5f);

    private static readonly SecondaryMotionConfig s_spring = new(140f, 14f, 0.001f);

    [Fact]
    public void Step_LongEnough_ConvergesToTheTarget()
    {
        SecondaryMotion.SpringState state = default;
        for (int i = 0; i < 300; i++)
        {
            SecondaryMotion.Step(ref state, in s_spring, 0.3f, 1f / 60f);
        }

        state.Angle.Should().BeApproximately(0.3f, 1e-3f);
    }

    [Fact]
    public void Step_SplitFrames_MatchOneWholeFrame()
    {
        SecondaryMotion.SpringState whole = default;
        SecondaryMotion.SpringState split = default;
        SecondaryMotion.Step(ref whole, in s_spring, 0.3f, 0.05f);
        for (int i = 0; i < 5; i++)
        {
            SecondaryMotion.Step(ref split, in s_spring, 0.3f, 0.01f);
        }

        split.Angle.Should().BeApproximately(whole.Angle, 1e-4f, "fixed sub-steps make the spring frame-rate independent");
        split.Velocity.Should().BeApproximately(whole.Velocity, 1e-3f);
    }

    [Fact]
    public void Step_TargetDropsToZero_OvershootsBeforeSettling()
    {
        SecondaryMotion.SpringState state = new() { Angle = 0.3f };
        float lowest = float.MaxValue;
        for (int i = 0; i < 120; i++)
        {
            SecondaryMotion.Step(ref state, in s_spring, 0f, 1f / 60f);
            lowest = MathF.Min(lowest, state.Angle);
        }

        lowest.Should().BeLessThan(0f, "an under-damped spring follows through past rest when the actor stops");
    }

    [Fact]
    public void StepSecondary_FirstSample_StartsAtRestOnTheTarget()
    {
        CompiledVectorRig rig = new("test", "Test", string.Empty, 1, new ColorRgba(255, 255, 255, 255), 34f, 34f, 30f,
            Vector2.Zero, Vector2.Zero, Vector2.Zero, new Vector2[Bones], [], new Dictionary<string, CompiledVectorAnimation>())
        {
            CapeSpring = s_spring,
        };
        ActorAnimationTracker tracker = new();

        RigPoseLayers first = tracker.StepSecondary(1UL, rig, 200f, 0f);

        first.CapeRadians.Should().BeApproximately(SecondaryMotion.Target(in s_spring, 200f), 1e-6f, "a newly seen actor does not swing");
        first.TailRadians.Should().Be(0f, "the rig has no tail spring");
        tracker.StepSecondary(2UL, Rig(("idle", ConstantClip(0f, true))), 200f, 0f).CapeRadians.Should().Be(0f, "rigs opt in");
    }
}
