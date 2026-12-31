// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class JumpPoseCompositorTests
{
    [Fact]
    public void ComputeStretchScale_ElongatesOnRise_AndSquashesOnLanding()
    {
        Vector2 riseScale = JumpPoseCompositor.ComputeStretchScale(new JumpVisualState(
            HeightRatio: 0.25f,
            VerticalVelocityNorm: 0.9f,
            LandingSquash: 0f,
            SuppressArmPose: false));
        riseScale.Y.Should().BeGreaterThan(1.03f);
        riseScale.X.Should().BeLessThan(1.0f);

        Vector2 landScale = JumpPoseCompositor.ComputeStretchScale(new JumpVisualState(
            HeightRatio: 0f,
            VerticalVelocityNorm: 0f,
            LandingSquash: 0.9f,
            SuppressArmPose: false));
        landScale.Y.Should().BeLessThan(0.90f);
        landScale.X.Should().BeGreaterThan(1.03f);
    }

    [Fact]
    public void ApplyPoseOverlay_TucksLegs_FlairsCape_AndPreservesCombatArmsWhenSuppressed()
    {
        Span<BonePose> normalBones = stackalloc BonePose[(int)VectorBoneId.Count];
        normalBones.Fill(BonePose.Identity);

        JumpPoseCompositor.ApplyPoseOverlay(
            normalBones,
            new JumpVisualState(HeightRatio: 0.85f, VerticalVelocityNorm: 0.65f, LandingSquash: 0f, SuppressArmPose: false),
            isSide: true,
            isNorth: false);

        normalBones[(int)VectorBoneId.LegLeft].Dy.Should().BeLessThan(-1.0f);
        normalBones[(int)VectorBoneId.ArmFront].RotRad.Should().NotBe(0f);
        normalBones[(int)VectorBoneId.Cape].ScaleY.Should().BeGreaterThan(1.05f);

        Span<BonePose> combatBones = stackalloc BonePose[(int)VectorBoneId.Count];
        combatBones.Fill(BonePose.Identity);

        JumpPoseCompositor.ApplyPoseOverlay(
            combatBones,
            new JumpVisualState(HeightRatio: 0.85f, VerticalVelocityNorm: 0.65f, LandingSquash: 0f, SuppressArmPose: true),
            isSide: true,
            isNorth: false);

        combatBones[(int)VectorBoneId.ArmFront].RotRad.Should().Be(0f);
        combatBones[(int)VectorBoneId.LegLeft].Dy.Should().BeLessThan(-1.0f);
    }

    [Fact]
    public void JumpMotionTracker_DetectsTakeoffAndLandingSquashTransitions()
    {
        JumpMotionTracker tracker = new();
        JumpDustVfx dust = new();
        Vector2 footPos = new(100f, 100f);

        // Grounded baseline
        JumpVisualState grounded = tracker.Sample(1UL, 0f, 0.00f, footPos, 8f, isWater: false, suppressArmPose: false, dust);
        grounded.IsActive.Should().BeFalse();

        // Takeoff
        JumpVisualState rising = tracker.Sample(1UL, 10f, 0.05f, footPos, 8f, isWater: false, suppressArmPose: false, dust);
        rising.HeightRatio.Should().BeGreaterThan(0.3f);
        rising.VerticalVelocityNorm.Should().BeGreaterThan(0.5f);

        // Peak -> Descent -> Landing
        _ = tracker.Sample(1UL, 26f, 0.22f, footPos, 8f, isWater: false, suppressArmPose: false, dust);
        _ = tracker.Sample(1UL, 12f, 0.38f, footPos, 8f, isWater: false, suppressArmPose: false, dust);
        _ = tracker.Sample(1UL, 0f, 0.46f, footPos, 8f, isWater: false, suppressArmPose: false, dust);

        // Advance slightly into landing squash curve peak
        JumpVisualState squashing = tracker.Sample(1UL, 0f, 0.50f, footPos, 8f, isWater: false, suppressArmPose: false, dust);
        squashing.LandingSquash.Should().BeGreaterThan(0.4f);

        // Settles cleanly across realistic frame steps after squash timer (0.18s) expires
        _ = tracker.Sample(1UL, 0f, 0.58f, footPos, 8f, isWater: false, suppressArmPose: false, dust);
        _ = tracker.Sample(1UL, 0f, 0.66f, footPos, 8f, isWater: false, suppressArmPose: false, dust);
        JumpVisualState settled = tracker.Sample(1UL, 0f, 0.74f, footPos, 8f, isWater: false, suppressArmPose: false, dust);
        settled.LandingSquash.Should().Be(0f);
    }
}
