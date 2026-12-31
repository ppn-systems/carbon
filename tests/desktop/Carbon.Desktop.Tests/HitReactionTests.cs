// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Poses;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class HitReactionTests
{
    private const float Frame = 1f / 120f;
    private static readonly CompiledVectorRig s_wolf = MoodStage.Rig(103);

    // The monster faces west; the blow drives it the way of "away".
    private static FigureFrame At(float age, Vector2 away, float share = 0.2f, bool shoves = true, bool reduceMotion = false, float amplitude = 1f)
    {
        FigureAnimator motion = new();
        FigureFrame frame = default;
        for (float time = -0.1f; time <= age + (Frame * 0.5f); time += Frame)
        {
            float left = time >= 0f ? float.Max(0f, HurtWindow.Seconds - time) : 0f;
            frame = motion.Pose(new FigureMoment(1UL, s_wolf, "idle", 0.3f, false, Vector2.Zero, time + 1f)
            {
                Facing = -Vector2.UnitX,
                Feel = new ImpactFeelOptions(ReduceMotion: reduceMotion),
                HitFlash = left,
                BlowAway = away,
                BlowShare = share,
                Shoves = shoves,
                HurtAmplitude = amplitude,
            });
        }

        return frame;
    }

    [Fact]
    public void A_monster_struck_from_behind_goes_away_from_the_blow()
    {
        // It faces west and the attacker stands to its east: it is driven west, on the way it faces.
        FigureFrame behind = At(MonsterHurtPose.PeakTime, -Vector2.UnitX);
        FigureFrame front = At(MonsterHurtPose.PeakTime, default);

        behind.Shove.X.Should().BeApproximately(-MonsterHurtPose.PeakOffset, 0.3f);
        front.Shove.X.Should().BeApproximately(MonsterHurtPose.PeakOffset, 0.3f);
        behind.Layers.Hurt.Clip.Should().BeSameAs(s_wolf.Build!.Gestures.HurtBack);
        front.Layers.Hurt.Clip.Should().BeSameAs(s_wolf.Build!.Gestures.HurtFront);
    }

    [Fact]
    public void A_hit_is_still_seen_after_its_white()
    {
        FigureFrame later = At(HurtWindow.Seconds + 0.04f, default);

        later.Layers.Hurt.Weight.Should().BeGreaterThan(0.4f);
        later.Shove.X.Should().BeGreaterThan(1f);
        At(MonsterHurtPose.Duration + 0.02f, default).Layers.Hurt.IsActive.Should().BeFalse();
    }

    [Fact]
    public void A_graze_is_half_as_strong()
    {
        At(MonsterHurtPose.PeakTime, default, share: 0.04f).Layers.Hurt.Weight
            .Should().BeApproximately(At(MonsterHurtPose.PeakTime, default).Layers.Hurt.Weight * 0.5f, 1e-4f);
    }

    [Fact]
    public void ABossInAStrike_BendsByItsShareAndIsNotShoved()
    {
        FigureFrame frame = At(MonsterHurtPose.PeakTime, default, shoves: false, amplitude: 0.4f * MonsterHurtPose.MidSwingAmplitude);

        frame.Layers.Hurt.Weight.Should().BeApproximately(0.12f, 0.02f);
        frame.Shove.Should().Be(Vector2.Zero);
        frame.Squash.Should().BeNull();
    }

    [Fact]
    public void ReduceMotion_BendsTheBonesWithoutAShove()
    {
        FigureFrame frame = At(MonsterHurtPose.PeakTime, default, reduceMotion: true);

        frame.Layers.Hurt.IsActive.Should().BeTrue();
        frame.Shove.Should().Be(Vector2.Zero);
        frame.Squash.Should().BeNull();
    }
}
